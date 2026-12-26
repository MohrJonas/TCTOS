using TCTOS.Testing.Release.Infrastructure;

namespace TCTOS.Testing.Release.Tests;

[Collection("Release")]
[Trait("Category", "Fast")]
public sealed class AclFastTests(ReleaseFixture fixture)
{
    [Fact]
    public async Task AclAdd_ThenList_ShowsTheAcl()
    {
        var acl = fixture.NewName("acl-list");
        try
        {
            var add = await fixture.Cli.RunAsync(["--plain", "acl", "add", acl, "-d", "release test"], Timeouts.Probe);
            Check.Succeeded(add, "acl add");

            var list = await fixture.Cli.RunAsync(["--plain", "acl", "list"], Timeouts.Probe);
            Check.Succeeded(list, "acl list");

            var names = list.StdOut
                .Split('\n')
                .Select(line => line.TrimEnd('\r').Split('\t')[0])
                .ToArray();
            Assert.Contains(acl, names);
        }
        finally
        {
            await RemoveAclAsync(acl);
        }
    }

    [Fact]
    public async Task RuleWithoutProtocol_ShowsProtocolAll()
    {
        var acl = fixture.NewName("acl-proto");
        try
        {
            var add = await fixture.Cli.RunAsync(["--plain", "acl", "add", acl], Timeouts.Probe);
            Check.Succeeded(add, "acl add");

            var rule = await fixture.Cli.RunAsync(
                ["--plain", "acl", "rule", "add", acl, "--action", "deny", "--to", "10.0.0.0/8"],
                Timeouts.Probe);
            Check.Succeeded(rule, "acl rule add without --protocol");

            var show = await fixture.Cli.RunAsync(["--plain", "acl", "show", acl], Timeouts.Probe);
            Check.Succeeded(show, "acl show");

            // The port column may be empty, so only the trailing \r is trimmed, never tabs.
            var columns = show.StdOut
                .Split('\n')
                .Select(line => line.TrimEnd('\r').Split('\t'))
                .FirstOrDefault(cells => cells.Contains("10.0.0.0/8"));

            Assert.True(columns is not null, $"no rule line for 10.0.0.0/8 in acl show output: {Check.Trimmed(show.StdOut)}");
            Assert.True(columns!.Length >= 4, $"rule line has {columns.Length} columns, expected at least 4: {string.Join(" | ", columns)}");
            Assert.Equal("deny", columns[1], ignoreCase: true);
            Assert.Equal("all", columns[3]);
        }
        finally
        {
            await RemoveAclAsync(acl);
        }
    }

    [Fact]
    public async Task RuleAdd_WithUnknownAction_Fails()
    {
        var acl = fixture.NewName("acl-bad");
        try
        {
            var add = await fixture.Cli.RunAsync(["--plain", "acl", "add", acl], Timeouts.Probe);
            Check.Succeeded(add, "acl add");

            var rule = await fixture.Cli.RunAsync(
                ["--plain", "acl", "rule", "add", acl, "--action", "bogus", "--to", "10.0.0.0/8"],
                Timeouts.Probe);
            Check.Failed(rule, "acl rule add with --action bogus");
        }
        finally
        {
            await RemoveAclAsync(acl);
        }
    }

    /// <summary>Removes a test ACL. Logs instead of throwing so it never masks the test result.</summary>
    private async Task RemoveAclAsync(string acl)
    {
        try
        {
            var result = await fixture.Cli.RunAsync(["--plain", "acl", "remove", acl], Timeouts.Probe);
            if (result.TimedOut || result.ExitCode != 0)
            {
                ReleaseLog.Note($"Cleanup: acl remove {acl} failed: {result.Describe()}");
            }
        }
        catch (Exception ex)
        {
            ReleaseLog.Note($"Cleanup: acl remove {acl} threw: {ex.Message}");
        }
    }
}
