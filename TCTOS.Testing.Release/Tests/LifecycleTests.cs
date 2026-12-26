using System.Diagnostics;
using TCTOS.Testing.Release.Infrastructure;
using Xunit.Abstractions;

namespace TCTOS.Testing.Release.Tests;

[Collection("Release")]
[Trait("Category", "Container")]
public sealed class LifecycleTests(ReleaseFixture fixture, ITestOutputHelper output)
{
    [Fact]
    public async Task CreateStartStopDelete_RoundTrip()
    {
        var name = fixture.NewName("life");
        try
        {
            await fixture.AssertAbsentAsync(name, "container must not exist before the test", Check.PreconditionPrefix);

            var sw = Stopwatch.StartNew();
            var create = await fixture.Cli.RunAsync(["ct", "create", "debian/bookworm", name, "-f", "gpu"], Timeouts.Long);
            Check.Succeeded(create, "ct create");
            output.WriteLine($"create took {sw.Elapsed}");
            await fixture.AssertStateAsync(name, "STOPPED", "after ct create");
            Assert.Contains("gpu", fixture.RequireConfigFeatures(name));
            Assert.Equal("true", await Incus.ConfigGetAsync(name, "security.protection.delete"));

            sw.Restart();
            var start = await fixture.Cli.RunAsync(["ct", "start", name], Timeouts.StopStart);
            Check.Succeeded(start, "ct start");
            output.WriteLine($"start took {sw.Elapsed}");
            await fixture.AssertStateAsync(name, "RUNNING", "after ct start");

            sw.Restart();
            var stop = await fixture.Cli.RunAsync(["ct", "stop", name], Timeouts.StopStart);
            Check.Succeeded(stop, "ct stop");
            output.WriteLine($"stop took {sw.Elapsed}");
            await fixture.AssertStateAsync(name, "STOPPED", "after ct stop");

            sw.Restart();
            var delete = await fixture.Cli.RunAsync(["--plain", "ct", "delete", name], Timeouts.Normal);
            Check.Succeeded(delete, "ct delete --plain");
            output.WriteLine($"delete took {sw.Elapsed}");
            await fixture.AssertAbsentAsync(name, "after ct delete (files must be removed)");
        }
        finally
        {
            await CleanupAsync(name);
        }
    }

    [Fact]
    public async Task Delete_WithoutPlain_KeepsContainerWhenNotConfirmed()
    {
        var name = fixture.NewName("life-confirm");
        try
        {
            await fixture.AssertAbsentAsync(name, "container must not exist before the test", Check.PreconditionPrefix);

            var create = await fixture.Daemon.SendAsync(fixture.CreateMessage(name, "debian/bookworm", []), Timeouts.Long);
            Check.NoError(create, "create container", Check.PreconditionPrefix);
            await fixture.AssertStateAsync(name, "STOPPED", "after create", Check.PreconditionPrefix);

            // Stdin is closed by the runner, so the confirmation prompt gets no answer.
            // The exit code is not asserted; only that the container survives.
            _ = await fixture.Cli.RunAsync(["ct", "delete", name], Timeouts.Normal);

            await fixture.AssertStateAsync(name, "STOPPED", "after an unconfirmed ct delete");
        }
        finally
        {
            await CleanupAsync(name);
        }
    }

    /// <summary>
    /// Stops the container if needed and deletes it through the daemon, which clears
    /// security.protection.delete first. incus delete -f is blocked by that flag.
    /// Never throws; DisposeAsync sweeps anything left behind.
    /// </summary>
    private async Task CleanupAsync(string name)
    {
        await fixture.TryStopAsync(name);

        try
        {
            var reply = await fixture.Daemon.SendAsync(fixture.DeleteMessage(name), Timeouts.StopStart);
            if (reply.TimedOut || !string.IsNullOrEmpty(reply.Response?.Error))
            {
                ReleaseLog.Note($"Cleanup: daemon delete of {name} reported: {Check.Trimmed(reply.Raw)}");
            }
        }
        catch (Exception ex)
        {
            ReleaseLog.Note($"Cleanup: daemon delete of {name} threw: {ex.Message}");
        }
    }
}
