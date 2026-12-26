using System.Text;
using Microsoft.Extensions.Logging;
using TCTOS.Abstractions;
using TCTOS.Abstractions.Data;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Common;

namespace TCTOS.Daemon.Handlers.Binaries;

public sealed class ExportBinaryHandler(DiContainer container) : IMessageHandler
{
    public Task<Result<SocketResponse>> HandleMessage(SocketMessage message) => RunCatchingAsync(async () =>
    {
        var logger = container.Get<ILogger>();

        logger.LogInformation("Handling export application message");

        var exportAppMessage = (ExportBinarySocketMessage)message;

        var computer = container.Get<IComputer>();
        var incusFileSystem = container.Get<IIncusFileSystem>();
        var fileSystem = container.Get<IFileSystem>();

        var containerName = exportAppMessage.ContainerName;
        var binaryPath = exportAppMessage.BinaryPath;

        var doesBinaryExistResult = await incusFileSystem.DoesFileExistAsync(containerName, binaryPath);

        if(doesBinaryExistResult.HasFailed)
        {
            logger.LogError(doesBinaryExistResult.Exception, "Unable to check if binary {BinaryPath} in container {ContainerName} exists", binaryPath, containerName);
            return new SocketResponse(error: doesBinaryExistResult.Exception!.Message);
        }

        var shimContent = CreateShimContent(containerName, binaryPath);
        logger.LogDebug("Shim content is {ShimContent}", shimContent);

        var shimName = $"{containerName}.{Path.GetFileName(binaryPath)}";
        logger.LogInformation("Shim name is {ShimName}", shimName);

        var binaryAddResult = await computer.AddBinaryAsync(shimName, Encoding.UTF8.GetBytes(shimContent));

        if(binaryAddResult.HasFailed)
        {
            logger.LogError(binaryAddResult.Exception, "Unable to write shim of container {ContainerName} with name {ShimName}", containerName, shimName);
            return new SocketResponse(error: binaryAddResult.Exception!.Message);
        }

        return new SocketResponse();
    });

    private static string CreateShimContent(string containerName, string binaryPath)
    {
        return $"""
        #!/usr/bin/env sh

        exec tccc exec {containerName} {binaryPath}
        """;
    }
}
