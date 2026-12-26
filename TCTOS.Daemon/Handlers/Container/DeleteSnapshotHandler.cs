using Microsoft.Extensions.Logging;
using TCTOS.Abstractions;
using TCTOS.Abstractions.Data;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Common;
using TCTOS.Operations;

namespace TCTOS.Daemon.Handlers.Container;

public sealed class DeleteSnapshotHandler(DiContainer container) : IMessageHandler
{
    public Task<Result<SocketResponse>> HandleMessage(SocketMessage message) => RunCatchingAsync(async () =>
    {
        var logger = container.Get<ILogger>();

        logger.LogInformation("Handling delete snapshot message");

        var deleteMessage = (DeleteSnapshotSocketMessage)message;
        logger.LogDebug("Delete snapshot message is {Message}", deleteMessage);

        var incusClient = container.Get<IIncusClient>();

        logger.LogDebug("Running delete snapshot operation");
        var deleteResult = await SnapshotOperation.DeleteSnapshotAsync(
            deleteMessage.ContainerName,
            deleteMessage.SnapshotName,
            logger, incusClient
        );

        logger.LogDebug("Result is {Result}", deleteResult);
        return deleteResult.HasFailed
            ? new SocketResponse(error: deleteResult.Exception!.Message)
            : new SocketResponse();
    });
}
