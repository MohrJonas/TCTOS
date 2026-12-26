namespace TCTOS.Operations.Exceptions;

public sealed class InvalidNetworkAclRuleException(string reason)
    : Exception(reason);
