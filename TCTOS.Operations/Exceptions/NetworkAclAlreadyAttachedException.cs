namespace TCTOS.Operations.Exceptions;

public sealed class NetworkAclAlreadyAttachedException(string containerName, string aclName)
    : Exception($"Network ACL \"{aclName}\" is already attached to container \"{containerName}\"");
