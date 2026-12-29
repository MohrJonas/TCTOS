using TCTOS.Abstractions.Data.Messages;
using TCTOS.Testing.Release.Infrastructure;
using Xunit.Abstractions;

namespace TCTOS.Testing.Release.Tests;

[Collection("Release")]
[Trait("Category", "Container")]
public sealed class ContainerRuntimeTests(ReleaseFixture fixture, ITestOutputHelper output)
{
    [Fact]
    public async Task Start_TwiceViaCli_SecondReportsAlreadyRunning()
    {
        var shared = fixture.SharedContainer;
        await fixture.EnsureStoppedAsync(shared);

        var first = await fixture.Cli.RunAsync(["ct", "start", shared], Timeouts.StopStart);
        Check.Succeeded(first, "ct start");
        await fixture.AssertStateAsync(shared, "RUNNING", "after ct start");

        var second = await fixture.Cli.RunAsync(["ct", "start", shared], Timeouts.Normal);
        Check.Succeeded(second, "ct start on a running container");
        Assert.Contains("already running", second.Combined, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Stop_ViaCli_ReachesStoppedState()
    {
        var shared = fixture.SharedContainer;
        await fixture.EnsureRunningSharedAsync(output);

        var result = await fixture.Cli.RunAsync(["ct", "stop", shared], Timeouts.StopStart);
        Check.Succeeded(result, "ct stop");
        await fixture.AssertStateAsync(shared, "STOPPED", "after ct stop");
    }

    [Theory]
    [InlineData("htop")]
    [InlineData("thunar")]
    [InlineData("mousepad")]
    [InlineData("xfce4-taskmanager")]
    [InlineData("ristretto")]
    [InlineData("parole")]
    [InlineData("dbus-daemon")]
    [InlineData("python3")]
    public async Task ProvisionedTool_IsOnThePath(string tool)
    {
        await SharedProvisioning.EnsureProvisionedAsync(fixture, output);
        var result = await fixture.ExecAsUserAsync(fixture.SharedContainer, "sh", "-c", $"command -v {tool}");
        Check.Succeeded(result, $"command -v {tool}");
    }

    [Fact]
    public async Task Simlog_IsInstalledAsExecutable()
    {
        await SharedProvisioning.EnsureProvisionedAsync(fixture, output);
        var result = await Incus.ExecRootAsync(fixture.SharedContainer, "test", "-x", "/sbin/simlog");
        Check.Succeeded(result, "test -x /sbin/simlog");
    }

    [Fact]
    public async Task ProvisionedUser_HasPasswordlessSudo()
    {
        await SharedProvisioning.EnsureProvisionedAsync(fixture, output);
        var result = await fixture.ExecAsUserAsync(fixture.SharedContainer, "sudo", "-n", "true");
        Check.Succeeded(result, "sudo -n true");
    }

    [Fact]
    public async Task ProvisionedUser_MatchesTheHostUid()
    {
        await SharedProvisioning.EnsureProvisionedAsync(fixture, output);
        var result = await fixture.ExecAsUserAsync(fixture.SharedContainer, "getent", "passwd", fixture.Host.Uid.ToString());
        Check.Succeeded(result, "getent passwd <uid>");
        Assert.Contains($":{fixture.Host.Uid}:", result.StdOut);
    }

    [Fact]
    public async Task Launch_Socket_ReportsSuccess()
    {
        await fixture.EnsureRunningSharedAsync(output);
        Check.LaunchSucceeded(await LaunchAsync("/bin/true", null), "launch /bin/true");
    }

    [Fact]
    public async Task Launch_Socket_ReportsFailureExitCode()
    {
        await fixture.EnsureRunningSharedAsync(output);
        Check.LaunchExit(await LaunchAsync("/bin/false", null), 1, "launch /bin/false");
    }

    [Fact]
    public async Task Launch_Socket_PassesArgumentsAndExitCode()
    {
        await fixture.EnsureRunningSharedAsync(output);
        Check.LaunchExit(await LaunchAsync("/bin/sh", ["-c", "exit 7"]), 7, "launch /bin/sh -c 'exit 7'");
    }

    [Fact]
    public async Task Launch_Cli_PropagatesExitCode()
    {
        var shared = fixture.SharedContainer;
        await fixture.EnsureRunningSharedAsync(output);
        var result = await fixture.Cli.RunAsync(["launch", shared, "/bin/sh", "-c", "exit 7"], Timeouts.Normal);
        Check.ExitCodeIs(result, 7, "launch /bin/sh -c 'exit 7'");
    }

    [Fact]
    public async Task Launch_Cli_PassesDashTokensThrough()
    {
        var shared = fixture.SharedContainer;
        await fixture.EnsureRunningSharedAsync(output);
        var result = await fixture.Cli.RunAsync(["launch", shared, "/bin/sh", "--", "-c", "exit 7"], Timeouts.Normal);
        Check.ExitCodeIs(result, 7, "launch /bin/sh -- -c 'exit 7'");
    }

    private async Task<DaemonReply> LaunchAsync(string command, string[]? args)
    {
        var message = new LaunchSocketMessage
        {
            Uid = fixture.Host.Uid,
            Gid = fixture.Host.Gid,
            ContainerName = fixture.SharedContainer,
            Command = command,
            Args = args,
            Environment = new Dictionary<string, string>()
        };
        return await fixture.Daemon.SendAsync(message, Timeouts.Normal);
    }
}
