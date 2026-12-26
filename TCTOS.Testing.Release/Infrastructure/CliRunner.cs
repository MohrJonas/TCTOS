namespace TCTOS.Testing.Release.Infrastructure;

public sealed class CliRunner(TestConfig config)
{
    public Task<ProcessResult> RunAsync(
        string[] args,
        TimeSpan? timeout = null,
        string? socket = null,
        IReadOnlyDictionary<string, string>? env = null)
    {
        var fullArgs = new List<string> { config.CliPath, "--socket", socket ?? config.SocketPath };
        fullArgs.AddRange(args);
        return ProcessRunner.RunAsync("dotnet", fullArgs, timeout ?? Timeouts.Normal, env);
    }
}
