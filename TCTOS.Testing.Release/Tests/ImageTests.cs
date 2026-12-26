using TCTOS.Testing.Release.Infrastructure;
using Xunit.Abstractions;

namespace TCTOS.Testing.Release.Tests;

[Collection("Release")]
[Trait("Category", "Image")]
public sealed class ImageTests(ReleaseFixture fixture, ITestOutputHelper output)
{
    [Theory]
    [InlineData("debian/bookworm")]
    [InlineData("ubuntu/noble")]
    [InlineData("fedora/43")]
    [InlineData("almalinux/9")]
    public async Task Image_CreateStartProvisionStopDelete(string image)
    {
        var name = fixture.NewName("img-" + image.Replace('/', '-').Replace('.', '-'));
        var imagesBefore = await Incus.ImageCountAsync();
        try
        {
            Check.NoError(await fixture.Daemon.SendAsync(fixture.CreateMessage(name, image, []), Timeouts.Long), $"create {image}");
            Check.NoError(await fixture.Daemon.SendAsync(fixture.StartMessage(name), Timeouts.StopStart), $"start {image}");
            await fixture.AssertStateAsync(name, "RUNNING", $"running {image}");

            Check.Succeeded(await Incus.ExecRootAsync(name, "systemctl", "--version"), $"systemctl on {image}");
            Check.Succeeded(await Incus.ExecRootAsync(name, "test", "-d", "/run/systemd/system"), $"systemd running as init on {image}");
            Check.Succeeded(await Incus.ExecRootAsync(name, "test", "-x", "/sbin/simlog"), $"simlog on {image}");
            Check.Succeeded(await fixture.ExecAsUserAsync(name, "sudo", "-n", "true"), $"passwordless sudo on {image}");

            Check.NoError(await fixture.Daemon.SendAsync(fixture.StopMessage(name), Timeouts.StopStart), $"stop {image}");
            Check.NoError(await fixture.Daemon.SendAsync(fixture.DeleteMessage(name), Timeouts.Normal), $"delete {image}");
            await fixture.AssertAbsentAsync(name, $"absent after delete on {image}");
        }
        finally
        {
            await Incus.DeleteAsync(name);
            output.WriteLine($"images: {imagesBefore} before, {await Incus.ImageCountAsync()} after");
        }
    }

    [Fact]
    public async Task Image_Nixos_ProvisionsWithNixosConfiguration()
    {
        const string image = "nixos/26.11";
        var name = fixture.NewName("img-nixos-26-11");
        var imagesBefore = await Incus.ImageCountAsync();
        try
        {
            Check.NoError(await fixture.Daemon.SendAsync(fixture.CreateMessage(name, image, []), Timeouts.Long), $"create {image}");
            Check.NoError(await fixture.Daemon.SendAsync(fixture.StartMessage(name), Timeouts.StopStart), $"start {image}");
            await fixture.AssertStateAsync(name, "RUNNING", $"running {image}");

            Check.Succeeded(await Incus.ExecRootAsync(name, "test", "-f", "/etc/nixos/flake.nix"), $"nixos configuration on {image}");
            Check.Succeeded(await Incus.ExecRootAsync(name, "test", "-e", "/run/current-system"), $"nixos-rebuild switch on {image}");
            Check.Succeeded(await Incus.ExecRootAsync(name, "systemctl", "--version"), $"systemctl on {image}");
            Check.Succeeded(await Incus.ExecRootAsync(name, "test", "-d", "/run/systemd/system"), $"systemd running as init on {image}");
            Check.Succeeded(await Incus.ExecRootAsync(name, "test", "-x", "/sbin/simlog"), $"simlog on {image}");
            Check.Succeeded(await fixture.ExecAsUserAsync(name, "sudo", "-n", "true"), $"passwordless sudo on {image}");

            Check.NoError(await fixture.Daemon.SendAsync(fixture.StopMessage(name), Timeouts.StopStart), $"stop {image}");
            Check.NoError(await fixture.Daemon.SendAsync(fixture.DeleteMessage(name), Timeouts.Normal), $"delete {image}");
            await fixture.AssertAbsentAsync(name, $"absent after delete on {image}");
        }
        finally
        {
            await Incus.DeleteAsync(name);
            output.WriteLine($"images: {imagesBefore} before, {await Incus.ImageCountAsync()} after");
        }
    }
}
