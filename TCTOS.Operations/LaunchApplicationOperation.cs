using Microsoft.Extensions.Logging;
using TCTOS.Abstractions;
using TCTOS.Common;
using TCTOS.Features.Abstractions;
using TCTOS.Operations.Exceptions;

namespace TCTOS.Operations;

public static class LaunchApplicationOperation
{
    public static Task<Result> LaunchApplicationAsync(
        ILogger logger,
        string containerName,
        string[] commandAndArgs,
        uint uid,
        uint gid,
        IIncusClient incusClient,
        IUserInformationCollector userInformationCollector,
        INonPersistentStorage nonPersistentStorage,
        IFeatureProvider featureProvider,
        IFeatureRunner featureRunner,
        IFileSystem fileSystem,
        IEnvironmentVariableProvider environmentVariableProvider,
        ICommandRunner commandRunner,
        IBackgroundCommandRunner backgroundCommandRunner,
        bool waitForExit
    ) => RunCatchingAsync(async () =>
    {
        logger.LogInformation("Launching application {ApplicationName} for {containerName}",
            string.Join(" ", commandAndArgs), containerName);

        var containerNames =
            (await incusClient.GetContainerNamesAsync()).Metadata.Select(name => name.Split("/").Last()).ToArray();

        logger.LogDebug("Available containers: {Containers}", string.Join(", ", containerNames));

        if (!containerNames.Contains(containerName))
            throw new NoSuchContainerException(containerName);

        logger.LogDebug("Fetching container state for {containerName}", containerName);
        var instanceResponse = await incusClient.GetContainerAsync(containerName);
        instanceResponse.ThrowOnError();
        var instance = instanceResponse.Metadata;

        logger.LogDebug("Container {containerName} status: {Status}", containerName, instance.Status);

        if (instance.Status == "Stopped")
        {
            logger.LogInformation("Container {containerName} not running, starting", containerName);
            (await StartContainerOperation.StartContainerAsync(
                containerName,
                uid,
                gid,
                StartupReason.ManualStart,
                logger,
                incusClient,
                userInformationCollector,
                nonPersistentStorage,
                featureProvider,
                featureRunner,
                fileSystem,
                environmentVariableProvider,
                commandRunner,
                backgroundCommandRunner
            )).ThrowIfFailed();
        }

        var envKey = $"{containerName}-env";
        logger.LogDebug("Env key is {EnvKey}", envKey);

        logger.LogInformation("Starting command in container");
        var execResponse = await incusClient.RunCommand(containerName, "/sbin/simlog",
            0, 0,
            [
                "--uid", uid.ToString(),
                "--gid", gid.ToString(),
                "--", ..commandAndArgs
            ], nonPersistentStorage.PeekValue<Dictionary<string, object>>(envKey)
        );
        execResponse.ThrowOnError();

        var applicationName = string.Join(" ", commandAndArgs);
        if (!waitForExit)
        {
            logger.LogInformation("Started {ApplicationName} in container {containerName} without waiting for exit",
                applicationName, containerName);
            _ = ObserveExitAsync(logger, incusClient, containerName, applicationName, execResponse.Operation!);
            return;
        }

        logger.LogDebug("Waiting for {ApplicationName} to exit in container {containerName}",
            applicationName, containerName);

        // simlog execs the application, so the exec operation's return code is the application's exit code.
        var waitResponse = await incusClient.WaitForOperationAsync(execResponse.Operation!);
        waitResponse.ThrowOnError();

        var exitCode = waitResponse.Metadata.ExitCode;
        if (exitCode != 0)
            throw new ApplicationExitException(exitCode ?? 1);

        logger.LogInformation("Launch in container {containerName} done", containerName);
    });

    private static async Task ObserveExitAsync(
        ILogger logger,
        IIncusClient incusClient,
        string containerName,
        string applicationName,
        string operationUrl)
    {
        try
        {
            var waitResponse = await incusClient.WaitForOperationAsync(operationUrl);
            waitResponse.ThrowOnError();

            var exitCode = waitResponse.Metadata.ExitCode ?? 1;
            if (exitCode == 0)
                logger.LogInformation("{ApplicationName} in container {containerName} exited successfully",
                    applicationName, containerName);
            else
                logger.LogWarning("{ApplicationName} in container {containerName} exited with code {ExitCode}",
                    applicationName, containerName, exitCode);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to observe exit of {ApplicationName} in container {containerName}",
                applicationName, containerName);
        }
    }
}
