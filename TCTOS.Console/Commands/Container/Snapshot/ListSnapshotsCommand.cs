using Microsoft.Extensions.Logging;
using System.CommandLine;
using Spectre.Console;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Client.Common;
using TCTOS.Common;

namespace TCTOS.Console.Commands.Container.Snapshot;

public sealed class ListSnapshotsCommand(DiContainer container) : CommandBase("list", "List all snapshots of the specified container", container, ["ls"],
        arguments: [SharedArguments.ContainerNameArgument])
{
    private const string DateFormat = "yyyy-MM-dd HH:mm:ss";

    protected override async Task RunAsync(ParseResult parseResult, CancellationToken token)
    {
        var plain = parseResult.GetRequiredValue(SharedOptions.PlainOption);
        var containerName = parseResult.GetRequiredValue(SharedArguments.ContainerNameArgument);
        var socketPath = parseResult.GetRequiredValue(SharedOptions.SocketPathOption);

        logger.LogDebug("Listing snapshots of container {ContainerName}", containerName);

        var writer = container.Get<Func<string, UnixSocketWriter>>()(socketPath);

        var response = await writer.WriteAsync<Abstractions.Data.Snapshot[]>(new ListSnapshotsSocketMessage(containerName));

        if (response.Error is not null)
            logger.LogDebug("Listing snapshots of container {ContainerName} was rejected: {Error}", containerName, response.Error);

        response.ExitOnError();

        logger.LogTrace("Listed {SnapshotCount} snapshots of container {ContainerName}", response.Data?.Length ?? 0, containerName);

        if (plain)
            DisplayPlain(response.Data!);
        else
            DisplayPretty(response.Data!);
    }

    private static void DisplayPlain(Abstractions.Data.Snapshot[] snapshots)
    {
        foreach (var snapshot in snapshots)
            System.Console.WriteLine($"{snapshot.SnapshotName}\t{snapshot.CreatedAt?.ToString(DateFormat) ?? string.Empty}\t{snapshot.Stateful}\t{snapshot.Size?.ToString() ?? string.Empty}\t{snapshot.ExpiresAt?.ToString(DateFormat) ?? string.Empty}");
    }

    private static void DisplayPretty(Abstractions.Data.Snapshot[] snapshots)
    {
        var table = new Table()
            .AddColumn("Name")
            .AddColumn("Created")
            .AddColumn("Stateful")
            .AddColumn("Size")
            .AddColumn("Expires");
        foreach (var snapshot in snapshots)
            table.AddRow(
                snapshot.SnapshotName,
                snapshot.CreatedAt?.ToString(DateFormat) ?? "-",
                snapshot.Stateful ? "yes" : "no",
                snapshot.Size?.ToString() ?? "-",
                snapshot.ExpiresAt?.ToString(DateFormat) ?? "-");
        AnsiConsole.Write(table);
    }
}
