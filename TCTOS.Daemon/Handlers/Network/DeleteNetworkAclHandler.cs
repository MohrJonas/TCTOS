using Microsoft.Extensions.Logging;
using TCTOS.Abstractions;
using TCTOS.Abstractions.Data;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Common;
using TCTOS.Operations;

namespace TCTOS.Daemon.Handlers.Network;

public sealed class DeleteNetworkAclHandler(DiContainer container) : IMessageHandler
{
    public Task<Result<SocketResponse>> HandleMessage(SocketMessage message) => RunCatchingAsync(async () =>
    {
        var logger = container.Get<ILogger>();

        logger.LogInformation("Handling delete network ACL message");

        var deleteMessage = (DeleteNetworkAclSocketMessage)message;
        logger.LogDebug("Delete network ACL message is {Message}", deleteMessage);

        var incusClient = container.Get<IIncusClient>();

        var deleteResult = await NetworkAclOperation.DeleteAsync(deleteMessage.AclName, logger, incusClient);

        logger.LogDebug("Result is {Result}", deleteResult);
        return deleteResult.HasFailed
            ? new SocketResponse(error: deleteResult.Exception!.Message)
            : new SocketResponse();
    });
}
