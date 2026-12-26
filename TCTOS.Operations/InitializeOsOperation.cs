using Microsoft.Extensions.Logging;
using TCTOS.Abstractions;
using TCTOS.Abstractions.Data;
using TCTOS.Common;

namespace TCTOS.Operations;

public static class InitializeOsOperation
{
    public static Task<Result> InitializeOsAsync(
        string poolName,
        string bridgeName,
        string nonPersistentStoragePath,
        ILogger logger,
        IFileSystem fileSystem
    ) => RunCatchingAsync(async () =>
    {
        try
        {
            logger.LogInformation("Initializing OS with pool {PoolName} and bridge {BridgeName}", poolName, bridgeName);
            logger.LogDebug("Using non-persistent root {NonPersistentRoot}", nonPersistentStoragePath);

            var configuration = new TctOsConfiguration
            {
                PoolName = poolName,
                BridgeName = bridgeName,
                NonPersistentRoot = nonPersistentStoragePath
            };
            (await fileSystem.SetConfigurationAsync(configuration)).ThrowIfFailed();

            logger.LogInformation("Initialized OS configuration");
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Failed to initialize OS with pool {PoolName} and bridge {BridgeName}",
                poolName, bridgeName);
            throw;
        }
    });
}
