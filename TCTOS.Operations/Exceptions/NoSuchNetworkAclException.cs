namespace TCTOS.Operations.Exceptions;

public sealed class NoSuchNetworkAclException(string name)
    : Exception($"Network ACL \"{name}\" does not exist");
