using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Client.Common;
using TCTOS.Testing.Release.Infrastructure;
using Xunit.Abstractions;

namespace TCTOS.Testing.Release.Tests;

/// Known shipped bugs. These tests are expected to FAIL until the bug is fixed. They are never skipped.
[Collection("Release")]
[Trait("Category", "KnownBug")]
public sealed class KnownBugTests(ReleaseFixture fixture, ITestOutputHelper output)
{
    // KB01: listContainers fails when orphan incus instances exist.
    [Fact]
    public async Task KB01_ListContainers_ToleratesOrphanInstances()
    {
        var reply = await fixture.Daemon.SendAsync(new ListContainersSocketMessage(), Timeouts.Normal);
        Check.NoError(reply, "listContainers with orphan incus instances");
    }

    // KB02: a provisioned shared container does not show up in listContainers.
    [Fact]
    public async Task KB02_ListContainers_ContainsTheSharedContainer()
    {
        await fixture.EnsureSharedAsync(output);
        var reply = await fixture.Daemon.SendAsync(new ListContainersSocketMessage(), Timeouts.Normal);
        Assert.Contains(fixture.SharedContainer, reply.Raw);
    }

    // KB03: UnixSocketWriter reads one 4096-byte chunk, so larger responses are truncated.
    [Fact]
    public async Task KB03_UnixSocketWriter_ReceivesResponsesLargerThan4096Bytes()
    {
        var path = Path.Combine(Path.GetTempPath(), fixture.NewName("trunc.sock"));
        if (File.Exists(path))
            File.Delete(path);

        using var listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        listener.Bind(new UnixDomainSocketEndPoint(path));
        listener.Listen(1);

        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { error = (string?)null, Data = new string('x', 10000) }));
        var server = Task.Run(async () =>
        {
            using var peer = await listener.AcceptAsync();
            var request = new byte[4096];
            await peer.ReceiveAsync(request, SocketFlags.None);
            await peer.SendAsync(body, SocketFlags.None);
            peer.Shutdown(SocketShutdown.Send);
        });

        try
        {
            var response = await new UnixSocketWriter(path).WriteAsync(new ListContainersSocketMessage()).WaitAsync(Timeouts.Probe);
            await server;
            Assert.Equal(10000, response.Data?.GetString()?.Length ?? -1);
        }
        finally
        {
            listener.Dispose();
            File.Delete(path);
        }
    }

    // KB04: ct ls fails when orphan incus instances exist.
    [Fact]
    public async Task KB04_CliList_ToleratesOrphanInstances()
    {
        var result = await fixture.Cli.RunAsync(["ct", "ls"], Timeouts.Normal);
        Check.Succeeded(result, "ct ls with orphan incus instances");
    }

    // KB05: listContainerFeatures is routed as listContainers (wrong base class in ListContainerFeaturesSocketMessage).
    [Fact]
    public async Task KB05_ListContainerFeatures_ReturnsTheContainersFeatures()
    {
        var shared = fixture.SharedContainer;
        await fixture.PrepareStoppedSharedAsync(output);
        try
        {
            Check.NoError(await fixture.AddFeatureAsync(shared, "gpu"), "addFeature gpu");

            var reply = await fixture.Daemon.SendAsync(new ListContainerFeaturesSocketMessage { ContainerName = shared }, Timeouts.Normal);
            Check.NoError(reply, "listContainerFeatures");
            var features = reply.DataAs<List<string>>();
            Assert.NotNull(features);
            Assert.Contains("gpu", features);
        }
        finally
        {
            await fixture.TryResetFeaturesAsync(shared, output);
        }
    }

    // KB06: conflicting features are not rejected (x11 conflicts with x11-unsafe).
    [Fact]
    public async Task KB06_ConflictingFeatures_AreRejected()
    {
        var shared = fixture.SharedContainer;
        await fixture.PrepareStoppedSharedAsync(output);
        try
        {
            Check.NoError(await fixture.AddFeatureAsync(shared, "x11"), "addFeature x11");
            Check.ErrorExpected(await fixture.AddFeatureAsync(shared, "x11-unsafe"), "addFeature x11-unsafe while x11 is set");
        }
        finally
        {
            await fixture.TryResetFeaturesAsync(shared, output);
        }
    }

    // KB07: duplicate features are not rejected. Passes if the second add errors, or if gpu is stored once.
    [Fact]
    public async Task KB07_DuplicateFeature_IsRejectedOrStoredOnce()
    {
        var shared = fixture.SharedContainer;
        await fixture.PrepareStoppedSharedAsync(output);
        try
        {
            Check.NoError(await fixture.AddFeatureAsync(shared, "gpu"), "first addFeature gpu");

            var second = await fixture.AddFeatureAsync(shared, "gpu");
            var rejected = second.HasReply && second.Response?.Error is not null;
            var stored = fixture.RequireConfigFeatures(shared).Count(f => f == "gpu");
            Assert.True(rejected || stored == 1, $"duplicate gpu accepted and stored {stored} times");
        }
        finally
        {
            await fixture.TryResetFeaturesAsync(shared, output);
        }
    }

    // KB08: ct start on a missing container writes its error to stdout, not stderr.
    [Fact]
    public async Task KB08_CliStart_MissingContainer_WritesErrorToStderr()
    {
        var result = await fixture.Cli.RunAsync(["ct", "start", fixture.NewName("missing-kb08")], Timeouts.Normal);
        Check.Failed(result, "ct start on a missing container");
        Assert.False(string.IsNullOrWhiteSpace(result.StdErr), "the error was not written to stderr");
    }

    // KB09: exportable app listing returns an empty list instead of desktop file paths. The sshfs mount behind
    // DoesDirectoryExistAsync never becomes usable by the daemon, so the search path is skipped silently.
    [Fact]
    public async Task KB09_ListExportable_ReturnsDesktopFilePaths()
    {
        var shared = fixture.SharedContainer;
        await fixture.PrepareRunningSharedAsync(output);
        try
        {
            Check.Succeeded(await DesktopProbe.CreateAsync(shared), "create probe desktop file");

            var reply = await fixture.Daemon.SendAsync(fixture.ListExportableMessage(shared), Timeouts.Normal);
            Check.NoError(reply, "listExportableApps");
            var paths = reply.DataAs<List<string>>();
            Assert.NotNull(paths);
            Assert.Contains(paths, p => p.EndsWith(DesktopProbe.FileName, StringComparison.Ordinal));
        }
        finally
        {
            await DesktopProbe.RemoveAsync(shared);
        }
    }
}
