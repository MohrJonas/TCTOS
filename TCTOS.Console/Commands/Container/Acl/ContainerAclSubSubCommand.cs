using TCTOS.Common;

namespace TCTOS.Console.Commands.Container.Acl;

public sealed class ContainerAclSubSubCommand : CommandBase
{
    public ContainerAclSubSubCommand(DiContainer container)
        : base("acl", "Container network ACL-related commands", container)
    {
        Subcommands.Add(new AttachAclCommand(container));
        Subcommands.Add(new DetachAclCommand(container));
    }
}
