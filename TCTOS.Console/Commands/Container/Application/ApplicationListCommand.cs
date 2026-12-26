using Microsoft.Extensions.Logging;
using System.CommandLine;
using Spectre.Console;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Client.Common;
using TCTOS.Common;

namespace TCTOS.Console.Commands.Container.Application;

public sealed class ApplicationListCommand(DiContainer container) : CommandBase("list", "List all applications in the container that can be exported", container, ["ls"],
        arguments: [SharedArguments.ContainerNameArgument])
{
    protected override async Task RunAsync(ParseResult parseResult, CancellationToken token)
    {
        var plain = parseResult.GetRequiredValue(SharedOptions.PlainOption);
        var containerName = parseResult.GetRequiredValue(SharedArguments.ContainerNameArgument);

        var socketPath = parseResult.GetRequiredValue(SharedOptions.SocketPathOption);

        logger.LogDebug("Listing exportable applications in container {ContainerName}", containerName);

        var writer = container.Get<Func<string, UnixSocketWriter>>()(socketPath);

        var response = await writer.WriteAsync<string[]>(new ListExportableApplicationsMessage
        {
            ContainerName = containerName
        });

        if (response.Error is not null)
            logger.LogDebug("Listing exportable applications in container {ContainerName} was rejected: {Error}", containerName, response.Error);

        response.ExitOnError();

        logger.LogTrace("Listed {ApplicationCount} applications in container {ContainerName}", response.Data?.Length ?? 0, containerName);

        if (plain)
            DisplayPlain(response.Data!);
        else
            DisplayPretty(response.Data!);
    }

    private static void DisplayPlain(string[] applications)
        => System.Console.Write(string.Join("\n", applications));

    private static void DisplayPretty(string[] applications)
    {
        var rows = new Rows(
            applications.Select(static a => new Markup(Markup.Escape(a)))
        );
        AnsiConsole.Write(rows);
    }
}