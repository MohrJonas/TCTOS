using System.CommandLine;
using System.CommandLine.Help;
using TCTOS.Common;
using TCTOS.Console.Commands.Acl;
using TCTOS.Console.Commands.Container;
using TCTOS.Console.Commands.Feature;

namespace TCTOS.Console.Commands;

public sealed class BaseCommand : RootCommand
{
    public BaseCommand(DiContainer container) : base("TheContainerControlCenter")
    {
        Options.Add(SharedOptions.PlainOption);
        Options.Add(SharedOptions.VerboseOption);
        Options.Add(SharedOptions.SocketPathOption);
        Subcommands.Add(new ContainerSubCommand(container));
        Subcommands.Add(new AclSubCommand(container));
        //Subcommands.Add(new EventsCommand(container));
        Subcommands.Add(new FeaturesCommand(container));
        Subcommands.Add(new LaunchCommand(container));
        Subcommands.Add(new ExecCommand(container));
        Subcommands.Add(new DoctorCommand(container));
        //Subcommands.Add(new InitializeOsCommand(container));
        ShowHelpWhenNoSubcommandGiven(this);
    }

    private static void ShowHelpWhenNoSubcommandGiven(Command command)
    {
        // CommandBase always installs an action (a no-op RunAsync), so groups never have a null Action.
        // No group overrides RunAsync, so replacing the action with help is safe.
        if (command.Subcommands.Count > 0)
            command.SetAction(parseResult => new HelpAction().Invoke(parseResult));
        foreach (var subcommand in command.Subcommands)
            ShowHelpWhenNoSubcommandGiven(subcommand);
    }
}