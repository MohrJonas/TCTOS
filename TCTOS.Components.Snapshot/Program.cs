using Microsoft.Extensions.Logging;
using TCTOS.Common;
using TCTOS.Impls.Local;
using TCTOS.Operations;

namespace TCTOS.Components.Snapshot;

internal static class Program
{
    private static async Task<int> Main()
    {
        var logLevel = Environment.GetEnvironmentVariable("TCTOS_LOGLEVEL") is { } logLevelValue
            ? Enum.Parse<LogLevel>(logLevelValue, true)
            : LogLevel.Trace;

        var loggerFactory = LoggingSetup.CreateSystemdLoggerFactory(logLevel);

        var logger = loggerFactory.CreateLogger("Snapshot");

        try
        {
            var client = new LocalUnixSocketIncusClient(loggerFactory.CreateLogger<LocalUnixSocketIncusClient>());

            // One timestamp for the whole run, so every container has the same name.
            var snapshotName = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");

            var containers = (await client.GetContainersAsync()).Metadata;
            logger.LogInformation(
                "Creating snapshot {SnapshotName} for {ContainerCount} container(s)",
                snapshotName,
                containers.Length
            );

            var failureCount = 0;
            foreach (var container in containers)
            {
                logger.LogDebug("Snapshotting container {ContainerName}", container.Name);
                var result = await SnapshotOperation.CreateSnapshotAsync(
                    container.Name,
                    snapshotName,
                    logger,
                    client
                );

                if (result.HasFailed)
                {
                    failureCount++;
                    logger.LogError(
                        result.Exception,
                        "Failed to snapshot container {ContainerName}",
                        container.Name
                    );
                    continue;
                }

                logger.LogInformation("Snapshot {SnapshotName} of container {ContainerName} created", snapshotName, container.Name);
            }

            if (failureCount > 0)
            {
                logger.LogError("Snapshot run finished with {FailureCount} failed container snapshot(s)", failureCount);
                return 1;
            }

            logger.LogInformation("Snapshot run finished successfully");
            return 0;
        }
        catch (Exception e)
        {
            logger.LogError(e, "Snapshot run aborted by an unexpected error");
            return 1;
        }
    }
}
