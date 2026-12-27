using Microsoft.Extensions.Logging;
using System.CommandLine;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Client.Common;
using TCTOS.Common;
using TCTOS.Operations;

namespace TCTOS.Console.Commands.Container.Snapshot;

public static class CreateSnapshotCommandArguments
{
    public static readonly Argument<string?> SnapshotNameArgument = new("snapshot_name")
    {
        Description = "Name of the snapshot. Defaults to the current UTC timestamp",
        Arity = ArgumentArity.ZeroOrOne
    };
}

public sealed class CreateSnapshotCommand(DiContainer container) : CommandBase("create", "Create a snapshot of the specified container", container,
        arguments: [SharedArguments.ContainerNameArgument, CreateSnapshotCommandArguments.SnapshotNameArgument])
{
    protected override async Task RunAsync(ParseResult parseResult, CancellationToken token)
    {
        var plain = parseResult.GetRequiredValue(SharedOptions.PlainOption);
        var containerName = parseResult.GetRequiredValue(SharedArguments.ContainerNameArgument);
        var snapshotName = parseResult.GetValue(CreateSnapshotCommandArguments.SnapshotNameArgument)
                           ?? SnapshotNameGenerator.Default(DateTime.UtcNow);

        var socketPath = parseResult.GetRequiredValue(SharedOptions.SocketPathOption);

        logger.LogDebug("Creating snapshot {SnapshotName} of container {ContainerName}", snapshotName, containerName);

        var writer = container.Get<Func<string, UnixSocketWriter>>()(socketPath);

        var task = writer.WriteAsync(new CreateSnapshotSocketMessage
        {
            ContainerName = containerName,
            SnapshotName = snapshotName
        });

        var response = plain
            ? await task
            : await Spectre.Console.SpinnerExtensions.Spinner(task);

        if (response.Error is not null)
            logger.LogDebug("Creating snapshot {SnapshotName} of container {ContainerName} was rejected: {Error}", snapshotName, containerName, response.Error);

        response.ExitOnError();

        logger.LogInformation("Created snapshot {SnapshotName} of container {ContainerName}", snapshotName, containerName);
    }
}
