using Microsoft.Extensions.Logging;
using System.CommandLine;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Client.Common;
using TCTOS.Common;
using TCTOS.Operations;

namespace TCTOS.Console.Commands.Acl.Rule;

public static class RemoveAclRuleCommandArguments
{
    public static readonly Argument<int> IndexArgument = new("index")
    {
        Description = "Index of the rule to remove (1-based, see acl show)"
    };
}

public sealed class RemoveAclRuleCommand(DiContainer container) : CommandBase("remove", "Remove a rule from a network ACL", container,
        arguments: [AclArguments.AclNameArgument, RemoveAclRuleCommandArguments.IndexArgument])
{
    protected override async Task RunAsync(ParseResult parseResult, CancellationToken token)
    {
        var plain = parseResult.GetRequiredValue(SharedOptions.PlainOption);
        var aclName = parseResult.GetRequiredValue(AclArguments.AclNameArgument);
        var index = parseResult.GetRequiredValue(RemoveAclRuleCommandArguments.IndexArgument);
        var socketPath = parseResult.GetRequiredValue(SharedOptions.SocketPathOption);

        NetworkAclRuleValidator.ValidateRemoveRuleIndex(index)?.ExitWithError();

        logger.LogDebug("Removing rule {Index} from network ACL {AclName}", index, aclName);

        var writer = container.Get<Func<string, UnixSocketWriter>>()(socketPath);

        var task = writer.WriteAsync(new RemoveNetworkAclRuleSocketMessage(aclName, index));

        var response = plain
            ? await task
            : await Spectre.Console.SpinnerExtensions.Spinner(task);

        if (response.Error is not null)
            logger.LogDebug("Removing rule {Index} from network ACL {AclName} was rejected: {Error}", index, aclName, response.Error);

        response.ExitOnError();

        logger.LogInformation("Removed rule {Index} from network ACL {AclName}", index, aclName);
    }
}
