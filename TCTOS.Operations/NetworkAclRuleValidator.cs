namespace TCTOS.Operations;

public static class NetworkAclRuleValidator
{
    // Action and protocol are expected to be lowercased already.
    public static string? ValidateAddRule(string action, string? protocol, string? port, int? index)
    {
        if (action is not ("allow" or "deny"))
            return "--action must be allow or deny";
        if (protocol is not (null or "tcp" or "udp"))
            return "--protocol must be tcp or udp";
        if (port is not null && protocol is null)
            return "--port requires --protocol tcp or --protocol udp";
        if (index is < 1)
            return "--index must be 1 or greater";
        return null;
    }

    public static string? ValidateRemoveRuleIndex(int index) =>
        index < 1 ? "The rule index must be 1 or greater" : null;
}
