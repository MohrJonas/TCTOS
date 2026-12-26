using Microsoft.Extensions.Logging;
using TCTOS.Abstractions;
using TCTOS.Abstractions.Data;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Common;
using TCTOS.Operations;

namespace TCTOS.Daemon.Handlers.Container;

public sealed class ListSnapshotsHandler(DiContainer container) : IMessageHandler
{
    public Task<Result<SocketResponse>> HandleMessage(SocketMessage message) => RunCatchingAsync(async () =>
    {
        var logger = container.Get<ILogger>();

        logger.LogInformation("Handling list snapshots message");

        var listMessage = (ListSnapshotsSocketMessage)message;
        logger.LogDebug("List snapshots message is {Message}", listMessage);

        var incusClient = container.Get<IIncusClient>();

        logger.LogDebug("Running list snapshots operation");
        var listResult = await SnapshotOperation.ListSnapshotsAsync(
            listMessage.ContainerName,
            logger, incusClient
        );

        if (listResult.HasFailed)
        {
            logger.LogError(listResult.Exception!, "Listing snapshots of container {ContainerName} failed", listMessage.ContainerName);
            return new SocketResponse(error: listResult.Exception!.Message);
        }

        var snapshots = listResult.GetOrThrow();
        logger.LogDebug("Snapshots are {Snapshots}", string.Join(", ", snapshots.Select(s => s.SnapshotName)));

        var response = new SocketResponse(data: snapshots);
        logger.LogDebug("Response is {Response}", response);

        return response;
    });
}
