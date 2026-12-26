
using Microsoft.Extensions.Logging;
using TCTOS.Abstractions;
using TCTOS.Common;

namespace TCTOS.Operations;

public static class ShellOperation
{
    public static Task<Result<int>> RunCommandAsync(
        string containerName, string command, uint uid, uint gid,
        ILogger logger, 
        ICommandRunner runner, 
        INonPersistentStorage nonPersistentStorage) => RunCatchingAsync(async () =>
    {
        logger.LogDebug("Opening shell in container {ContainerName} as {Uid}:{Gid} using {Shell}", containerName, uid, gid, command);

        var envKey = $"{containerName}-env";
        logger.LogDebug("Reading environment for container {ContainerName} from key {EnvKey}", containerName, envKey);
        if (!nonPersistentStorage.HasKey(envKey))
            logger.LogWarning("No environment is stored for container {ContainerName} under key {EnvKey}", containerName, envKey);

        var env = nonPersistentStorage.PeekValue<Dictionary<string, object>>(envKey);

        var shellResult = await runner.RunCommandInteractively("incus",
            [
                "exec",
                "--force-interactive",
                ..env.Select<KeyValuePair<string, object>, string[]>(static pair => ["--env", $"{pair.Key}={pair.Value}"]).SelectMany(s => s),
                containerName,
                "--", "/sbin/simlog",
                "--uid", uid.ToString(),
                "--gid", gid.ToString(),
                command
            ]
        );

        var exitCode = shellResult.GetOrThrow();

        logger.LogDebug("Shell in container {ContainerName} exited with code {ExitCode}", containerName, exitCode);

        return exitCode ?? 1;
    }); 
}
