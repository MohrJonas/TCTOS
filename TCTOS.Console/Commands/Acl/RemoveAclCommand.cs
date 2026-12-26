using Microsoft.Extensions.Logging;
using System.CommandLine;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Client.Common;
using TCTOS.Common;

namespace TCTOS.Console.Commands.Acl;

public sealed class RemoveAclCommand(DiContainer container) : CommandBase("remove", "Remove a network ACL", container,
        arguments: [AclArguments.AclNameArgument])
{
    protected override async Task RunAsync(ParseResult parseResult, CancellationToken token)
    {
        var plain = parseResult.GetRequiredValue(SharedOptions.PlainOption);
        var aclName = parseResult.GetRequiredValue(AclArguments.AclNameArgument);
        var socketPath = parseResult.GetRequiredValue(SharedOptions.SocketPathOption);

        logger.LogDebug("Removing network ACL {AclName}", aclName);

        var writer = container.Get<Func<string, UnixSocketWriter>>()(socketPath);

        var task = writer.WriteAsync(new DeleteNetworkAclSocketMessage(aclName));

        var response = plain
            ? await task
            : await Spectre.Console.SpinnerExtensions.Spinner(task);

        if (response.Error is not null)
            logger.LogDebug("Removing network ACL {AclName} was rejected: {Error}", aclName, response.Error);

        response.ExitOnError();

        logger.LogInformation("Removed network ACL {AclName}", aclName);
    }
}
