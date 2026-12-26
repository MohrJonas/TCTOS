using Microsoft.Extensions.Logging;
using TCTOS.Abstractions;
using TCTOS.Abstractions.Data;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Common;

namespace TCTOS.Daemon.Handlers.Applications;

public sealed class ListExportableApplicationsHandler(DiContainer container) : IMessageHandler
{
    private static readonly string[] _defaultSearchPaths = [
        "/usr/share/applications",
        // Flatpak apps
        "/var/lib/flatpak/exports/share/applications"
    ];

    public Task<Result<SocketResponse>> HandleMessage(SocketMessage message) => RunCatchingAsync(async () =>
    {
        var logger = container.Get<ILogger>();

        logger.LogInformation("Handling list exportable applications message");

        var listExportableAppMessage = (ListExportableApplicationsMessage)message;

        var incusFileSystem = container.Get<IIncusFileSystem>();
        var incusClient = container.Get<IIncusClient>();

        var containerName = listExportableAppMessage.ContainerName;

        List<string> exportableApps = [];

        var shell = await IncusHelpers.GetShellAsync(containerName, logger, incusClient);

        string[] pathsToCheck;
        if(shell == null)
        {
            logger.LogWarning("Found no shell to execute, falling back to hardcoded paths");
            pathsToCheck = _defaultSearchPaths;
        }
        else
        {
            var pathValue = await IncusHelpers.GetContainerVariableAsync(containerName, shell, "XDG_DATA_DIRS", logger, incusClient);
            if(pathValue == null)
            {
                logger.LogWarning("Error reading container $XDG_DATA_DIRS variable, falling back to hardcoded paths");
                pathsToCheck = _defaultSearchPaths;
            }
            else
            {
                pathsToCheck = pathValue
                    .Split(":", StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                    .Select(static path => Path.Combine(path, "applications"))
                    .ToArray();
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
                exportableApps.Add(filePath);
        }

        return new SocketResponse(data: exportableApps);
    });
}
