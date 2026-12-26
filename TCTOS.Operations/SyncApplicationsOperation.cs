using Microsoft.Extensions.Logging;
using TCTOS.Abstractions;
using TCTOS.Common;

namespace TCTOS.Operations;

public static class SyncApplicationsOperation
{
    public static Task<Result> SyncApplicationsAsync(
        string containerName,
        ILogger logger,
        IIncusFileSystem incusFileSystem,
        IComputer computer
    ) => RunCatchingAsync(async () =>
    {
        logger.LogDebug("Syncing applications for {ContainerName}", containerName);
    });
}
