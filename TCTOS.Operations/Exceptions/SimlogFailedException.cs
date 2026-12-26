namespace TCTOS.Operations.Exceptions;

public sealed class SimlogFailedException(string containerName, int? exitCode, string? error)
    : Exception(
        $"simlog failed in container \"{containerName}\" (exit code: {exitCode?.ToString() ?? "unknown"}, error: {error ?? "none"}). " +
        "Is the container provisioned? Run 'ct provision' first.");
