namespace TCTOS.Operations.Exceptions;

public sealed class SystemdNotReadyException(string containerName, string? lastState)
    : Exception(
        $"systemd in container \"{containerName}\" did not become ready (last state: {lastState ?? "unknown"}).");
