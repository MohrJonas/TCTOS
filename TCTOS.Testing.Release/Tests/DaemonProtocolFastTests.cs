using System.Text.Json;
using TCTOS.Abstractions.Data;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Features.Abstractions;
using TCTOS.Testing.Release.Infrastructure;

namespace TCTOS.Testing.Release.Tests;

[Collection("Release")]
[Trait("Category", "Fast")]
public sealed class DaemonProtocolFastTests(ReleaseFixture fixture)
{
    [Fact]
    public async Task ListContainers_ReturnsAnArray()
    {
        var reply = await fixture.Daemon.SendAsync(new ListContainersSocketMessage(), Timeouts.Probe);
        Check.NoError(reply, "listContainers");
        Assert.Equal(JsonValueKind.Array, reply.Response?.Data?.ValueKind);
    }

    [Fact]
    public async Task ListFeatures_ReturnsTheExpectedNames()
    {
        // Adding a feature breaks this on purpose: update the expected list together with the feature.
        var features = await ListFeaturesAsync();
        var names = features.Select(f => f.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        Assert.Equal(new[] { "gpu", "kvm", "pipewire", "pulse", "wayland", "x11", "x11-unsafe", "yubikey" }, names);
    }

    [Fact]
    public async Task ListFeatures_EveryFeatureHasADescription()
    {
        var features = await ListFeaturesAsync();
        foreach (var feature in features)
            Assert.False(string.IsNullOrWhiteSpace(feature.Description), $"feature '{feature.Name}' has no description");
    }

    [Fact]
    public async Task ListFeatures_X11UnsafeConflictsWithX11()
    {
        var features = await ListFeaturesAsync();
        var unsafeX11 = features.Single(f => f.Name == "x11-unsafe");
        Assert.Contains("x11", unsafeX11.ConflictsWith);
    }

    [Fact]
    public async Task MalformedJson_IsRejectedWithInvalidMessage()
    {
        var reply = await fixture.Daemon.SendRawAsync("{not json", Timeouts.Probe);
        Check.ErrorExpected(reply, "malformed json");
        Assert.Equal("Invalid message", reply.Response?.Error);
    }

    [Fact]
    public async Task UnknownDiscriminator_IsRejected_AndDaemonStillAnswers()
    {
        var reply = await fixture.Daemon.SendRawAsync("""{"$type":"noSuchMessage","type":"noSuchMessage"}""", Timeouts.Probe);
        Check.ErrorExpected(reply, "unknown discriminator");

        var after = await fixture.Daemon.SendAsync(new ListAllFeaturesSocketMessage(), Timeouts.Probe);
        Check.NoError(after, "listFeatures after a bad message");
    }

    [Fact]
    public async Task CreateWithInvalidName_IsRejected_AndChangesNothing()
    {
        var before = await HostSnapshot.TakeAsync(fixture.Config);
        var message = fixture.CreateMessage(fixture.NewName("Bad Name"), "debian/bookworm", []);
        var reply = await fixture.Daemon.SendAsync(message, Timeouts.Normal);
        Check.ErrorExpected(reply, "create with invalid name");

        var after = await HostSnapshot.TakeAsync(fixture.Config);
        HostSnapshot.AssertUnchanged(before, after, "create with invalid name");
    }

    [Fact]
    public async Task CreateWithUnknownFeature_IsRejected_AndChangesNothing()
    {
        var before = await HostSnapshot.TakeAsync(fixture.Config);
        var message = fixture.CreateMessage(fixture.NewName("badfeat"), "debian/bookworm", ["no-such-feature"]);
        var reply = await fixture.Daemon.SendAsync(message, Timeouts.Normal);
        Check.ErrorExpected(reply, "create with unknown feature");

        var after = await HostSnapshot.TakeAsync(fixture.Config);
        HostSnapshot.AssertUnchanged(before, after, "create with unknown feature");
    }

    [Theory]
    [InlineData("start")]
    [InlineData("stop")]
    [InlineData("delete")]
    [InlineData("getProvision")]
    public async Task MissingContainer_IsRejected_AndNothingIsCreated(string op)
    {
        var name = fixture.NewName("missing-" + op);
        SocketMessage message = op switch
        {
            "start" => new StartContainerSocketMessage
            {
                ContainerName = name,
                StartupReason = StartupReason.ManualStart,
                Uid = fixture.Host.Uid,
                Gid = fixture.Host.Gid,
                Environment = new Dictionary<string, string>(),
            },
            "stop" => new StopContainerSocketMessage 
            { 
                ContainerName = name,
                ShutdownReason = ShutdownReason.ManualShutdown
            },
            "delete" => new DeleteContainerSocketMessage(name),
            "getProvision" => new GetProvisionContentSocketMessage { ContainerName = name },
            _ => throw new ArgumentOutOfRangeException(nameof(op), op, "unknown operation"),
        };

        var reply = await fixture.Daemon.SendAsync(message, Timeouts.Normal);
        Check.ErrorExpected(reply, $"{op} on a missing container");
        await fixture.AssertAbsentAsync(name, $"{op} on a missing container left nothing behind");
    }

    private async Task<List<FeatureDescriptor>> ListFeaturesAsync()
    {
        var reply = await fixture.Daemon.SendAsync(new ListAllFeaturesSocketMessage(), Timeouts.Probe);
        Check.NoError(reply, "listFeatures");
        return reply.DataAs<List<FeatureDescriptor>>() ?? throw new InvalidOperationException("listFeatures returned no feature list");
    }
}
