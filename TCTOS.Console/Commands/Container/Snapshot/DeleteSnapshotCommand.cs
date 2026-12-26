using Microsoft.Extensions.Logging;
using System.CommandLine;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Client.Common;
using TCTOS.Common;

namespace TCTOS.Console.Commands.Container.Snapshot;

public static class DeleteSnapshotCommandArguments
{
    public static readonly Argument<string> SnapshotNameArgument = new("snapshot_name")
    {
        Description = "Name of the snapshot to delete"
    };
}

public sealed class DeleteSnapshotCommand(DiContainer container) : CommandBase("delete", "Delete a snapshot of the specified container", container, ["rm"],
        arguments: [SharedArguments.ContainerNameArgument, DeleteSnapshotCommandArguments.SnapshotNameArgument])
{
    protected override async Task RunAsync(ParseResult parseResult, CancellationToken token)
    {
        var plain = parseResult.GetRequiredValue(SharedOptions.PlainOption);
        var containerName = parseResult.GetRequiredValue(SharedArguments.ContainerNameArgument);
        var snapshotName = parseResult.GetRequiredValue(DeleteSnapshotCommandArguments.SnapshotNameArgument);

        var socketPath = parseResult.GetRequiredValue(SharedOptions.SocketPathOption);

        logger.LogDebug("Deleting snapshot {SnapshotName} of container {ContainerName}", snapshotName, containerName);

        var writer = container.Get<Func<string, UnixSocketWriter>>()(socketPath);

        var task = writer.WriteAsync(new DeleteSnapshotSocketMessage(containerName, snapshotName));

        var response = plain
            ? await task
            : await Spectre.Console.SpinnerExtensions.Spinner(task);

        if (response.Error is not null)
            logger.LogDebug("Deleting snapshot {SnapshotName} of container {ContainerName} was rejected: {Error}", snapshotName, containerName, response.Error);

        response.ExitOnError();

        logger.LogInformation("Deleted snapshot {SnapshotName} of container {ContainerName}", snapshotName, containerName);
    }
}
