using Microsoft.Extensions.Logging;
using System.CommandLine;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Client.Common;
using TCTOS.Common;

namespace TCTOS.Console.Commands.Container.Binary;

public static class BinaryExportCommandArguments
{
    public static readonly Argument<string> BinaryFilePath = new("binary_file_path")
    {
        Description = "The path in the container to the binary file"
    };
}

public sealed class BinaryExportCommand(DiContainer container) : CommandBase("export", "Export and shim the binary onto the host system", container,
        arguments: [SharedArguments.ContainerNameArgument, BinaryExportCommandArguments.BinaryFilePath])
{
    protected override async Task RunAsync(ParseResult parseResult, CancellationToken token)
    {
        var containerName = parseResult.GetRequiredValue(SharedArguments.ContainerNameArgument);
        var binaryFilePath = parseResult.GetRequiredValue(BinaryExportCommandArguments.BinaryFilePath);

        var socketPath = parseResult.GetRequiredValue(SharedOptions.SocketPathOption);

        logger.LogDebug("Exporting binary {BinaryFilePath} from container {ContainerName}", binaryFilePath, containerName);

        var writer = container.Get<Func<string, UnixSocketWriter>>()(socketPath);

        var response = await writer.WriteAsync<string[]>(new ExportBinarySocketMessage
        {
            ContainerName = containerName,
            BinaryPath = binaryFilePath
        });

        if (response.Error is not null)
            logger.LogDebug("Exporting binary {BinaryFilePath} from container {ContainerName} was rejected: {Error}", binaryFilePath, containerName, response.Error);

        response.ExitOnError();

        logger.LogInformation("Exported binary {BinaryFilePath} from container {ContainerName}", binaryFilePath, containerName);
    }
}