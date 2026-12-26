using TCTOS.Testing.Release.Infrastructure;
using Xunit.Abstractions;

namespace TCTOS.Testing.Release.Tests;

[Collection("Release")]
[Trait("Category", "Container")]
public sealed class ContainerProvisionTests(ReleaseFixture fixture, ITestOutputHelper output)
{
    private string Marker() => $"# tctos-rt-marker-{fixture.Config.RunId}";

    [Fact]
    public async Task ProvisionContent_SetThenGet_RoundTrips()
    {
        var shared = fixture.SharedContainer;
        var marker = Marker();
        var original = await fixture.GetProvisionAsync(shared);
        try
        {
            Check.NoError(await fixture.SetProvisionAsync(shared, original + "\n" + marker + "\n"), "setProvision");
            var stored = await fixture.GetProvisionAsync(shared);
            Assert.Contains(marker, stored);
        }
        finally
        {
            await fixture.TryRestoreProvisionAsync(shared, original, output);
        }
    }

    [Fact]
    public async Task ProvisionShow_PrintsStoredContent()
    {
        var shared = fixture.SharedContainer;
        var marker = Marker();
        var original = await fixture.GetProvisionAsync(shared);
        try
        {
            Check.NoError(await fixture.SetProvisionAsync(shared, original + "\n" + marker + "\n"), "setProvision");
            var result = await fixture.Cli.RunAsync(["--plain", "ct", "provision", "show", shared], Timeouts.Normal);
            Check.Succeeded(result, "ct provision show");
            Assert.Contains(marker, result.StdOut);
        }
        finally
        {
            await fixture.TryRestoreProvisionAsync(shared, original, output);
        }
    }

    [Fact]
    public async Task ProvisionEdit_UsesTheEditorAndSavesChanges()
    {
        var shared = fixture.SharedContainer;
        var marker = Marker();
        var original = await fixture.GetProvisionAsync(shared);
        var script = fixture.Config.EditorScriptPath;
        try
        {
            // Appends the marker to the file the CLI hands the editor (its last argument).
            await File.WriteAllTextAsync(script, $"#!/bin/sh\nfor last; do :; done\necho \"{marker}\" >> \"$last\"\n");
            File.SetUnixFileMode(script, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

            var env = new Dictionary<string, string> { ["EDITOR"] = script, ["VISUAL"] = script };
            var result = await fixture.Cli.RunAsync(["ct", "provision", "edit", shared], Timeouts.Normal, env: env);
            Check.Succeeded(result, "ct provision edit");

            var stored = await fixture.GetProvisionAsync(shared);
            Assert.Contains(marker, stored);
        }
        finally
        {
            await fixture.TryRestoreProvisionAsync(shared, original, output);
        }
    }

    [Fact]
    public async Task ProvisionSocket_ConfiguresPasswordlessSudo()
    {
        var shared = fixture.SharedContainer;
        await fixture.EnsureRunningSharedAsync(output);

        var reply = await fixture.Daemon.SendAsync(fixture.ProvisionMessage(shared), Timeouts.Long);
        Check.NoError(reply, "provisionContainer");

        var sudo = await fixture.ExecAsUserAsync(shared, "sudo", "-n", "true");
        Check.Succeeded(sudo, "sudo -n true as the provisioned user");
    }

    [Fact]
    public async Task ProvisionRun_FromCli_Succeeds()
    {
        await fixture.EnsureRunningSharedAsync(output);
        var result = await fixture.Cli.RunAsync(["ct", "provision", "run", fixture.SharedContainer], Timeouts.Long);
        Check.Succeeded(result, "ct provision run");
    }
}
