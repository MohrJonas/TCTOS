using Microsoft.Extensions.Logging;
using System.CommandLine;
using Spectre.Console;
using TCTOS.Abstractions.Data;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Client.Common;
using TCTOS.Common;

namespace TCTOS.Console.Commands.Acl;

public sealed class ShowAclCommand(DiContainer container) : CommandBase("show", "Show the rules and usage of a network ACL", container,
        arguments: [AclArguments.AclNameArgument])
{
    protected override async Task RunAsync(ParseResult parseResult, CancellationToken token)
    {
        var plain = parseResult.GetRequiredValue(SharedOptions.PlainOption);
        var aclName = parseResult.GetRequiredValue(AclArguments.AclNameArgument);
        var socketPath = parseResult.GetRequiredValue(SharedOptions.SocketPathOption);

        logger.LogDebug("Showing network ACL {AclName}", aclName);

        var writer = container.Get<Func<string, UnixSocketWriter>>()(socketPath);

        var response = await writer.WriteAsync<NetworkAclDetails>(new ShowNetworkAclSocketMessage(aclName));

        if (response.Error is not null)
            logger.LogDebug("Showing network ACL {AclName} was rejected: {Error}", aclName, response.Error);

        response.ExitOnError();

        logger.LogTrace("Showing {RuleCount} rules of network ACL {AclName}", response.Data!.Rules.Length, aclName);

        if (plain)
            DisplayPlain(response.Data!);
        else
            DisplayPretty(response.Data!);
    }

    private static void DisplayPlain(NetworkAclDetails acl)
    {
        System.Console.WriteLine($"name\t{acl.Name}");
        System.Console.WriteLine($"description\t{acl.Description ?? string.Empty}");
        System.Console.WriteLine($"usedBy\t{string.Join(",", acl.UsedBy)}");
        foreach (var rule in acl.Rules)
            System.Console.WriteLine($"{rule.Index}\t{rule.Action}\t{rule.Destination}\t{rule.Protocol}\t{rule.Port ?? string.Empty}");
    }

    private static void DisplayPretty(NetworkAclDetails acl)
    {
        AnsiConsole.MarkupLine($"[bold]Name:[/] {Markup.Escape(acl.Name)}");
        AnsiConsole.MarkupLine($"[bold]Description:[/] {Markup.Escape(acl.Description ?? "-")}");
        AnsiConsole.MarkupLine($"[bold]Used by:[/] {Markup.Escape(acl.UsedBy.Length == 0 ? "-" : string.Join(", ", acl.UsedBy))}");

        if (acl.Rules.Length == 0)
        {
            AnsiConsole.MarkupLine("[grey]No rules[/]");
            return;
        }

        var table = new Table()
            .AddColumn("#")
            .AddColumn("Action")
            .AddColumn("Destination")
            .AddColumn("Protocol")
            .AddColumn("Port");
        foreach (var rule in acl.Rules)
            table.AddRow(
                rule.Index.ToString(),
                Markup.Escape(rule.Action),
                Markup.Escape(rule.Destination),
                Markup.Escape(rule.Protocol),
                Markup.Escape(rule.Port ?? "-"));
        AnsiConsole.Write(table);
    }
}
