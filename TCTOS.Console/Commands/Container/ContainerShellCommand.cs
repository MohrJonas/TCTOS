using Microsoft.Extensions.Logging;
using System.CommandLine;
using TCTOS.Abstractions;
using TCTOS.Common;
using TCTOS.Impls.Local;

namespace TCTOS.Console.Commands.Container;

public static class ContainerShellCommandOptions
{
    public static readonly Option<uint> UidOption = new("--uid")
    {
        Description = "Uid of the user to spawn the shell for",
        DefaultValueFactory = _ => (uint)CInterop.getuid()
    };

    public static readonly Option<uint> GidOption = new("--gid")
    {
        Description = "Gid of the user to spawn the shell for",
        DefaultValueFactory = _ => (uint)CInterop.getgid()
    };

    public static readonly Option<string?> ShellOption = new("--shell")
    {
        Description = "The shell to use",
        DefaultValueFactory = _ => null
    };
}

public sealed class ContainerShellCommand(DiContainer container) : CommandBase("shell", "Start an interactive terminal session", container,
        arguments: [SharedArguments.ContainerNameArgument],
        options:
            [
                ContainerShellCommandOptions.UidOption, ContainerShellCommandOptions.GidOption,
                ContainerShellCommandOptions.ShellOption
            ])
{
    protected override async Task RunAsync(ParseResult parseResult, CancellationToken token)
    {
        var containerName = parseResult.GetRequiredValue(SharedArguments.ContainerNameArgument);
        var shell = parseResult.GetValue(ContainerShellCommandOptions.ShellOption);
        var uid = parseResult.GetRequiredValue(ContainerShellCommandOptions.UidOption);
        var gid = parseResult.GetRequiredValue(ContainerShellCommandOptions.GidOption);

        logger.LogDebug("Opening shell in container {ContainerName} as {Uid}:{Gid} using {Shell}", containerName, uid, gid, shell);

        var runner = container.Get<ICommandRunner>();
        var nonPersistentStorage = container.Get<INonPersistentStorage>();

        var envKey = $"{containerName}-env";
        logger.LogDebug("Reading environment for container {ContainerName} from key {EnvKey}", containerName, envKey);
        if (!nonPersistentStorage.HasKey(envKey))
            logger.LogWarning("No environment is stored for container {ContainerName} under key {EnvKey}", containerName, envKey);

        var env = nonPersistentStorage.PeekValue<Dictionary<string, object>>(envKey);

        List<string> execArgs = [
            "exec",
            "--force-interactive",
            ..env.Select<KeyValuePair<string, object>, string[]>(static pair => ["--env", $"{pair.Key}={pair.Value}"]).SelectMany(s => s),
            containerName,
            "--", "/sbin/simlog",
            "--uid", uid.ToString(),
            "--gid", gid.ToString()
        ];

        if (shell != null)
            execArgs.Add(shell);

        var shellResult = await runner.RunCommandInteractively("incus", [.. execArgs]);

        var exitCode = shellResult.GetOrThrow();

        logger.LogDebug("Shell in container {ContainerName} exited with code {ExitCode}", containerName, exitCode);

        if (exitCode != 0)
            Environment.Exit(exitCode ?? 1);
    }
}
