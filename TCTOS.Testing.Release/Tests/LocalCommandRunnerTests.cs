using TCTOS.Impls.Local;

namespace TCTOS.Testing.Release.Tests;

[Trait("Category", "Fast")]
public sealed class LocalCommandRunnerTests
{
    [Fact]
    public async Task RunCommand_LargeStdoutAndStderr_DoesNotDeadlock()
    {
        var runner = new LocalCommandRunnerImpl();
        var commandTask = runner.RunCommand("sh", ["-c", "head -c 200000 /dev/zero; echo err >&2"]);

        var winner = await Task.WhenAny(commandTask, Task.Delay(TimeSpan.FromSeconds(10)));
        Assert.Same(commandTask, winner);

        var result = (await commandTask).GetOrThrow();
        Assert.Equal(0, result.ExitCode);
        Assert.Equal(200000, result.Stdout!.Length);
        Assert.Contains("err", result.Stderr);
    }
}
