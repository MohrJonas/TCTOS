using Microsoft.Extensions.Logging;
using System.CommandLine;
using Spectre.Console;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Client.Common;
using TCTOS.Common;

namespace TCTOS.Console.Commands.Container.Binary;

public sealed class BinaryListCommand(DiContainer container) : CommandBase("list", "List all binaries in the container that can be exported", container, ["ls"],
        arguments: [SharedArguments.ContainerNameArgument])
{
    protected override async Task RunAsync(ParseResult parseResult, CancellationToken token)
    {
        var plain = parseResult.GetRequiredValue(SharedOptions.PlainOption);
        var containerName = parseResult.GetRequiredValue(SharedArguments.ContainerNameArgument);

        var socketPath = parseResult.GetRequiredValue(SharedOptions.SocketPathOption);

        logger.LogDebug("Listing exportable binaries in container {ContainerName}", containerName);

        var writer = container.Get<Func<string, UnixSocketWriter>>()(socketPath);

        var response = await writer.WriteAsync<string[]>(new ListExportableBinariesMessage
        {
            ContainerName = containerName
        });

        if (response.Error is not null)
            logger.LogDebug("Listing exportable binaries in container {ContainerName} was rejected: {Error}", containerName, response.Error);

        response.ExitOnError();

        logger.LogTrace("Listed {BinaryCount} binaries in container {ContainerName}", response.Data?.Length ?? 0, containerName);

        if (plain)
            DisplayPlain(response.Data!);
        else
            DisplayPretty(response.Data!);
    }

    private static void DisplayPlain(string[] binaries)
        => System.Console.Write(string.Join("\n", binaries));

    private static void DisplayPretty(string[] binaries)
    {
        var rows = new Rows(
            binaries.Select(static b => new Markup(Markup.Escape(b)))
        );
        AnsiConsole.Write(rows);
    }
}