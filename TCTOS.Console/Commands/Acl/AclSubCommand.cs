using System.CommandLine;
using TCTOS.Common;
using TCTOS.Console.Commands.Acl.Rule;

namespace TCTOS.Console.Commands.Acl;

public sealed class AclSubCommand : Command
{
    public AclSubCommand(DiContainer container) : base("acl", "Network ACL-related operations")
    {
        Subcommands.Add(new AddAclCommand(container));
        Subcommands.Add(new ListAclsCommand(container));
        Subcommands.Add(new ShowAclCommand(container));
        Subcommands.Add(new RemoveAclCommand(container));
        Subcommands.Add(new AclRuleSubSubCommand(container));
    }
}
