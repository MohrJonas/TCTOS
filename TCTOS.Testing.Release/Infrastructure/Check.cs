namespace TCTOS.Testing.Release.Infrastructure;

public static class Check
{
    public const string PreconditionPrefix = "PRECONDITION: ";

    /// <summary>
    /// Assertion messages carry the full text. The run log file receives the same output untruncated
    /// and the xunit console output is redirected to a file by the release run command.
    /// </summary>
    public static string Trimmed(string text) => text.Trim();

    public static void NoError(DaemonReply reply, string step, string prefix = "")
    {
        Assert.False(reply.TimedOut, $"{prefix}{step}: daemon timed out.");
        Assert.True(reply.HasReply, $"{prefix}{step}: daemon sent no reply.");
        Assert.True(reply.Response is not null, $"{prefix}{step}: reply is not a SocketResponse: {Trimmed(reply.Raw)}");
        Assert.True(string.IsNullOrEmpty(reply.Response!.Error), $"{prefix}{step}: daemon error: {reply.Response.Error}");
    }

    public static void ErrorExpected(DaemonReply reply, string step, string prefix = "")
    {
        Assert.False(reply.TimedOut, $"{prefix}{step}: daemon timed out.");
        Assert.True(reply.Response is not null, $"{prefix}{step}: reply is not a SocketResponse: {Trimmed(reply.Raw)}");
        Assert.False(
            string.IsNullOrEmpty(reply.Response!.Error),
            $"{prefix}{step}: expected an error but the daemon succeeded. Raw: {Trimmed(reply.Raw)}");
    }

    public static void Succeeded(ProcessResult result, string step, string prefix = "")
        => ExitCodeIs(result, 0, step, prefix);

    public static void ExitCodeIs(ProcessResult result, int expected, string step, string prefix = "")
    {
        Assert.False(result.TimedOut, $"{prefix}{step}: timed out. {result.Describe()}");
        Assert.True(result.ExitCode == expected, $"{prefix}{step}: expected exit code {expected}. {result.Describe()}");
    }

    public static void Failed(ProcessResult result, string step, string prefix = "")
    {
        Assert.False(result.TimedOut, $"{prefix}{step}: timed out. {result.Describe()}");
        Assert.True(result.ExitCode is int code && code != 0, $"{prefix}{step}: expected a non-zero exit code. {result.Describe()}");
    }

    public static void LaunchSucceeded(DaemonReply reply, string step)
    {
        Assert.False(reply.TimedOut, $"{step}: launch timed out.");
        Assert.True(reply.Response is not null, $"{step}: no parseable reply: {Trimmed(reply.Raw)}");
        Assert.True(string.IsNullOrEmpty(reply.Response!.Error), $"{step}: launch error: {reply.Response.Error}");
        Assert.True(
            reply.Response.ExitCode is null or 0,
            $"{step}: launch reported exit code {reply.Response.ExitCode}.");
    }

    public static void LaunchExit(DaemonReply reply, int expected, string step)
    {
        Assert.False(reply.TimedOut, $"{step}: launch timed out.");
        Assert.True(reply.Response is not null, $"{step}: no parseable reply: {Trimmed(reply.Raw)}");

        var actual = reply.Response!.ExitCode;
        Assert.True(
            actual == expected,
            $"{step}: expected launch exit code {expected}, got {(actual is null ? "none" : actual.ToString())}. Error: {reply.Response.Error ?? "none"}.");
    }
}
