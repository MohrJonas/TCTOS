using Microsoft.Extensions.Logging;
using TCTOS.Abstractions;
using TCTOS.Abstractions.Data;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Common;
using TCTOS.Operations;

namespace TCTOS.Daemon.Handlers.Network;

public sealed class AttachNetworkAclsHandler(DiContainer container) : IMessageHandler
{
    public Task<Result<SocketResponse>> HandleMessage(SocketMessage message) => RunCatchingAsync(async () =>
    {
        var logger = container.Get<ILogger>();

        logger.LogInformation("Handling attach network ACLs message");

        var attachMessage = (AttachNetworkAclsSocketMessage)message;
        logger.LogDebug("Attach network ACLs message is {Message}", attachMessage);

        var incusClient = container.Get<IIncusClient>();

        var attachResult = await ContainerNetworkAclOperation.AttachAsync(
            attachMessage.ContainerName,
            attachMessage.AclNames,
            logger, incusClient
        );

        logger.LogDebug("Result is {Result}", attachResult);
        return attachResult.HasFailed
            ? new SocketResponse(error: attachResult.Exception!.Message)
            : new SocketResponse();
    });
}
