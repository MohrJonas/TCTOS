using Microsoft.Extensions.Logging;
using System.CommandLine;
using TCTOS.Abstractions;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Client.Common;
using TCTOS.Common;
using TCTOS.Operations;

namespace TCTOS.Console.Commands;

public static class LaunchCommandArguments
{
    public static readonly Argument<string> ExecutableNameArgument = new("executable")
    {
        Description = "The executable to run"
    };
}

public static class LaunchCommandOptions
{
    public static readonly Option<bool> WaitOption = new("--wait")
    {
        Description = "Wait for the executable to exit and report its exit code. Without this, it returns as soon as the executable has started",
        DefaultValueFactory = _ => false
    };
}

public sealed class LaunchCommand : CommandBase
{
    public LaunchCommand(DiContainer container)
        : base("launch", "Launch the executable in the specified container", container,
            options: [LaunchCommandOptions.WaitOption],
            arguments: [SharedArguments.ContainerNameArgument, LaunchCommandArguments.ExecutableNameArgument])
    {
        TreatUnmatchedTokensAsErrors = false;
    }

    protected override async Task RunAsync(ParseResult parseResult, CancellationToken token)
    {
        var containerName = parseResult.GetRequiredValue(SharedArguments.ContainerNameArgument);
        var executable = parseResult.GetRequiredValue(LaunchCommandArguments.ExecutableNameArgument);
        var executableArguments = parseResult.UnmatchedTokens;
        var waitForExit = parseResult.GetRequiredValue(LaunchCommandOptions.WaitOption);

        var socketPath = parseResult.GetRequiredValue(SharedOptions.SocketPathOption);

        logger.LogDebug("Launching {Executable} in container {ContainerName} with {ArgumentCount} arguments, waiting for exit: {WaitForExit}", executable, containerName, executableArguments.Count, waitForExit);

        var writer = container.Get<Func<string, UnixSocketWriter>>()(socketPath);

        var userInformationCollector = container.Get<IUserInformationCollector>();

        var response = await writer.WriteAsync(new LaunchSocketMessage
        {
            ContainerName = containerName,
            Command = executable,
            Args = executableArguments.ToArray(),
            Gid = userInformationCollector.GetGid(),
            Uid = userInformationCollector.GetUid(),
            WaitForExit = waitForExit,
            Environment = ProcessEnvironment.GetCurrentEnvironment()
        });

        if (response.Error is not null)
            logger.LogDebug("Launching {Executable} in container {ContainerName} was rejected: {Error}", executable, containerName, response.Error);

        response.ExitOnError();

        logger.LogInformation("Launched {Executable} in container {ContainerName}", executable, containerName);
    }
}
