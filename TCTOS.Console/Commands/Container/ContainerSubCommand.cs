using System.CommandLine;
using TCTOS.Common;
using TCTOS.Console.Commands.Container.Acl;
using TCTOS.Console.Commands.Container.Application;
using TCTOS.Console.Commands.Container.Binary;
using TCTOS.Console.Commands.Container.Feature;
using TCTOS.Console.Commands.Container.Provision;
using TCTOS.Console.Commands.Container.Snapshot;

namespace TCTOS.Console.Commands.Container;

public sealed class ContainerSubCommand : Command
{
    public ContainerSubCommand(DiContainer container) : base("container", "Container-related operations")
    {
        Aliases.Add("ct");
        Subcommands.Add(new ProvisionSubSubCommand(container));
        Subcommands.Add(new FeatureSubSubCommand(container));
        Subcommands.Add(new ListContainersCommand(container));
        Subcommands.Add(new StartContainerCommand(container));
        Subcommands.Add(new StopContainerCommand(container));
        Subcommands.Add(new CreateContainerCommand(container));
        Subcommands.Add(new BinarySubSubCommand(container));
        Subcommands.Add(new ApplicationSubSubCommand(container));
        Subcommands.Add(new DeleteContainerCommand(container));
        Subcommands.Add(new ContainerShellCommand(container));
        Subcommands.Add(new SnapshotSubSubCommand(container));
        Subcommands.Add(new ContainerAclSubSubCommand(container));
    }
}