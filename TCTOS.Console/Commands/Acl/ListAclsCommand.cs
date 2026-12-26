using Microsoft.Extensions.Logging;
using System.CommandLine;
using Spectre.Console;
using TCTOS.Abstractions.Data;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Client.Common;
using TCTOS.Common;

namespace TCTOS.Console.Commands.Acl;

public sealed class ListAclsCommand(DiContainer container) : CommandBase("list", "List all network ACLs", container, ["ls"])
{
    protected override async Task RunAsync(ParseResult parseResult, CancellationToken token)
    {
        var plain = parseResult.GetRequiredValue(SharedOptions.PlainOption);
        var socketPath = parseResult.GetRequiredValue(SharedOptions.SocketPathOption);

        logger.LogDebug("Listing network ACLs");

        var writer = container.Get<Func<string, UnixSocketWriter>>()(socketPath);

        var response = await writer.WriteAsync<NetworkAclSummary[]>(new ListNetworkAclsSocketMessage());

        if (response.Error is not null)
            logger.LogDebug("Listing network ACLs was rejected: {Error}", response.Error);

        response.ExitOnError();

        logger.LogTrace("Listed {AclCount} network ACLs", response.Data?.Length ?? 0);

        if (plain)
            DisplayPlain(response.Data!);
        else
            DisplayPretty(response.Data!);
    }

    private static void DisplayPlain(NetworkAclSummary[] acls)
    {
        foreach (var acl in acls)
            System.Console.WriteLine($"{acl.Name}\t{acl.RuleCount}\t{string.Join(",", acl.UsedBy)}");
    }

    private static void DisplayPretty(NetworkAclSummary[] acls)
    {
        var table = new Table()
            .AddColumn("Name")
            .AddColumn("Rules")
            .AddColumn("Used by");
        foreach (var acl in acls)
            table.AddRow(
                Markup.Escape(acl.Name),
                acl.RuleCount.ToString(),
                acl.UsedBy.Length == 0 ? "-" : Markup.Escape(string.Join(", ", acl.UsedBy)));
        AnsiConsole.Write(table);
    }
}
