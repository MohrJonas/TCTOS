using Microsoft.Extensions.Logging;
using System.CommandLine;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Client.Common;
using TCTOS.Common;

namespace TCTOS.Console.Commands.Container.Application;

public static class ApplicationExportCommandArguments
{
    public static readonly Argument<string> DesktopFilePath = new("desktop_file_path")
    {
        Description = "The path in the container to the desktop file"
    };
}

public sealed class ApplicationExportCommand(DiContainer container) : CommandBase("export", "Export the .desktop onto the host system", container,
        arguments: [SharedArguments.ContainerNameArgument, ApplicationExportCommandArguments.DesktopFilePath])
{
    protected override async Task RunAsync(ParseResult parseResult, CancellationToken token)
    {
        var containerName = parseResult.GetRequiredValue(SharedArguments.ContainerNameArgument);
        var desktopFilePath = parseResult.GetRequiredValue(ApplicationExportCommandArguments.DesktopFilePath);

        var socketPath = parseResult.GetRequiredValue(SharedOptions.SocketPathOption);

        logger.LogDebug("Exporting application {DesktopFilePath} from container {ContainerName}", desktopFilePath, containerName);

        var writer = container.Get<Func<string, UnixSocketWriter>>()(socketPath);

        var response = await writer.WriteAsync<string[]>(new ExportApplicationSocketMessage
        {
            ContainerName = containerName,
            ApplicationPath = desktopFilePath
        });

        if (response.Error is not null)
            logger.LogDebug("Exporting application {DesktopFilePath} from container {ContainerName} was rejected: {Error}", desktopFilePath, containerName, response.Error);

        response.ExitOnError();

        logger.LogInformation("Exported application {DesktopFilePath} from container {ContainerName}", desktopFilePath, containerName);
    }
}