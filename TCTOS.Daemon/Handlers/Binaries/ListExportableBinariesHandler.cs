using Microsoft.Extensions.Logging;
using TCTOS.Abstractions;
using TCTOS.Abstractions.Data;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Common;

namespace TCTOS.Daemon.Handlers.Binaries;

public sealed class ListExportableBinariesHandler(DiContainer container) : IMessageHandler
{
    private static readonly string[] _defaultSearchPaths = [
        "/bin",
        "/sbin",
        "/usr/bin",
        "/usr/sbin",
        "/run/current-system/sw/bin"
    ];

    public Task<Result<SocketResponse>> HandleMessage(SocketMessage message) => RunCatchingAsync(async () =>
    {
        var logger = container.Get<ILogger>();

        logger.LogInformation("Handling list exportable binaries message");

        var listExportableBinariesMessage = (ListExportableBinariesMessage)message;

        var incusFileSystem = container.Get<IIncusFileSystem>();
        var containerName = listExportableBinariesMessage.ContainerName;
        var incusClient = container.Get<IIncusClient>();

        List<string> exportableBinaries = [];

        var shell = await IncusHelpers.GetShellAsync(containerName, logger, incusClient);

        string[] pathsToCheck;
        if(shell == null)
        {
            logger.LogWarning("Found no shell to execute, falling back to hardcoded paths");
            pathsToCheck = _defaultSearchPaths;
        }
        else
        {
            var pathValue = await IncusHelpers.GetContainerVariableAsync(containerName, shell, "PATH", logger, incusClient);
            if(pathValue == null)
            {
                logger.LogWarning("Error reading container $PATH variable, falling back to hardcoded paths");
                pathsToCheck = _defaultSearchPaths;
            }
            else
            {
                pathsToCheck = pathValue.Split(":", StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
                logger.LogTrace("Paths to check are: {Paths}", string.Join(", ", pathsToCheck));
            }
        }

        foreach (var searchPath in pathsToCheck)
        {
            var doesExistResult = await incusFileSystem.DoesDirectoryExistAsync(containerName, searchPath);
            if (doesExistResult.HasFailed)
                return new SocketResponse(error: doesExistResult.Exception!.Message);
            if (!doesExistResult.GetOrThrow())
                continue;
            var listFilesResult = await incusFileSystem.ListFilesAsync(containerName, searchPath);
            if (listFilesResult.HasFailed)
                return new SocketResponse(error: listFilesResult.Exception!.Message);
            foreach (var filePath in listFilesResult.GetOrThrow())
                exportableBinaries.Add(filePath);
        }

        return new SocketResponse(data: exportableBinaries);
    });
}
