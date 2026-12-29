using System.Diagnostics;
using Microsoft.Extensions.Logging;
using TCTOS.Abstractions;
using TCTOS.Abstractions.Data;
using TCTOS.Abstractions.Incus.Data;
using TCTOS.Abstractions.Incus.Devices;
using TCTOS.Abstractions.Incus.DTOs;
using TCTOS.Common;
using TCTOS.Operations.Exceptions;

namespace TCTOS.Operations;

public static class CreateContainerOperation
{
    private static readonly TimeSpan NetworkTimeout = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan NetworkPollInterval = TimeSpan.FromSeconds(2);

    // Any failure after the incus instance has been created rolls the container back, so the same name can be retried.
    public static Task<Result> CreateContainerAsync(
        string containerName,
        Color accentColor,
        string[] enabledFeatures,
        string? containerDescription,
        string imageName,
        uint uid,
        uint gid,
        bool privileged,
        string diskSize,
        ILogger logger,
        IIncusClient incusClient,
        IContainerProvisioner containerProvisioner,
        IFeatureProvider featureProvider,
        IFileSystem fileSystem,
        IComputer computer
    ) => RunCatchingAsync(async () =>
    {
        if (!NameValidator.IsValidContainerName(containerName))
        {
            logger.LogWarning("Container name {ContainerName} is invalid", containerName);
            throw new InvalidContainerNameException(containerName);
        }

        var existingContainerNames
            = (await incusClient.GetContainersAsync()).Metadata.Select(static i => i.Name);

        if (existingContainerNames.Contains(containerName))
            throw new ContainerAlreadyExistsException(containerName);

        var existingFeatureNames = (await featureProvider.GetAvailableFeaturesAsync())
            .GetOrThrow()
            .Select(d => d.Name)
            .ToArray();

        foreach (var featureName in enabledFeatures)
            if (!existingFeatureNames.Contains(featureName))
                throw new NoSuchFeatureException($"Feature with name \"{featureName}\" does not exist");

        var globalConfiguration = (await fileSystem.GetConfigurationAsync()).GetOrThrow() 
            ?? throw new NullReferenceException("No global configuration found");
        
        var provisionFileContent = containerProvisioner.GetDefaultProvisionFileTemplate();

        var instanceCreated = false;
        try
        {
            var post = new InstancesPost
            {
                Name = containerName,
                Description = containerDescription,
                Devices = new Dictionary<string, object>
                {
                    {
                        "root", new IncusDiskDevice
                        {
                            Path = "/",
                            Pool = globalConfiguration.PoolName,
                            Size = diskSize
                        }
                    },
                    {
                        "net", new IncusNicDevice
                        {
                            Name = "eth0",
                            Network = globalConfiguration.BridgeName
                        }
                    }
                },
                Source = new InstanceSource
                {
                    Type = ImageSourceType.Image,
                    Alias = imageName,
                    Server = "https://images.linuxcontainers.org",
                    Protocol = "simplestreams",
                    Mode = TransferMode.Pull
                },
                Config = new Dictionary<string, object>
                {
                    { "security.nesting", true },
                    { "security.protection.delete", true },
                    { "security.guestapi", false },
                },
                Type = "container",
                Profiles = []
            };

            if(privileged)
                post.Config["security.privileged"] = true;

            var response = await incusClient.CreateContainerAsync(post);

            response.ThrowOnError();
            instanceCreated = true;

            (await incusClient.WaitForOperationAsync(response.Operation!)).ThrowOnError();

            (await fileSystem.SetContainerConfigurationAsync(containerName, new ContainerConfiguration
            {
                FeatureNames = enabledFeatures,
                Color = accentColor
            })).ThrowIfFailed();

            (await fileSystem.SetProvisioningFileContentAsync(containerName, provisionFileContent)).ThrowIfFailed();

            var startResponse = await incusClient.StartContainerAsync(containerName);
            startResponse.ThrowOnError();
            (await incusClient.WaitForOperationAsync(startResponse.Operation!)).ThrowOnError();

            await WaitForContainerNetworkAsync(containerName, incusClient);

            // ProvisionContainerAsync reports failures as a Result and never throws, so the container is always stopped again below.
            var provisionResult = await ProvisionContainerOperation.ProvisionContainerAsync(
                containerName,
                uid,
                gid,
                provisionFileContent,
                logger,
                containerProvisioner
            );

            var stopResponse = await incusClient.StopContainerAsync(containerName);
            stopResponse.ThrowOnError();
            (await incusClient.WaitForOperationAsync(stopResponse.Operation!)).ThrowOnError();

            provisionResult.ThrowIfFailed();
        }
        catch
        {
            if (instanceCreated)
                await RollbackContainerAsync(containerName, logger, incusClient, fileSystem, computer);

            throw;
        }
    });

    private static async Task WaitForContainerNetworkAsync(string containerName, IIncusClient incusClient)
    {
        var stopwatch = Stopwatch.StartNew();
        while (true)
        {
            var stateResponse = await incusClient.GetContainerStateAsync(containerName);
            stateResponse.ThrowOnError();

            var eth0 = stateResponse.Metadata.Network?.GetValueOrDefault("eth0");
            if (eth0?.Addresses?.Any(address => address.Scope == "global") == true)
                return;

            if (stopwatch.Elapsed >= NetworkTimeout)
                throw new ContainerNetworkTimeoutException(containerName, NetworkTimeout);

            await Task.Delay(NetworkPollInterval);
        }
    }

    private static async Task RollbackContainerAsync(
        string containerName,
        ILogger logger,
        IIncusClient incusClient,
        IFileSystem fileSystem,
        IComputer computer
    )
    {
        logger.LogWarning("Rolling back container {ContainerName} after a failed create", containerName);

        var rollbackResult = await RunCatchingAsync(async () =>
        {
            var existingContainerNames
                = (await incusClient.GetContainersAsync()).Metadata.Select(static i => i.Name);

            if (!existingContainerNames.Contains(containerName))
                return;

            var instance = (await incusClient.GetContainerAsync(containerName)).Metadata;
            if (instance.Status != "Stopped")
            {
                var stopResponse = await incusClient.StopContainerAsync(containerName);
                stopResponse.ThrowOnError();
                (await incusClient.WaitForOperationAsync(stopResponse.Operation!)).ThrowOnError();
            }

            (await DeleteContainerOperation.DeleteContainerAsync(
                containerName,
                logger,
                incusClient,
                fileSystem,
                computer
            )).ThrowIfFailed();
        });

        if (rollbackResult.HasFailed)
            logger.LogError(
                rollbackResult.Exception,
                "Failed to roll back container {ContainerName}, it may need to be removed manually",
                containerName
            );
    }
}
