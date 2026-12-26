namespace TCTOS.Operations.Exceptions;

public sealed class ContainerNetworkTimeoutException(string containerName, TimeSpan timeout)
    : Exception($"Container \"{containerName}\" did not get a network address on eth0 within {timeout.TotalMinutes} minutes");
