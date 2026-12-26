using System.Text.Json;
using TCTOS.Abstractions.Data;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Features.Abstractions;
using Xunit.Abstractions;

namespace TCTOS.Testing.Release.Infrastructure;

public sealed class ReleaseFixture : IAsyncLifetime
{
    private const string Running = "RUNNING";
    private const string Stopped = "STOPPED";
    private const int MaxFeatureResetPasses = 10;

    private static readonly SemaphoreSlim SharedGate = new(1, 1);

    public ReleaseFixture()
    {
        Config = TestConfig.Load();
        Daemon = new DaemonClient(Config.SocketPath);
        Cli = new CliRunner(Config);
        Host = HostIdentity.Current();
        SharedContainer = NewName("shared");
    }

    public TestConfig Config { get; }

    public DaemonClient Daemon { get; }

    public CliRunner Cli { get; }

    public HostIdentity Host { get; }

    /// <summary>A long-lived container that every test may reuse. Created on demand and never deleted by tests.</summary>
    public string SharedContainer { get; }

    public async Task InitializeAsync()
    {
        Assert.True(
            File.Exists(Config.SocketPath),
            $"{Check.PreconditionPrefix}daemon socket {Config.SocketPath} does not exist.");

        var reply = await Daemon.SendAsync(new ListAllFeaturesSocketMessage(), Timeouts.Probe);
        Check.NoError(reply, "liveness probe (listFeatures)", Check.PreconditionPrefix);
    }

    public async Task DisposeAsync()
    {
        var names = new SortedSet<string>(StringComparer.Ordinal);

        try
        {
            foreach (var name in (await Incus.StatesAsync()).Keys)
            {
                if (name.StartsWith(Config.Prefix, StringComparison.Ordinal))
                {
                    names.Add(name);
                }
            }
        }
        catch (Exception ex)
        {
            ReleaseLog.Note($"Cleanup: could not list incus instances: {ex.Message}");
        }

        try
        {
            var containersDir = Path.Combine(Config.DataRoot, "containers");
            if (Directory.Exists(containersDir))
            {
                foreach (var dir in Directory.GetDirectories(containersDir))
                {
                    var name = Path.GetFileName(dir);
                    if (name.StartsWith(Config.Prefix, StringComparison.Ordinal))
                    {
                        names.Add(name);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            ReleaseLog.Note($"Cleanup: could not list container data directories: {ex.Message}");
        }

        foreach (var name in names)
        {
            await TryStopAsync(name);

            try
            {
                await Daemon.SendAsync(DeleteMessage(name), Timeouts.StopStart);
            }
            catch (Exception ex)
            {
                ReleaseLog.Note($"Cleanup: daemon delete of {name} failed: {ex.Message}");
            }

            try
            {
                if (await Incus.StateOfAsync(name) is not null)
                {
                    var deleted = await Incus.DeleteAsync(name);
                    if (deleted.TimedOut || deleted.ExitCode != 0)
                    {
                        ReleaseLog.Note($"Cleanup: incus delete of {name} failed: {deleted.Describe()}");
                    }
                }
            }
            catch (Exception ex)
            {
                ReleaseLog.Note($"Cleanup: incus delete of {name} threw: {ex.Message}");
            }

            try
            {
                RemoveDataDirectory(name);
            }
            catch (Exception ex)
            {
                ReleaseLog.Note($"Cleanup: removing data directory of {name} failed: {ex.Message}");
            }
        }

        try
        {
            if (File.Exists(Config.EditorScriptPath))
            {
                File.Delete(Config.EditorScriptPath);
            }
        }
        catch (Exception ex)
        {
            ReleaseLog.Note($"Cleanup: could not delete editor script: {ex.Message}");
        }
    }

    public string NewName(string suffix) => Config.Prefix + suffix;

    public CreateContainerSocketMessage CreateMessage(string name, string image, string[] features, string? description = null)
        => new()
        {
            ContainerName = name,
            Image = image,
            Features = features,
            Description = description,
            Color = new Color { Red = 0, Green = 255, Blue = 0 },
            Uid = Host.Uid,
            Gid = Host.Gid,
        };

    public StartContainerSocketMessage StartMessage(string name)
        => new()
        {
            ContainerName = name,
            StartupReason = StartupReason.ManualStart,
            Uid = Host.Uid,
            Gid = Host.Gid,
            Environment = new Dictionary<string, string>(),
        };

    public StopContainerSocketMessage StopMessage(string name) 
        => new() 
        { 
            ContainerName = name,
            ShutdownReason = ShutdownReason.ManualShutdown
        };

    public DeleteContainerSocketMessage DeleteMessage(string name) => new(name);

    public ProvisionSocketMessage ProvisionMessage(string name)
        => new() { ContainerName = name, Uid = Host.Uid, Gid = Host.Gid };

    public GetProvisionContentSocketMessage GetProvisionMessage(string name) => new() { ContainerName = name };

    public SetProvisionContentSocketMessage SetProvisionMessage(string name, string content)
        => new() { ContainerName = name, Content = content };

    public AddFeatureSocketMessage AddFeatureMessage(string name, string feature)
        => new() { ContainerName = name, FeatureName = feature };

    public RemoveFeatureSocketMessage RemoveFeatureMessage(string name, string feature)
        => new() { ContainerName = name, FeatureName = feature };

    public LaunchSocketMessage LaunchMessage(string name, string command, params string[] args)
        => new()
        {
            ContainerName = name,
            Command = command,
            Args = args,
            Uid = Host.Uid,
            Gid = Host.Gid,
        };

    public ListExportableApplicationsMessage ListExportableMessage(string name) => new() { ContainerName = name };

    public Task<ProcessResult> ExecAsUserAsync(string name, params string[] command)
        => Incus.ExecAsync(name, Host.Uid, Host.Gid, command);

    public async Task<DaemonReply> AddFeatureAsync(string name, string feature)
        => await Daemon.SendAsync(AddFeatureMessage(name, feature), Timeouts.Normal);

    public async Task<DaemonReply> RemoveFeatureAsync(string name, string feature)
        => await Daemon.SendAsync(RemoveFeatureMessage(name, feature), Timeouts.Normal);

    public async Task<string> GetProvisionAsync(string name)
    {
        var reply = await Daemon.SendAsync(GetProvisionMessage(name), Timeouts.Normal);
        Check.NoError(reply, $"get provision content of {name}");

        var content = reply.DataAs<string>();
        Assert.True(content is not null, $"get provision content of {name}: response carried no string. Raw: {Check.Trimmed(reply.Raw)}");
        return content!;
    }

    public async Task<DaemonReply> SetProvisionAsync(string name, string content)
        => await Daemon.SendAsync(SetProvisionMessage(name, content), Timeouts.Normal);

    public async Task TryRestoreProvisionAsync(string name, string content, ITestOutputHelper output)
    {
        try
        {
            var reply = await SetProvisionAsync(name, content);
            if (reply.TimedOut || !string.IsNullOrEmpty(reply.Response?.Error))
            {
                output.WriteLine($"Could not restore provision content of {name}: {Check.Trimmed(reply.Raw)}");
            }
        }
        catch (Exception ex)
        {
            output.WriteLine($"Could not restore provision content of {name}: {ex.Message}");
        }
    }

    /// <summary>Ensures the shared container exists. Created with debian/bookworm and no features.</summary>
    public async Task EnsureSharedAsync(ITestOutputHelper output)
    {
        await SharedGate.WaitAsync();
        try
        {
            if (await IncusStateAsync(SharedContainer) is not null)
            {
                return;
            }

            output.WriteLine($"Creating shared container {SharedContainer}.");
            var reply = await Daemon.SendAsync(
                CreateMessage(SharedContainer, "debian/bookworm", [], "release-test shared container"),
                Timeouts.Long);
            Check.NoError(reply, "create shared container", Check.PreconditionPrefix);
            await AssertStateAsync(SharedContainer, Stopped, "create shared container", Check.PreconditionPrefix);
        }
        finally
        {
            SharedGate.Release();
        }
    }

    public async Task EnsureRunningAsync(string name, string prefix = "")
    {
        var state = await IncusStateAsync(name);
        Assert.True(state is not null, $"{prefix}container {name} does not exist.");

        if (!string.Equals(state, Running, StringComparison.OrdinalIgnoreCase))
        {
            var reply = await Daemon.SendAsync(StartMessage(name), Timeouts.StopStart);
            Check.NoError(reply, $"start {name}", prefix);
        }

        await AssertStateAsync(name, Running, $"start {name}", prefix);
    }

    public async Task EnsureStoppedAsync(string name, string prefix = "")
    {
        var state = await IncusStateAsync(name);
        Assert.True(state is not null, $"{prefix}container {name} does not exist.");

        if (!string.Equals(state, Stopped, StringComparison.OrdinalIgnoreCase))
        {
            var reply = await Daemon.SendAsync(StopMessage(name), Timeouts.StopStart);
            Check.NoError(reply, $"stop {name}", prefix);
        }

        await AssertStateAsync(name, Stopped, $"stop {name}", prefix);
    }

    public async Task EnsureRunningSharedAsync(ITestOutputHelper output)
    {
        await EnsureSharedAsync(output);
        await EnsureRunningAsync(SharedContainer, Check.PreconditionPrefix);
    }

    public async Task PrepareStoppedSharedAsync(ITestOutputHelper output, string prefix = "")
    {
        await EnsureSharedAsync(output);
        await EnsureStoppedAsync(SharedContainer, prefix);
        await ResetFeaturesAsync(SharedContainer, prefix);
    }

    public async Task PrepareRunningSharedAsync(ITestOutputHelper output)
    {
        await PrepareStoppedSharedAsync(output, Check.PreconditionPrefix);
        await EnsureRunningAsync(SharedContainer, Check.PreconditionPrefix);
    }

    /// <summary>Stops a container through the daemon if it is running. Never throws.</summary>
    public async Task TryStopAsync(string name)
    {
        try
        {
            var state = await Incus.StateOfAsync(name);
            if (!string.Equals(state, Running, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            var reply = await Daemon.SendAsync(StopMessage(name), Timeouts.StopStart);
            if (reply.TimedOut || !string.IsNullOrEmpty(reply.Response?.Error))
            {
                ReleaseLog.Note($"Cleanup: daemon stop of {name} failed: {Check.Trimmed(reply.Raw)}");
            }
        }
        catch (Exception ex)
        {
            ReleaseLog.Note($"Cleanup: stopping {name} threw: {ex.Message}");
        }
    }

    /// <summary>
    /// Reads the features recorded in the container's configuration.json.
    /// Returns null when the file does not exist.
    /// </summary>
    public string[]? ReadConfigFeatures(string name)
    {
        var path = Path.Combine(Config.ContainerDataDir(name), "configuration.json");
        if (!File.Exists(path))
        {
            return null;
        }

        using var document = JsonDocument.Parse(File.ReadAllText(path));
        foreach (var property in document.RootElement.EnumerateObject())
        {
            if (!string.Equals(property.Name, "features", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            return property.Value.ValueKind == JsonValueKind.Array
                ? property.Value.EnumerateArray().Select(element => element.GetString() ?? string.Empty).ToArray()
                : Array.Empty<string>();
        }

        return Array.Empty<string>();
    }

    public string[] RequireConfigFeatures(string name)
    {
        var features = ReadConfigFeatures(name);
        Assert.True(features is not null, $"configuration.json for {name} does not exist.");
        return features!;
    }

    /// <summary>Removes every feature from a container so later tests start from a known state.</summary>
    public async Task ResetFeaturesAsync(string name, string prefix = "")
    {
        for (var pass = 0; pass < MaxFeatureResetPasses; pass++)
        {
            var features = ReadConfigFeatures(name) ?? Array.Empty<string>();
            if (features.Length == 0)
            {
                return;
            }

            var reply = await RemoveFeatureAsync(name, features[0]);
            Check.NoError(reply, $"reset: remove {features[0]} from {name}", prefix);
        }

        var remaining = ReadConfigFeatures(name) ?? Array.Empty<string>();
        Assert.True(
            remaining.Length == 0,
            $"{prefix}reset: features still present on {name}: [{string.Join(", ", remaining)}].");
    }

    /// <summary>Best-effort feature reset for finally blocks. Never throws.</summary>
    public async Task TryResetFeaturesAsync(string name, ITestOutputHelper output)
    {
        try
        {
            await ResetFeaturesAsync(name);
        }
        catch (Exception ex)
        {
            output.WriteLine($"Could not reset features of {name}: {ex.Message}");
        }
    }

    public async Task AssertStateAsync(string name, string expected, string step, string prefix = "")
    {
        var state = await IncusStateAsync(name);
        Assert.True(
            string.Equals(state, expected, StringComparison.OrdinalIgnoreCase),
            $"{prefix}{step}: expected {name} to be {expected}, incus reports {state ?? "absent"}.");
    }

    /// <summary>Asserts a container is gone from incus AND its TCTOS data directory is gone (D1).</summary>
    public async Task AssertAbsentAsync(string name, string step, string prefix = "")
    {
        var state = await IncusStateAsync(name);
        Assert.True(state is null, $"{prefix}{step}: incus still lists {name} as {state}.");

        var dataDir = Config.ContainerDataDir(name);
        Assert.False(Path.Exists(dataDir), $"{prefix}{step}: data directory {dataDir} still exists.");
    }

    public Task<HostSnapshot> SnapshotAsync() => HostSnapshot.TakeAsync(Config);

    private static async Task<string?> IncusStateAsync(string name)
    {
        try
        {
            return await Incus.StateOfAsync(name);
        }
        catch (InvalidOperationException ex)
        {
            Assert.Fail(Check.PreconditionPrefix + ex.Message);
            return null;
        }
    }

    private void RemoveDataDirectory(string name)
    {
        var dir = Config.ContainerDataDir(name);
        if (!Directory.Exists(dir))
        {
            return;
        }

        if (IsMountedAtOrBelow(dir))
        {
            ReleaseLog.Note($"Cleanup: not removing {dir} because a mount exists at or below it.");
            return;
        }

        Directory.Delete(dir, recursive: true);
    }

    private static bool IsMountedAtOrBelow(string path)
    {
        if (!File.Exists("/proc/mounts"))
        {
            return false;
        }

        var root = path.TrimEnd('/');
        foreach (var line in File.ReadLines("/proc/mounts"))
        {
            var fields = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (fields.Length < 2)
            {
                continue;
            }

            var mountPoint = fields[1].Replace("\\040", " ", StringComparison.Ordinal);
            if (mountPoint == root || mountPoint.StartsWith(root + "/", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}

[CollectionDefinition("Release")]
public sealed class ReleaseCollection : ICollectionFixture<ReleaseFixture>
{
}
