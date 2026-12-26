using Microsoft.Extensions.Logging;
using TCTOS.Abstractions;
using TCTOS.Abstractions.Data;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Common;
using TCTOS.Operations;

namespace TCTOS.Daemon.Handlers.Network;

public sealed class RemoveNetworkAclRuleHandler(DiContainer container) : IMessageHandler
{
    public Task<Result<SocketResponse>> HandleMessage(SocketMessage message) => RunCatchingAsync(async () =>
    {
        var logger = container.Get<ILogger>();

        logger.LogInformation("Handling remove network ACL rule message");

        var removeMessage = (RemoveNetworkAclRuleSocketMessage)message;
        logger.LogDebug("Remove network ACL rule message is {Message}", removeMessage);

        var incusClient = container.Get<IIncusClient>();

        var removeResult = await NetworkAclOperation.RemoveRuleAsync(
            removeMessage.AclName,
            removeMessage.Index,
            logger, incusClient
        );

        logger.LogDebug("Result is {Result}", removeResult);
        return removeResult.HasFailed
            ? new SocketResponse(error: removeResult.Exception!.Message)
            : new SocketResponse();
    });
}
