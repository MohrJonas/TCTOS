using Microsoft.Extensions.Logging;
using TCTOS.Abstractions;
using TCTOS.Abstractions.Data;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Common;
using TCTOS.Operations;

namespace TCTOS.Daemon.Handlers.Network;

public sealed class ShowNetworkAclHandler(DiContainer container) : IMessageHandler
{
    public Task<Result<SocketResponse>> HandleMessage(SocketMessage message) => RunCatchingAsync(async () =>
    {
        var logger = container.Get<ILogger>();

        logger.LogInformation("Handling show network ACL message");

        var showMessage = (ShowNetworkAclSocketMessage)message;
        logger.LogDebug("Show network ACL message is {Message}", showMessage);

        var incusClient = container.Get<IIncusClient>();

        var showResult = await NetworkAclOperation.ShowAsync(showMessage.AclName, logger, incusClient);
        if (showResult.HasFailed)
        {
            logger.LogError(showResult.Exception!, "Showing network ACL {AclName} failed", showMessage.AclName);
            return new SocketResponse(error: showResult.Exception!.Message);
        }

        return new SocketResponse(data: showResult.GetOrThrow());
    });
}
