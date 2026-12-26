using TCTOS.Common;

namespace TCTOS.Console.Commands.Container.Application;

public sealed class ApplicationSubSubCommand : CommandBase
{
    public ApplicationSubSubCommand(DiContainer container) : base("application",
        "container application-related commands", container, aliases: ["app"])
    {
        Subcommands.Add(new ApplicationListCommand(container));
        Subcommands.Add(new ApplicationExportCommand(container));
    }
}