using Microsoft.Extensions.Logging;
using TCTOS.Abstractions;

namespace TCTOS.Daemon;

public static class IncusHelpers
{
    private static readonly string[] _shellsToCheck = ["zsh", "bash", "ash", "sh"];
    
    public static async Task<string?> GetContainerVariableAsync(string containerName, string shellPath, string variableName, ILogger logger, IIncusClient incusClient)
    {
        logger.LogTrace("Checking value of variable {VariableName} in container {ContainerName}", variableName, containerName);
        var shellResult = await incusClient.RunCommand(containerName, shellPath, 0, 0, ["-c", $"source /etc/profile; echo ${variableName}"], recordOutput: true);

        if(shellResult.IsError())
        {
            logger.LogError("Error spawning shell: {Error}", shellResult.ErrorMessage);
            return null;
        }

        var waitResponse = await incusClient.WaitForOperationAsync(shellResult.Operation!);
        var exitCode = waitResponse.Metadata.ExitCode;
        logger.LogTrace("Exit code is {ExitCode}", exitCode);

        if(exitCode != 0)
        {
            logger.LogError("Error getting variable: {Error}", waitResponse.ErrorMessage);
            return null;
        }

        var stdoutPath = waitResponse.Metadata.StdoutPath;

        if(stdoutPath == null)
        {
            logger.LogError("Stdout path for operation is null");
            return null;
        }

        var variableValue = (await incusClient.GetRawTextAsync(stdoutPath)).Trim();
        logger.LogDebug("Variable value is {Value}", variableValue);

        return variableValue;
    }

    public static async Task<string?> GetShellAsync(string containerName, ILogger logger, IIncusClient incusClient)
    {
        foreach(var shell in _shellsToCheck)
        {
            logger.LogTrace("Checking shell {Shell}", shell);
            var shellCheckResult = await incusClient.RunCommand(containerName, "which", 0, 0, [shell], recordOutput: true);
            if(shellCheckResult.IsError())
            {
                logger.LogTrace("Checking shell failed, skipping: {ErrorMessage}", shellCheckResult.ErrorMessage);
                continue;
            }

            var waitResponse = await incusClient.WaitForOperationAsync(shellCheckResult.Operation!);
            var exitCode = waitResponse.Metadata.ExitCode;
            logger.LogTrace("Exit code is {ExitCode}", exitCode);

            if(exitCode != 0)
            {
                logger.LogTrace("Shell not found, skipping");
                continue;
            }

            var stdoutPath = waitResponse.Metadata.StdoutPath;

            if(stdoutPath == null)
            {
                logger.LogError("Stdout path for operation is null, skipping");
                continue;
            }

            var shellPath = (await incusClient.GetRawTextAsync(stdoutPath)).Trim();
            logger.LogDebug("Found shell {ShellPath}", shellPath);

            return shellPath;
        }

        return null;
    }
}