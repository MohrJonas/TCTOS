using Microsoft.Extensions.Logging;
using TCTOS.Abstractions;
using TCTOS.Abstractions.Incus.DTOs;
using TCTOS.Common;
using TCTOS.Features.Abstractions;

namespace TCTOS.Operations;

public static class DoctorOperation
{
    public static Task<Result> RunAsync(
        ILogger logger, 
        IFileSystem fileSystem, 
        INonPersistentStorage nonPersistentStorage, 
        IUserInformationCollector userInformationCollector,
        IEnvironmentVariableProvider environmentVariableProvider, 
        ICommandRunner commandRunner,
        IBackgroundCommandRunner backgroundCommandRunner,
        IIncusClient incusClient, 
        IFeatureRunner featureRunner, 
        IFeatureProvider featureProvider
    ) => RunCatchingAsync(async () =>
    {
        logger.LogInformation("Running doctor operation");

        var existingContainersResult = await incusClient.GetContainersAsync();

        if(existingContainersResult.IsError())
        {
            logger.LogError("Unable to get containers: {Message}", existingContainersResult.ErrorMessage);
            throw new InvalidOperationException(existingContainersResult.ErrorMessage);
        }

        foreach(var container in existingContainersResult.Metadata)
        {
            if(container.Status == "Running")
            {
                logger.LogDebug("Skipping container {ContainerName}, since it is running", container.Name);
                continue;
            }
            await RunForContainerAsync(
                container,
                logger,
                fileSystem,
                nonPersistentStorage,
                userInformationCollector,
                environmentVariableProvider,
                commandRunner,
                backgroundCommandRunner,
                incusClient,
                featureRunner,
                featureProvider
            );
            logger.LogDebug("Done processing container");
        }
        logger.LogInformation("Doctor completed");
    });

    private static async Task RunForContainerAsync(
        Instance instance, 
        ILogger logger, 
        IFileSystem fileSystem, 
        INonPersistentStorage nonPersistentStorage, 
        IUserInformationCollector userInformationCollector,
        IEnvironmentVariableProvider environmentVariableProvider, 
        ICommandRunner commandRunner,
        IBackgroundCommandRunner backgroundCommandRunner,
        IIncusClient incusClient, 
        IFeatureRunner featureRunner, 
        IFeatureProvider featureProvider)
    {
        logger.LogDebug("Running doctor operation for container {ContainerName}", instance.Name);

        logger.LogTrace("Unapplying all features");
        foreach(var feature in (await featureProvider.GetAvailableFeaturesAsync()).GetOrThrow())
        {
            await featureRunner.UnapplyFeature(
                (await featureProvider.GetFeatureScriptTextAsync(feature.Name)).GetOrThrow(),
                instance.Name,
                fileSystem,
                incusClient,
                nonPersistentStorage,
                userInformationCollector,
                environmentVariableProvider,
                commandRunner,
                backgroundCommandRunner,
                ShutdownReason.ManualShutdown
            );   
        }

        logger.LogTrace("Deleting potentially leftover env key");
        var envKey = $"{instance.Name}-env";
        nonPersistentStorage.RemoveValue(envKey);
    }
}