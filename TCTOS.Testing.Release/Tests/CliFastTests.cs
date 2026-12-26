using TCTOS.Testing.Release.Infrastructure;

namespace TCTOS.Testing.Release.Tests;

[Collection("Release")]
[Trait("Category", "Fast")]
public sealed class CliFastTests(ReleaseFixture fixture)
{
    [Fact]
    public async Task Help_Succeeds()
    {
        var result = await fixture.Cli.RunAsync(["--help"], Timeouts.Normal);
        Check.Succeeded(result, "--help");
    }

    [Fact]
    public async Task Features_ListsKnownFeatures()
    {
        var result = await fixture.Cli.RunAsync(["features"], Timeouts.Normal);
        Check.Succeeded(result, "features");
        Assert.Contains("gpu", result.StdOut);
        Assert.Contains("x11-unsafe", result.StdOut);
    }

    [Fact]
    public async Task UnknownSubcommand_FailsWithAMessage()
    {
        var result = await fixture.Cli.RunAsync(["ct", "bogus"], Timeouts.Normal);
        Check.Failed(result, "ct bogus");
        Assert.False(string.IsNullOrWhiteSpace(result.StdOut + result.StdErr), "a failing command printed nothing");
    }

    [Fact]
    public async Task GroupWithoutSubcommand_ShowsHelp()
    {
        var result = await fixture.Cli.RunAsync(["acl"], Timeouts.Normal);
        Check.Succeeded(result, "acl");
        Assert.Contains("Usage", result.StdOut);
        Assert.DoesNotContain("Required command", result.StdOut + result.StdErr);
    }

    [Fact]
    public async Task List_WithMissingSocket_Fails()
    {
        var socket = Path.Combine(Path.GetTempPath(), fixture.NewName("nosock.sock"));
        var result = await fixture.Cli.RunAsync(["ct", "ls"], Timeouts.Normal, socket);
        Check.Failed(result, "ct ls with a missing socket");
    }

    [Fact]
    public async Task Start_MissingContainer_Fails()
    {
        var result = await fixture.Cli.RunAsync(["ct", "start", fixture.NewName("missing-cli")], Timeouts.Normal);
        Check.Failed(result, "ct start on a missing container");
    }
}
