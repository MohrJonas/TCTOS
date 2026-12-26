using TCTOS.Common;
using TCTOS.Console.Commands.Container.Application;

namespace TCTOS.Console.Commands.Container.Binary;

public sealed class BinarySubSubCommand : CommandBase
{
    public BinarySubSubCommand(DiContainer container) : base("binary",
        "container binary-related commands", container, ["bin"])
    {
        Subcommands.Add(new BinaryListCommand(container));
        Subcommands.Add(new BinaryExportCommand(container));
    }
}