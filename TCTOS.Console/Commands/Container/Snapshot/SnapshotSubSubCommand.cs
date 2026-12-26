using TCTOS.Common;

namespace TCTOS.Console.Commands.Container.Snapshot;

public sealed class SnapshotSubSubCommand : CommandBase
{
    public SnapshotSubSubCommand(DiContainer container)
        : base("snapshot", "Container snapshot-related commands", container, ["snap"])
    {
        Subcommands.Add(new CreateSnapshotCommand(container));
        Subcommands.Add(new ListSnapshotsCommand(container));
        Subcommands.Add(new DeleteSnapshotCommand(container));
        Subcommands.Add(new RestoreSnapshotCommand(container));
    }
}
