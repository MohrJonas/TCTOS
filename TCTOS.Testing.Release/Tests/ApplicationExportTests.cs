using TCTOS.Abstractions.Data.Messages;
using TCTOS.Testing.Release.Infrastructure;
using Xunit.Abstractions;

namespace TCTOS.Testing.Release.Tests;

[Collection("Release")]
[Trait("Category", "Container")]
public sealed class ApplicationExportTests(ReleaseFixture fixture, ITestOutputHelper output)
{
    private const string MissingDesktopFile = "/nonexistent/tctos-rt.desktop";

    // One ordered scenario: each step depends on the one before it.
    // The probe .desktop file is never exported, so no host state is touched.
    [Fact]
    public async Task ApplicationExport_Lifecycle()
    {
        var shared = fixture.SharedContainer;
        await fixture.PrepareRunningSharedAsync(output);
        try
        {
            Check.Succeeded(await DesktopProbe.CreateAsync(shared), "create probe desktop file");

            var exportable = await fixture.Daemon.SendAsync(fixture.ListExportableMessage(shared), Timeouts.Normal);
            Check.NoError(exportable, "listExportableApps");
            var listing = exportable.DataAs<List<string>>();
            Assert.True(listing is { Count: > 0 }, "listExportableApps returned an empty listing");
            Assert.True(
                listing!.Any(p => p.EndsWith(DesktopProbe.FileName, StringComparison.Ordinal)),
                $"listExportableApps did not list the probe {DesktopProbe.FileName}. Listing: {string.Join(", ", listing)}");

            var exported = await fixture.Daemon.SendAsync(new ListExportedApplicationsSocketMessage(shared), Timeouts.Normal);
            Check.NoError(exported, "listExportedApps");

            var export = await fixture.Daemon.SendAsync(
                new ExportApplicationSocketMessage { ContainerName = shared, ApplicationPath = MissingDesktopFile },
                Timeouts.Normal);
            Check.ErrorExpected(export, "exportApp on a missing file");

            var unexport = await fixture.Daemon.SendAsync(
                new UnExportApplicationSocketMessage { ContainerName = shared, ApplicationPath = MissingDesktopFile },
                Timeouts.Normal);
            Assert.True(unexport.HasReply && !unexport.TimedOut, "unexportApp on a missing file did not reply");

            var cli = await fixture.Cli.RunAsync(["ct", "application", "ls", shared], Timeouts.Normal);
            Check.Succeeded(cli, "ct application ls");
        }
        finally
        {
            await DesktopProbe.RemoveAsync(shared);
        }
    }
}
