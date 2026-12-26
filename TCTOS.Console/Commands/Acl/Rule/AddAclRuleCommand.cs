using Microsoft.Extensions.Logging;
using System.CommandLine;
using Spectre.Console;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Client.Common;
using TCTOS.Common;

namespace TCTOS.Console.Commands.Acl.Rule;

public static class AddAclRuleCommandOptions
{
    public static readonly Option<string> ActionOption = new("--action")
    {
        Description = "Action for matching egress traffic: allow or deny",
        Required = true
    };

    public static readonly Option<string> ToOption = new("--to")
    {
        Description = "Destination IP address or CIDR range (IPv4 or IPv6)",
        Required = true
    };

    public static readonly Option<string?> ProtocolOption = new("--protocol")
    {
        Description = "Protocol to match: tcp or udp. Omit to match all protocols"
    };

    public static readonly Option<string?> PortOption = new("--port")
    {
        Description = "Destination port or range, e.g. 443 or 8000-8100. Requires --protocol"
    };

    public static readonly Option<int?> IndexOption = new("--index")
    {
        Description = "Position to insert the rule at (1-based). Appends to the end when omitted"
    };
}

public sealed class AddAclRuleCommand(DiContainer container) : CommandBase("add", "Add an egress rule to a network ACL", container,
        arguments: [AclArguments.AclNameArgument],
        options:
        [
            AddAclRuleCommandOptions.ActionOption,
            AddAclRuleCommandOptions.ToOption,
            AddAclRuleCommandOptions.ProtocolOption,
            AddAclRuleCommandOptions.PortOption,
            AddAclRuleCommandOptions.IndexOption
        ])
{
    protected override async Task RunAsync(ParseResult parseResult, CancellationToken token)
    {
        var plain = parseResult.GetRequiredValue(SharedOptions.PlainOption);
        var aclName = parseResult.GetRequiredValue(AclArguments.AclNameArgument);
        var action = parseResult.GetRequiredValue(AddAclRuleCommandOptions.ActionOption).ToLowerInvariant();
        var destination = parseResult.GetRequiredValue(AddAclRuleCommandOptions.ToOption);
        var protocol = parseResult.GetValue(AddAclRuleCommandOptions.ProtocolOption)?.ToLowerInvariant();
        var port = parseResult.GetValue(AddAclRuleCommandOptions.PortOption);
        var index = parseResult.GetValue(AddAclRuleCommandOptions.IndexOption);
        var socketPath = parseResult.GetRequiredValue(SharedOptions.SocketPathOption);

        if (action is not ("allow" or "deny"))
            "--action must be allow or deny".ExitWithError();
        if (protocol is not (null or "tcp" or "udp"))
            "--protocol must be tcp or udp".ExitWithError();
        if (port is not null && protocol is null)
            "--port requires --protocol tcp or --protocol udp".ExitWithError();
        if (index is < 1)
            "--index must be 1 or greater".ExitWithError();

        logger.LogDebug("Adding {Action} rule to network ACL {AclName}", action, aclName);

        var writer = container.Get<Func<string, UnixSocketWriter>>()(socketPath);

        var task = writer.WriteAsync(new AddNetworkAclRuleSocketMessage(aclName, action, destination, protocol, port, index));

        var response = plain
            ? await task
            : await Spectre.Console.SpinnerExtensions.Spinner(task);

        if (response.Error is not null)
            logger.LogDebug("Adding rule to network ACL {AclName} was rejected: {Error}", aclName, response.Error);

        response.ExitOnError();

        if (response.Message is not null)
        {
            if (plain)
                System.Console.WriteLine(response.Message);
            else
                AnsiConsole.MarkupLine($"[yellow]{Markup.Escape(response.Message)}[/]");
        }

        logger.LogInformation("Added {Action} rule to network ACL {AclName}", action, aclName);
    }
}
