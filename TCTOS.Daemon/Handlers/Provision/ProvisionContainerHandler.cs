using Microsoft.Extensions.Logging;
using TCTOS.Abstractions;
using TCTOS.Abstractions.Data;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Common;
using TCTOS.Operations;

namespace TCTOS.Daemon.Handlers.Provision;

public sealed class ProvisionContainerHandler(DiContainer container) : IMessageHandler
{
    public Task<Result<SocketResponse>> HandleMessage(SocketMessage message) => RunCatchingAsync(async () =>
    {
        var logger = container.Get<ILogger>();

        logger.LogInformation("Handling provision message");

        var provisionMessage = (ProvisionSocketMessage)message;
        logger.LogDebug("Provision message is {Message}", provisionMessage);

        var provisioner = container.Get<IContainerProvisioner>();
        var fileSystem = container.Get<IFileSystem>();

        logger.LogDebug("Getting provision file content");
        var provisionFileContentResult =
            await fileSystem.GetProvisioningFileContentAsync(provisionMessage.ContainerName);
        if (provisionFileContentResult.HasFailed)
        {
            logger.LogError(provisionFileContentResult.Exception!, "Getting provision file content has failed");
            return new SocketResponse(error: provisionFileContentResult.Exception!.Message);
        }

        var provisionFileContent = provisionFileContentResult.GetOrThrow();
        if (provisionFileContent == null)
        {
            logger.LogError("Provision file content is null");
            return new SocketResponse(error: "Provision file content is null");
        }

        var provisionResult = await ProvisionContainerOperation.ProvisionContainerAsync(
            provisionMessage.ContainerName,
            provisionMessage.Uid,
            provisionMessage.Gid,
            provisionFileContent,
            logger,
            provisioner
        );

        logger.LogDebug("Result is {Result}", provisionResult);
        return provisionResult.HasFailed
            ? new SocketResponse(error: provisionResult.Exception!.Message)
            : new SocketResponse();
    });
}
