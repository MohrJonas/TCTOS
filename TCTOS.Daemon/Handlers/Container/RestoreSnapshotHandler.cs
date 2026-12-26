using Microsoft.Extensions.Logging;
using TCTOS.Abstractions;
using TCTOS.Abstractions.Data;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Common;
using TCTOS.Operations;

namespace TCTOS.Daemon.Handlers.Container;

public sealed class RestoreSnapshotHandler(DiContainer container) : IMessageHandler
{
    public Task<Result<SocketResponse>> HandleMessage(SocketMessage message) => RunCatchingAsync(async () =>
    {
        var logger = container.Get<ILogger>();

        logger.LogInformation("Handling restore snapshot message");

        var restoreMessage = (RestoreSnapshotSocketMessage)message;
        logger.LogDebug("Restore snapshot message is {Message}", restoreMessage);

        var incusClient = container.Get<IIncusClient>();

        logger.LogDebug("Running restore snapshot operation");
        var restoreResult = await SnapshotOperation.RestoreSnapshotAsync(
            restoreMessage.ContainerName,
            restoreMessage.SnapshotName,
            logger, incusClient
        );

        logger.LogDebug("Result is {Result}", restoreResult);
        return restoreResult.HasFailed
            ? new SocketResponse(error: restoreResult.Exception!.Message)
            : new SocketResponse();
    });
}
