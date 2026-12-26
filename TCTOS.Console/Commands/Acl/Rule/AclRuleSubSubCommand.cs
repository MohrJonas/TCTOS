using TCTOS.Common;

namespace TCTOS.Console.Commands.Acl.Rule;

public sealed class AclRuleSubSubCommand : CommandBase
{
    public AclRuleSubSubCommand(DiContainer container)
        : base("rule", "Network ACL rule-related commands", container)
    {
        Subcommands.Add(new AddAclRuleCommand(container));
        Subcommands.Add(new RemoveAclRuleCommand(container));
    }
}
