using Microsoft.Extensions.Logging;
using System.CommandLine;
using System.Diagnostics;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Client.Common;
using TCTOS.Common;

namespace TCTOS.Console.Commands.Container.Provision;

public sealed class ShowContainerProvisionCommand(DiContainer container) : CommandBase("show", "Show the container's provision file", container,
        arguments: [SharedArguments.ContainerNameArgument])
{
    protected override async Task RunAsync(ParseResult parseResult, CancellationToken token)
    {
        var plain = parseResult.GetRequiredValue(SharedOptions.PlainOption);
        var containerName = parseResult.GetRequiredValue(SharedArguments.ContainerNameArgument);

        var socketPath = parseResult.GetRequiredValue(SharedOptions.SocketPathOption);

        logger.LogDebug("Showing provision file of container {ContainerName}", containerName);

        var writer = container.Get<Func<string, UnixSocketWriter>>()(socketPath);

        var response = await writer.WriteAsync<string>(new GetProvisionContentSocketMessage
        {
            ContainerName = containerName
        });

        if (response.Error is not null)
            logger.LogDebug("Reading provision file of container {ContainerName} was rejected: {Error}", containerName, response.Error);

        response.ExitOnError();

        if (plain)
        {
            System.Console.Write(response.Data!);
            return;
        }

        var tempFile = Path.GetTempFileName();
        await File.WriteAllTextAsync(tempFile, response.Data, token);

        var startInfo = new ProcessStartInfo
        {
            FileName = "bat",
            Arguments = string.Join(" ", ["-f", "-s", "--file-name", containerName, "-l", "yaml", tempFile])
        };

        try
        {
            var process = Process.Start(startInfo);
            await process?.WaitForExitAsync(token)!;
        }
        catch (Exception e)
        {
            logger.LogDebug(e, "Failed to show provision file of container {ContainerName}", containerName);
            e.Message.ExitWithError();
        }
        finally
        {
            File.Delete(tempFile);
        }
    }
}