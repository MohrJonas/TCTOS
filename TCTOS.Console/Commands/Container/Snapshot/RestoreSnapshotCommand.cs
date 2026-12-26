using Microsoft.Extensions.Logging;
using System.CommandLine;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Client.Common;
using TCTOS.Common;

namespace TCTOS.Console.Commands.Container.Snapshot;

public static class RestoreSnapshotCommandArguments
{
    public static readonly Argument<string> SnapshotNameArgument = new("snapshot_name")
    {
        Description = "Name of the snapshot to restore"
    };
}

public sealed class RestoreSnapshotCommand(DiContainer container) : CommandBase("restore", "Restore a container to a snapshot of the specified container", container,
        arguments: [SharedArguments.ContainerNameArgument, RestoreSnapshotCommandArguments.SnapshotNameArgument])
{
    protected override async Task RunAsync(ParseResult parseResult, CancellationToken token)
    {
        var plain = parseResult.GetRequiredValue(SharedOptions.PlainOption);
        var containerName = parseResult.GetRequiredValue(SharedArguments.ContainerNameArgument);
        var snapshotName = parseResult.GetRequiredValue(RestoreSnapshotCommandArguments.SnapshotNameArgument);

        var socketPath = parseResult.GetRequiredValue(SharedOptions.SocketPathOption);

        logger.LogDebug("Restoring snapshot {SnapshotName} of container {ContainerName}", snapshotName, containerName);

        var writer = container.Get<Func<string, UnixSocketWriter>>()(socketPath);

        var task = writer.WriteAsync(new RestoreSnapshotSocketMessage(containerName, snapshotName));

        var response = plain
            ? await task
            : await Spectre.Console.SpinnerExtensions.Spinner(task);

        if (response.Error is not null)
            logger.LogDebug("Restoring snapshot {SnapshotName} of container {ContainerName} was rejected: {Error}", snapshotName, containerName, response.Error);

        response.ExitOnError();

        logger.LogInformation("Restored snapshot {SnapshotName} of container {ContainerName}", snapshotName, containerName);
    }
}
