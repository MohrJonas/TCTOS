using Microsoft.Extensions.Logging;
using System.CommandLine;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Client.Common;
using TCTOS.Common;

namespace TCTOS.Console.Commands.Container;

public sealed class DeleteContainerCommand(DiContainer container) : CommandBase("delete", "Delete the specified container", container, ["rm"],
        arguments: [SharedArguments.ContainerNameArgument])
{
    protected override async Task RunAsync(ParseResult parseResult, CancellationToken token)
    {
        var plain = parseResult.GetRequiredValue(SharedOptions.PlainOption);
        var containerName = parseResult.GetRequiredValue(SharedArguments.ContainerNameArgument);

        var socketPath = parseResult.GetRequiredValue(SharedOptions.SocketPathOption);

        logger.LogDebug("Deleting container {ContainerName}", containerName);

        if (!plain && !Spectre.Console.AnsiConsole.Confirm(
                $"Really delete container [red]{Spectre.Console.Markup.Escape(containerName)}[/]?",
                defaultValue: false))
        {
            logger.LogInformation("Deletion of container {ContainerName} cancelled", containerName);
            return;
        }

        var writer = container.Get<Func<string, UnixSocketWriter>>()(socketPath);

        var task = writer.WriteAsync<Abstractions.Data.Container[]>(new DeleteContainerSocketMessage(containerName));

        var response = plain
            ? await task
            : await Spectre.Console.SpinnerExtensions.Spinner(task);

        if (response.Error is not null)
            logger.LogDebug("Deleting container {ContainerName} was rejected: {Error}", containerName, response.Error);

        response.ExitOnError();

        logger.LogInformation("Deleted container {ContainerName}", containerName);
    }
}
