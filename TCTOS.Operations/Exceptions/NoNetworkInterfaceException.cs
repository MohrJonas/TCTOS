namespace TCTOS.Operations.Exceptions;

public sealed class NoNetworkInterfaceException(string containerName)
    : Exception($"Container \"{containerName}\" has no network interface to attach ACLs to");
