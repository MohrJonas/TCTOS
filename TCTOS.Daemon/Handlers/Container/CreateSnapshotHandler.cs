using Microsoft.Extensions.Logging;
using TCTOS.Abstractions;
using TCTOS.Abstractions.Data;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Common;
using TCTOS.Operations;

namespace TCTOS.Daemon.Handlers.Container;

public sealed class CreateSnapshotHandler(DiContainer container) : IMessageHandler
{
    public Task<Result<SocketResponse>> HandleMessage(SocketMessage message) => RunCatchingAsync(async () =>
    {
        var logger = container.Get<ILogger>();

        logger.LogInformation("Handling create snapshot message");

        var createMessage = (CreateSnapshotSocketMessage)message;
        logger.LogDebug("Create snapshot message is {Message}", createMessage);

        var snapshotName = createMessage.SnapshotName ?? DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
        logger.LogDebug("Using snapshot name {SnapshotName}", snapshotName);

        var incusClient = container.Get<IIncusClient>();

        logger.LogDebug("Running create snapshot operation");
        var createResult = await SnapshotOperation.CreateSnapshotAsync(
            createMessage.ContainerName,
            snapshotName,
            logger, incusClient
        );

        logger.LogDebug("Result is {Result}", createResult);
        return createResult.HasFailed
            ? new SocketResponse(error: createResult.Exception!.Message)
            : new SocketResponse();
    });
}
