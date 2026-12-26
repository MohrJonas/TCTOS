using TCTOS.Common;

namespace TCTOS.Console.Commands.Container.Feature;

public sealed class FeatureSubSubCommand : CommandBase
{
    public FeatureSubSubCommand(DiContainer container)
        : base("feature", "Container feature-related commands", container)
    {
        Subcommands.Add(new AddFeatureCommand(container));
        Subcommands.Add(new RemoveFeatureCommand(container));
    }
}