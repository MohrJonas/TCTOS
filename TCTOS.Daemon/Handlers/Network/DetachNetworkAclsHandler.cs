using Microsoft.Extensions.Logging;
using TCTOS.Abstractions;
using TCTOS.Abstractions.Data;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Common;
using TCTOS.Operations;

namespace TCTOS.Daemon.Handlers.Network;

public sealed class DetachNetworkAclsHandler(DiContainer container) : IMessageHandler
{
    public Task<Result<SocketResponse>> HandleMessage(SocketMessage message) => RunCatchingAsync(async () =>
    {
        var logger = container.Get<ILogger>();

        logger.LogInformation("Handling detach network ACLs message");

        var detachMessage = (DetachNetworkAclsSocketMessage)message;
        logger.LogDebug("Detach network ACLs message is {Message}", detachMessage);

        var incusClient = container.Get<IIncusClient>();

        var detachResult = await ContainerNetworkAclOperation.DetachAsync(
            detachMessage.ContainerName,
            detachMessage.AclNames,
            logger, incusClient
        );

        logger.LogDebug("Result is {Result}", detachResult);
        return detachResult.HasFailed
            ? new SocketResponse(error: detachResult.Exception!.Message)
            : new SocketResponse();
    });
}
