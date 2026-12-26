using Microsoft.Extensions.Logging;
using System.CommandLine;
using System.Diagnostics;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Client.Common;
using TCTOS.Common;

namespace TCTOS.Console.Commands.Container.Provision;

public sealed class EditContainerProvisionCommand(DiContainer container) : CommandBase("edit", "Edit the container's provision file", container,
        arguments: [SharedArguments.ContainerNameArgument])
{
    protected override async Task RunAsync(ParseResult parseResult, CancellationToken token)
    {
        var containerName = parseResult.GetRequiredValue(SharedArguments.ContainerNameArgument);

        var socketPath = parseResult.GetRequiredValue(SharedOptions.SocketPathOption);

        logger.LogDebug("Editing provision file of container {ContainerName}", containerName);

        var writer = container.Get<Func<string, UnixSocketWriter>>()(socketPath);

        var fileContentsResponse = await writer.WriteAsync<string>(new GetProvisionContentSocketMessage
        {
            ContainerName = containerName
        });

        if (fileContentsResponse.Error is not null)
            logger.LogDebug("Reading provision file of container {ContainerName} for editing was rejected: {Error}", containerName, fileContentsResponse.Error);

        fileContentsResponse.ExitOnError();

        var tempFile = Path.GetTempFileName();

        await File.WriteAllTextAsync(tempFile, fileContentsResponse.Data, token);

        // Let's use vi as a relatively safe fallback
        var editorCommand = Environment.GetEnvironmentVariable("EDITOR") ?? "vi";

        string[]? editorArgs = null;

        // If the defined editor command contains arguments, we have to split them off and pass them into args
        // e.g. --wait when using VSCode
        if (editorCommand.Contains(' '))
        {
            var commandParts = editorCommand.Split(' ', StringSplitOptions.TrimEntries);
            editorCommand = commandParts[0];
            editorArgs = commandParts[1..];
        }

        logger.LogTrace("Opening provision file of container {ContainerName} with editor {EditorCommand}", containerName, editorCommand);

        var startInfo = new ProcessStartInfo
        {
            FileName = editorCommand,
            Arguments = string.Join(" ", [.. editorArgs ?? [], tempFile])
        };

        try
        {
            var process = Process.Start(startInfo);
            await process?.WaitForExitAsync(token)!;

            var writeResponse = await writer.WriteAsync(new SetProvisionContentSocketMessage
            {
                ContainerName = containerName,
                Content = await File.ReadAllTextAsync(tempFile, token)
            });

            if (writeResponse.Error is not null)
                logger.LogDebug("Saving provision file of container {ContainerName} was rejected: {Error}", containerName, writeResponse.Error);

            writeResponse.ExitOnError();

            logger.LogInformation("Saved provision file of container {ContainerName}", containerName);
        }
        catch (Exception e)
        {
            logger.LogDebug(e, "Failed to edit provision file of container {ContainerName}", containerName);
            e.Message.ExitWithError();
        }
        finally
        {
            File.Delete(tempFile);
        }
    }
}