namespace TCTOS.Operations.Exceptions;

public sealed class SnapshotAlreadyExistsException(string containerName, string snapshotName)
    : Exception($"Snapshot \"{snapshotName}\" already exists for container \"{containerName}\"");
