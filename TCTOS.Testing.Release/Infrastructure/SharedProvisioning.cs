using Xunit.Abstractions;

namespace TCTOS.Testing.Release.Infrastructure;

/// Provisions the shared container once per run, so tests that need the playbook's tools do not depend on test order.
public static class SharedProvisioning
{
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static bool _provisioned;

    public static async Task EnsureProvisionedAsync(ReleaseFixture fixture, ITestOutputHelper output)
    {
        await Gate.WaitAsync();
        try
        {
            if (_provisioned)
                return;

            await fixture.EnsureRunningSharedAsync(output);
            var reply = await fixture.Daemon.SendAsync(fixture.ProvisionMessage(fixture.SharedContainer), Timeouts.Long);
            Check.NoError(reply, "provision shared container", Check.PreconditionPrefix);
            _provisioned = true;
        }
        finally
        {
            Gate.Release();
        }
    }
}
