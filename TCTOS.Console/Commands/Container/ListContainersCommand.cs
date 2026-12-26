using Microsoft.Extensions.Logging;
using System.CommandLine;
using Spectre.Console;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Client.Common;
using TCTOS.Common;
using Spectre.Console.Rendering;

namespace TCTOS.Console.Commands.Container;

public sealed class ListContainersCommand(DiContainer container) : CommandBase("list", "List all containers", container, ["ls"])
{
    protected override async Task RunAsync(ParseResult parseResult, CancellationToken token)
    {
        var plain = parseResult.GetRequiredValue(SharedOptions.PlainOption);
        var socketPath = parseResult.GetRequiredValue(SharedOptions.SocketPathOption);

        logger.LogDebug("Listing containers");

        var writer = container.Get<Func<string, UnixSocketWriter>>()(socketPath);

        var response = await writer.WriteAsync<Abstractions.Data.Container[]>(new ListContainersSocketMessage());

        if (response.Error is not null)
            logger.LogDebug("Listing containers was rejected: {Error}", response.Error);

        response.ExitOnError();

        logger.LogTrace("Listed {ContainerCount} containers", response.Data?.Length ?? 0);

        if (plain)
            DisplayPlain(response.Data!);
        else
            DisplayPretty(response.Data!);
    }

    private static void DisplayPlain(Abstractions.Data.Container[] instances)
    {
        foreach (var instance in instances)
            System.Console.WriteLine($"{instance.ContainerName}\t{instance.Description}\t{instance.Status}\t{string.Join(", ", instance.EnabledFeatures)}");
    }

    private static void DisplayPretty(Abstractions.Data.Container[] instances)
    {
        var table = new Table()
            .AddColumn("Name")
            .AddColumn("Description")
            .AddColumn("Status")
            .AddColumn("Features");
        foreach (var instance in instances)
            table.AddRow(CreateTableRow(instance));
        AnsiConsole.Write(table);
    }

    private static IRenderable[] CreateTableRow(Abstractions.Data.Container container) => [
        WriteWithColor(container.ContainerName, container.Color),
        WriteWithColor(container.Description ?? string.Empty, container.Color),
        WriteWithColor(container.Status, container.Color),
        WriteWithColor(string.Join(", ", container.EnabledFeatures.Order()), container.Color)
    ];

    private static Markup WriteWithColor(string text, Abstractions.Data.Color color) => new(text, Style.Plain.Foreground(color.AsSpectreColor()));
}