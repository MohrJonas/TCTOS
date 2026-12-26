using Microsoft.Extensions.Logging;
using TCTOS.Abstractions;
using TCTOS.Abstractions.Data;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Common;
using TCTOS.Operations;

namespace TCTOS.Daemon.Handlers.Network;

public sealed class CreateNetworkAclHandler(DiContainer container) : IMessageHandler
{
    public Task<Result<SocketResponse>> HandleMessage(SocketMessage message) => RunCatchingAsync(async () =>
    {
        var logger = container.Get<ILogger>();

        logger.LogInformation("Handling create network ACL message");

        var createMessage = (CreateNetworkAclSocketMessage)message;
        logger.LogDebug("Create network ACL message is {Message}", createMessage);

        var incusClient = container.Get<IIncusClient>();

        var createResult = await NetworkAclOperation.CreateAsync(
            createMessage.AclName,
            createMessage.Description,
            logger, incusClient
        );

        logger.LogDebug("Result is {Result}", createResult);
        return createResult.HasFailed
            ? new SocketResponse(error: createResult.Exception!.Message)
            : new SocketResponse();
    });
}
