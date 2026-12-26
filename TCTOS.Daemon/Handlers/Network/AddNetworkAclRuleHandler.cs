using Microsoft.Extensions.Logging;
using TCTOS.Abstractions;
using TCTOS.Abstractions.Data;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Common;
using TCTOS.Operations;

namespace TCTOS.Daemon.Handlers.Network;

public sealed class AddNetworkAclRuleHandler(DiContainer container) : IMessageHandler
{
    public Task<Result<SocketResponse>> HandleMessage(SocketMessage message) => RunCatchingAsync(async () =>
    {
        var logger = container.Get<ILogger>();

        logger.LogInformation("Handling add network ACL rule message");

        var addMessage = (AddNetworkAclRuleSocketMessage)message;
        logger.LogDebug("Add network ACL rule message is {Message}", addMessage);

        var incusClient = container.Get<IIncusClient>();

        var addResult = await NetworkAclOperation.AddRuleAsync(
            addMessage.AclName,
            addMessage.Action,
            addMessage.Destination,
            addMessage.Protocol,
            addMessage.Port,
            addMessage.Index,
            logger, incusClient
        );

        if (addResult.HasFailed)
        {
            logger.LogError(addResult.Exception!, "Adding rule to network ACL {AclName} failed", addMessage.AclName);
            return new SocketResponse(error: addResult.Exception!.Message);
        }

        var warning = addResult.GetOrThrow();
        return warning is null
            ? new SocketResponse()
            : new SocketResponse { Message = warning };
    });
}
