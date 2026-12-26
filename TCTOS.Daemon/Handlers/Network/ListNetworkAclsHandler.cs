using Microsoft.Extensions.Logging;
using TCTOS.Abstractions;
using TCTOS.Abstractions.Data;
using TCTOS.Common;
using TCTOS.Operations;

namespace TCTOS.Daemon.Handlers.Network;

public sealed class ListNetworkAclsHandler(DiContainer container) : IMessageHandler
{
    public Task<Result<SocketResponse>> HandleMessage(SocketMessage message) => RunCatchingAsync(async () =>
    {
        var logger = container.Get<ILogger>();

        logger.LogInformation("Handling list network ACLs message");

        var incusClient = container.Get<IIncusClient>();

        var listResult = await NetworkAclOperation.ListAsync(logger, incusClient);
        if (listResult.HasFailed)
        {
            logger.LogError(listResult.Exception!, "Listing network ACLs failed");
            return new SocketResponse(error: listResult.Exception!.Message);
        }

        return new SocketResponse(data: listResult.GetOrThrow());
    });
}
