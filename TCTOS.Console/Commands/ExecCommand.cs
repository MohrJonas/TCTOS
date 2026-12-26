using Microsoft.Extensions.Logging;
using System.CommandLine;
using TCTOS.Abstractions;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Client.Common;
using TCTOS.Common;
using TCTOS.Features.Abstractions;

namespace TCTOS.Console.Commands;

public static class ExecCommandArguments
{
    public static readonly Argument<string> ExecutableNameArgument = new("executable")
    {
        Description = "The executable to run"
    };
}

public sealed class ExecCommand : CommandBase
{
    public ExecCommand(DiContainer container)
        : base("exec", "Run the executable in the specified container, waiting for exit and connection stdin, stdout, stderr", container,
            arguments: [SharedArguments.ContainerNameArgument, ExecCommandArguments.ExecutableNameArgument])
    {
        TreatUnmatchedTokensAsErrors = false;
    }

    protected override async Task RunAsync(ParseResult parseResult, CancellationToken token)
    {
        var containerName = parseResult.GetRequiredValue(SharedArguments.ContainerNameArgument);
        var executable = parseResult.GetRequiredValue(ExecCommandArguments.ExecutableNameArgument);
        var executableArguments = parseResult.UnmatchedTokens;
        var socketPath = parseResult.GetRequiredValue(SharedOptions.SocketPathOption);

        logger.LogDebug("Launching {Binary} in container {ContainerName} with {ArgumentCount} arguments", executable, containerName, executableArguments.Count);

        var runner = container.Get<ICommandRunner>();
        var nonPersistentStorage = container.Get<INonPersistentStorage>();
        var userInformationCollector = container.Get<IUserInformationCollector>();
        var writer = container.Get<Func<string, UnixSocketWriter>>()(socketPath);

        var response = await writer.WriteAsync(new StartContainerSocketMessage
        {
            ContainerName = containerName,
            Gid = userInformationCollector.GetGid(),
            Uid = userInformationCollector.GetUid(),
            StartupReason = StartupReason.ManualStart,
            Environment = GetAllEnvironmentVariables()
        });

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
                "--uid", userInformationCollector.GetUid().ToString(),
                "--gid", userInformationCollector.GetGid().ToString(),
                "--output", "journal",
                executable,
                ..executableArguments
            ]
        );

        var exitCode = shellResult.GetOrThrow();

        logger.LogDebug("Shell in container {ContainerName} exited with code {ExitCode}", containerName, exitCode);

        if (exitCode != 0)
            Environment.Exit(exitCode ?? 1);
    }

    private static Dictionary<string, string> GetAllEnvironmentVariables()
    {
        Dictionary<string, string> vars = [];
        var rawVars = Environment.GetEnvironmentVariables();
        foreach (string key in rawVars.Keys)
            vars[key] = (string)rawVars[key]!;
        return vars;
    }
}
