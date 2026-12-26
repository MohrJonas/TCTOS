namespace TCTOS.Operations.Exceptions;

public sealed class NetworkAclNotAttachedException(string containerName, string aclName)
    : Exception($"Network ACL \"{aclName}\" is not attached to container \"{containerName}\"");
