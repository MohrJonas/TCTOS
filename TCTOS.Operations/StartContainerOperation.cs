using Microsoft.Extensions.Logging;
using TCTOS.Abstractions;
using TCTOS.Common;
using TCTOS.Features.Abstractions;
using TCTOS.Operations.Exceptions;

namespace TCTOS.Operations;

public static class StartContainerOperation
{
    public static Task<Result<bool>> StartContainerAsync(
        string containerName,
        uint uid,
        uint gid,
        StartupReason startupReason,
        ILogger logger,
        IIncusClient incusClient,
        IUserInformationCollector userInformationCollector,
        INonPersistentStorage nonPersistentStorage,
        IFeatureProvider featureProvider,
        IFeatureRunner featureRunner,
        IFileSystem fileSystem,
        IEnvironmentVariableProvider environmentVariableProvider,
        ICommandRunner commandRunner,
        IBackgroundCommandRunner backgroundCommandRunner
    ) =>
        RunCatchingAsync(async () =>
        {
            logger.LogInformation("Starting container operation for {containerName}", containerName);

            var containerNames =
                (await incusClient.GetContainerNamesAsync()).Metadata.Select(n => n.Split("/").Last()).ToArray();

            logger.LogDebug("Available containers: {Containers}", string.Join(", ", containerNames));

            if (!containerNames.Contains(containerName))
                throw new NoSuchContainerException(containerName);

            logger.LogDebug("Fetching container state for {containerName}", containerName);
            var instanceResponse = await incusClient.GetContainerAsync(containerName);
            instanceResponse.ThrowOnError();
            var instance = instanceResponse.Metadata;

            logger.LogDebug("Container {containerName} status: {Status}", containerName, instance.Status);

            if (instance.Status == "Running")
            {
                logger.LogInformation("Container {containerName} is already started", containerName);
                return false;
            }

            logger.LogInformation("Starting container {containerName}", containerName);
            var startResponse = await incusClient.StartContainerAsync(containerName);
            startResponse.ThrowOnError();
            (await incusClient.WaitForOperationAsync(startResponse.Operation!)).ThrowOnError();
            logger.LogInformation("Container {containerName} started successfully", containerName);

            await WaitForSystemdAsync(containerName, logger, incusClient);

            logger.LogDebug("Loading available features");
            var availableFeatures = (await featureProvider.GetAvailableFeaturesAsync()).GetOrThrow();
            logger.LogDebug("Available features: {Features}",
                string.Join(", ", availableFeatures.Select(f => f.Name)));

            var containerConfiguration =
                (await fileSystem.GetContainerConfigurationAsync(containerName)).GetOrThrow()!;

            logger.LogInformation("Configured features for {containerName}: {Features}",
                containerName, string.Join(", ", containerConfiguration.FeatureNames));

            List<string> enabledFeatures = [];
            Dictionary<string, string> env = [];

            foreach (var featureName in containerConfiguration.FeatureNames)
            {
                logger.LogDebug("Processing feature {FeatureName}", featureName);

                if (availableFeatures.All(d => d.Name != featureName))
                    throw new NoSuchFeatureException(featureName);

                var featureText = (await featureProvider.GetFeatureScriptTextAsync(featureName)).GetOrThrow();

                var canApplyResult = await featureRunner.CanApplyFeature(
                    featureText,
                    containerName,
                    fileSystem,
                    incusClient,
                    nonPersistentStorage,
                    userInformationCollector,
                    environmentVariableProvider,
                    commandRunner,
                    backgroundCommandRunner
                );

                if (!canApplyResult.Data)
                {
                    logger.LogWarning(
                        "Skipping feature {FeatureName}, reason: {Reason}",
                        featureName,
                        canApplyResult.Explanation
                    );
                    continue;
                }

                logger.LogInformation("Applying feature {FeatureName}", featureName);

                (await featureRunner.ApplyFeature(
                    featureText,
                    containerName,
                    fileSystem,
                    incusClient,
                    nonPersistentStorage,
                    userInformationCollector,
                    environmentVariableProvider,
                    commandRunner,
                    backgroundCommandRunner,
                    env,
                    startupReason,
                    uid,
                    gid
                )).ThrowIfFailed();

                enabledFeatures.Add(featureName);
                logger.LogInformation("Feature {FeatureName} applied successfully", featureName);
            }

            var key = $"{containerName}-enabled-features";
            nonPersistentStorage.PutValue(key, enabledFeatures);
            logger.LogDebug("Stored enabled features under key {Key}", key);

            var envKey = $"{containerName}-env";
            nonPersistentStorage.PutValue(envKey, env);
            logger.LogDebug("Stored environment variables under key {EnvKey}", envKey);

            logger.LogDebug("Running simlog for {ContainerName} with uid {Uid} and gid {Gid}", containerName, uid, gid);
            var simlogResponse = await incusClient.RunCommand(
                containerName,
                "/sbin/simlog",
                0, 0,
                [
                    "--uid", uid.ToString(),
                    "--gid", gid.ToString(),
                    "true"
                ],
                recordOutput: true
            );
            simlogResponse.ThrowOnError();

            var simlogWaitResponse = await incusClient.WaitForOperationAsync(simlogResponse.Operation!);
            var simlogExitCode = simlogWaitResponse.Metadata.ExitCode;

            if (simlogExitCode != 0)
            {
                var stderr = await ReadSimlogStderrAsync(logger, incusClient, simlogWaitResponse.Metadata.StderrPath);
                logger.LogError(
                    "simlog failed in container {ContainerName} with exit code {ExitCode}: {Stderr}",
                    containerName,
                    simlogExitCode,
                    stderr ?? simlogWaitResponse.ErrorMessage ?? "no output"
                );
                throw new SimlogFailedException(containerName, simlogExitCode, stderr ?? simlogWaitResponse.ErrorMessage);
            }

            logger.LogDebug("simlog completed for {ContainerName}", containerName);

            logger.LogInformation("Container {containerName} startup completed", containerName);
            return true;
        });

    private static readonly TimeSpan SystemdReadyTimeout = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan SystemdPollInterval = TimeSpan.FromMilliseconds(500);

    private static async Task WaitForSystemdAsync(string containerName, ILogger logger, IIncusClient incusClient)
    {
        var deadline = DateTime.UtcNow + SystemdReadyTimeout;

        while (true)
        {
            var response = await incusClient.RunCommand(
                containerName,
                "/usr/bin/systemctl",
                0, 0,
                ["is-system-running"],
                recordOutput: true
            );
            response.ThrowOnError();

            var waitResponse = await incusClient.WaitForOperationAsync(response.Operation!);
            var stdoutPath = waitResponse.Metadata.StdoutPath;
            var state = stdoutPath is null ? null : (await incusClient.GetRawTextAsync(stdoutPath)).Trim();

            if (state is "running" or "degraded")
            {
                logger.LogDebug("systemd in container {ContainerName} is {State}", containerName, state);
                return;
            }

            if (DateTime.UtcNow >= deadline)
                throw new SystemdNotReadyException(containerName, state);

            logger.LogTrace("systemd in container {ContainerName} is {State}, waiting", containerName, state ?? "unknown");
            await Task.Delay(SystemdPollInterval);
        }
    }

    private static async Task<string?> ReadSimlogStderrAsync(
        ILogger logger,
        IIncusClient incusClient,
        string? stderrPath
    )
    {
        if (stderrPath is null)
            return null;

        try
        {
            var stderr = (await incusClient.GetRawTextAsync(stderrPath)).Trim();
            return stderr.Length == 0 ? null : stderr;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not read simlog stderr from {StderrPath}", stderrPath);
            return null;
        }
    }
}
