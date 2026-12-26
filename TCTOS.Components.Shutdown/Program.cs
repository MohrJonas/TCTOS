using Microsoft.Extensions.Logging;
using TCTOS.Abstractions.Incus;
using TCTOS.Common;
using TCTOS.Features.Abstractions;
using TCTOS.Impls.Local;
using TCTOS.Operations;

namespace TCTOS.Components.Shutdown;

internal static class Program
{
    // Incus answers 503 once incusd has started its own shutdown and stops all instances itself.
    private const int IncusShuttingDownErrorCode = 503;

    private static async Task<int> Main()
    {
        var logLevel = Environment.GetEnvironmentVariable("TCTOS_LOGLEVEL") is { } logLevelValue
            ? Enum.Parse<LogLevel>(logLevelValue, true)
            : LogLevel.Trace;

        var loggerFactory = LoggingSetup.CreateSystemdLoggerFactory(logLevel);

        var logger = loggerFactory.CreateLogger("Shutdown");

        try
        {
            var client = new LocalUnixSocketIncusClient(loggerFactory.CreateLogger<LocalUnixSocketIncusClient>());

            var persistentRootPath =
                Environment.GetEnvironmentVariable("TCTOS_DATA_ROOT") ?? FixedPaths.DefaultPersistentRootPath;
            var fileSystem = new LocalFileSystemImpl(
                loggerFactory.CreateLogger<LocalFileSystemImpl>(),
                persistentRootPath
            );

            var configuration = (await fileSystem.GetConfigurationAsync()).GetOrThrow()!;
            logger.LogDebug("Loaded configuration with persistent root {PersistentRootPath}", persistentRootPath);

            var userInformationCollector = new LocalUserInformationCollector();
            var nonPersistentStorage = new LocalFileSystemNonPersistentStorageImpl(
                loggerFactory.CreateLogger<LocalFileSystemNonPersistentStorageImpl>(),
                configuration.NonPersistentRoot
            );
            var featureProvider = new DllFeatureProvider(
                loggerFactory.CreateLogger<DllFeatureProvider>(),
                persistentRootPath
            );
            var featureRunner = new CSharpFeatureRunner(loggerFactory);
            var environmentVariableProvider = new LocalEnvironmentVariableProviderImpl();
            var commandRunner = new LocalCommandRunnerImpl(loggerFactory.CreateLogger<LocalCommandRunnerImpl>());
            var backgroundCommandRunner =
                new SystemdBackgroundCommandRunner(loggerFactory.CreateLogger<SystemdBackgroundCommandRunner>());

            var failureCount = 0;
            var containers = (await client.GetContainersAsync()).Metadata;
            logger.LogInformation("Found {ContainerCount} container(s) to stop", containers.Length);

            foreach (var container in containers)
            {
                logger.LogInformation("Stopping container {ContainerName}", container.Name);
                var result = await StopContainerOperation.StopContainerAsync(
                    container.Name,
                    ShutdownReason.HostShutdown,
                    logger,
                    client,
                    userInformationCollector,
                    nonPersistentStorage,
                    featureProvider,
                    featureRunner,
                    fileSystem,
                    environmentVariableProvider,
                    commandRunner,
                    backgroundCommandRunner
                );

                if (result.Exception is IncusClientException { ErrorCode: IncusShuttingDownErrorCode })
                {
                    logger.LogWarning(
                        "Incus is already shutting down and will stop container {ContainerName} itself",
                        container.Name
                    );
                    continue;
                }

                if (result.HasFailed)
                {
                    failureCount++;
                    logger.LogError(result.Exception, "Failed to stop container {ContainerName}", container.Name);
                    continue;
                }

                logger.LogInformation("Container {ContainerName} stopped", container.Name);
            }

            if (failureCount > 0)
            {
                logger.LogError("Shutdown hook finished with {FailureCount} failed container stop(s)", failureCount);
                return 1;
            }

            logger.LogInformation("Shutdown hook finished successfully");
            return 0;
        }
        catch (Exception e)
        {
            logger.LogError(e, "Shutdown hook aborted by an unexpected error");
            return 1;
        }
    }
}
