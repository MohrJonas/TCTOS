namespace TCTOS.Operations.Exceptions;

public sealed class NetworkAclAlreadyExistsException(string name)
    : Exception($"Network ACL \"{name}\" already exists");
