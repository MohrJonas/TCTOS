using Microsoft.Extensions.Logging;
using System.CommandLine;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Abstractions;
using TCTOS.Client.Common;
using TCTOS.Common;
using TCTOS.Features.Abstractions;

namespace TCTOS.Console.Commands.Container;

public sealed class StartContainerCommand(DiContainer container) : CommandBase("start", "Start the container", container, ["up"], arguments: [SharedArguments.ContainerNameArgument])
{
    protected override async Task RunAsync(ParseResult parseResult, CancellationToken token)
    {
        var plain = parseResult.GetRequiredValue(SharedOptions.PlainOption);
        var containerName = parseResult.GetRequiredValue(SharedArguments.ContainerNameArgument);
        var socketPath = parseResult.GetRequiredValue(SharedOptions.SocketPathOption);

        logger.LogDebug("Starting container {ContainerName}", containerName);

        var writer = container.Get<Func<string, UnixSocketWriter>>()(socketPath);

        var userInformationCollector = container.Get<IUserInformationCollector>();

        var task = writer.WriteAsync(new StartContainerSocketMessage
        {
            ContainerName = containerName,
            StartupReason = StartupReason.ManualStart,
            Gid = userInformationCollector.GetGid(),
            Uid = userInformationCollector.GetUid(),
            Environment = GetAllEnvironmentVariables()
        });

        var response = plain
            ? await task
            : await Spectre.Console.SpinnerExtensions.Spinner(task);

        if (response.Error is not null)
            logger.LogDebug("Starting container {ContainerName} was rejected: {Error}", containerName, response.Error);

        response.ExitOnError();

        logger.LogInformation("Started container {ContainerName}", containerName);

        if (response.Message != null)
            Spectre.Console.AnsiConsole.MarkupLine($"[yellow]{Spectre.Console.Markup.Escape(response.Message)}[/]");
    }

    private static Dictionary<string, string> GetAllEnvironmentVariables()
    {
        Dictionary<string, string> vars = [];
        var rawVars = Environment.GetEnvironmentVariables();
        foreach (string key in rawVars.Keys)
            vars[key] = (string)rawVars[key]!;
        return vars;
    }
}