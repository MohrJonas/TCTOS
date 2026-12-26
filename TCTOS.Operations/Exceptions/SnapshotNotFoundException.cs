namespace TCTOS.Operations.Exceptions;

public sealed class SnapshotNotFoundException(string containerName, string snapshotName)
    : Exception($"Snapshot \"{snapshotName}\" does not exist for container \"{containerName}\"");
