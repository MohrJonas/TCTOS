namespace TCTOS.Operations.Exceptions;

public sealed class NoSuchNetworkAclRuleException(string aclName, int index)
    : Exception($"Network ACL \"{aclName}\" has no rule with index {index}");
