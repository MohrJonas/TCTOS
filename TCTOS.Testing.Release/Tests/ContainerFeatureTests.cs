using TCTOS.Testing.Release.Infrastructure;
using Xunit.Abstractions;

namespace TCTOS.Testing.Release.Tests;

[Collection("Release")]
[Trait("Category", "Container")]
public sealed class ContainerFeatureTests(ReleaseFixture fixture, ITestOutputHelper output)
{
    // Features are applied when the container starts and unapplied when it stops.
    // "ct feature add/remove" only edits the configuration, so the device is checked after start and after stop.
    [Fact]
    public async Task Gpu_CliAddAndRemove_AppliesDeviceOnStartAndRemovesItOnStop()
    {
        var shared = fixture.SharedContainer;
        await fixture.PrepareStoppedSharedAsync(output);
        try
        {
            var add = await fixture.Cli.RunAsync(["ct", "feature", "add", shared, "gpu"], Timeouts.Normal);
            Check.Succeeded(add, "ct feature add gpu");
            Assert.Contains("gpu", fixture.RequireConfigFeatures(shared));
            Assert.DoesNotContain("gpu", await Incus.DeviceListAsync(shared));

            await fixture.EnsureRunningAsync(shared);
            Assert.Contains("gpu", await Incus.DeviceListAsync(shared));

            var remove = await fixture.Cli.RunAsync(["ct", "feature", "remove", shared, "gpu"], Timeouts.Normal);
            Check.Succeeded(remove, "ct feature remove gpu");
            Assert.DoesNotContain("gpu", fixture.RequireConfigFeatures(shared));

            await fixture.EnsureStoppedAsync(shared);
            Assert.DoesNotContain("gpu", await Incus.DeviceListAsync(shared));
        }
        finally
        {
            await fixture.TryStopAsync(shared);
            await fixture.TryResetFeaturesAsync(shared, output);
        }
    }

    [Theory]
    [InlineData("gpu")]
    [InlineData("pipewire")]
    [InlineData("pulse")]
    [InlineData("wayland")]
    [InlineData("x11")]
    [InlineData("x11-unsafe")]
    public async Task Feature_SocketAddAndRemove_UpdatesConfig(string feature)
    {
        var shared = fixture.SharedContainer;
        await fixture.PrepareStoppedSharedAsync(output);
        try
        {
            Check.NoError(await fixture.AddFeatureAsync(shared, feature), $"addFeature {feature}");
            Assert.Contains(feature, fixture.RequireConfigFeatures(shared));

            Check.NoError(await fixture.RemoveFeatureAsync(shared, feature), $"removeFeature {feature}");
            Assert.DoesNotContain(feature, fixture.RequireConfigFeatures(shared));
        }
        finally
        {
            await fixture.TryResetFeaturesAsync(shared, output);
        }
    }

    [Fact]
    public async Task Feature_UnknownName_IsRejected_AndConfigIsUnchanged()
    {
        var shared = fixture.SharedContainer;
        await fixture.PrepareStoppedSharedAsync(output);
        var before = fixture.RequireConfigFeatures(shared);

        var reply = await fixture.AddFeatureAsync(shared, "no-such-feature");
        Check.ErrorExpected(reply, "addFeature unknown");
        Assert.Equal(before, fixture.RequireConfigFeatures(shared));
    }
}
