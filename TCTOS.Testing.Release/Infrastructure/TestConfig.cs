using System.Text.RegularExpressions;

namespace TCTOS.Testing.Release.Infrastructure;

public sealed partial class TestConfig
{
    public const string EnableVariable = "TCTOS_RELEASE_TESTS";

    public required string RepoRoot { get; init; }
    public required string SocketPath { get; init; }
    public required string CliPath { get; init; }
    public required string DataRoot { get; init; }
    public required string RunId { get; init; }

    public string Prefix => "tctos-rt-" + RunId + "-";

    public string EditorScriptPath => Path.Combine(Path.GetTempPath(), Prefix + "editor.sh");

    public string ContainerDataDir(string name) => Path.Combine(DataRoot, "containers", name);

    public static TestConfig Load()
    {
        if (Environment.GetEnvironmentVariable(EnableVariable) != "1")
        {
            throw new InvalidOperationException(
                $"Release tests are disabled. Set {EnableVariable}=1 and TCTOS_RELEASE_DATA_ROOT to run them against the live daemon.");
        }

        var repoRoot = FindRepoRoot(AppContext.BaseDirectory);

        var socketPath = Environment.GetEnvironmentVariable("TCTOS_RELEASE_SOCKET");
        if (string.IsNullOrWhiteSpace(socketPath))
        {
            socketPath = "/tmp/tctos.socket";
        }

        var cliPath = Environment.GetEnvironmentVariable("TCTOS_RELEASE_CLI");
        if (string.IsNullOrWhiteSpace(cliPath))
        {
            cliPath = Path.Combine(repoRoot, "TCTOS.Console", "bin", "Debug", "net10.0", "tccc.dll");
        }

        cliPath = Path.GetFullPath(cliPath);
        if (!File.Exists(cliPath))
        {
            throw new InvalidOperationException($"CLI not found at {cliPath}. Build TCTOS.Console or set TCTOS_RELEASE_CLI.");
        }

        var dataRoot = Environment.GetEnvironmentVariable("TCTOS_RELEASE_DATA_ROOT");
        if (string.IsNullOrWhiteSpace(dataRoot))
        {
            throw new InvalidOperationException(
                "TCTOS_RELEASE_DATA_ROOT must be set to the daemon's data root, e.g. /tmp/tctos-data.");
        }

        dataRoot = Path.GetFullPath(dataRoot);
        if (!Directory.Exists(dataRoot))
        {
            throw new InvalidOperationException($"Data root {dataRoot} does not exist.");
        }

        var runId = Environment.GetEnvironmentVariable("TCTOS_RELEASE_RUN_ID");
        if (string.IsNullOrWhiteSpace(runId))
        {
            runId = Guid.NewGuid().ToString("N")[..8];
        }

        if (!RunIdPattern().IsMatch(runId))
        {
            throw new InvalidOperationException("TCTOS_RELEASE_RUN_ID must match ^[a-z0-9]{1,12}$.");
        }

        var config = new TestConfig
        {
            RepoRoot = repoRoot,
            SocketPath = socketPath,
            CliPath = cliPath,
            DataRoot = dataRoot,
            RunId = runId,
        };

        if (ReleaseLog.LogFile is null)
        {
            var logPath = Environment.GetEnvironmentVariable("TCTOS_RELEASE_LOG");
            if (string.IsNullOrWhiteSpace(logPath))
            {
                var stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
                logPath = Path.Combine(repoRoot, "TCTOS.Testing.Release", "artifacts", $"release-{stamp}-{runId}.log");
            }

            ReleaseLog.Configure(logPath);
            ReleaseLog.Write(
                "run",
                $"socket={socketPath} cli={cliPath} dataRoot={dataRoot} runId={runId} host={Environment.MachineName}");
        }

        return config;
    }

    private static string FindRepoRoot(string start)
    {
        var dir = new DirectoryInfo(start);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "TCTOS.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException($"Could not find TCTOS.sln above {start}.");
    }

    [GeneratedRegex("^[a-z0-9]{1,12}$")]
    private static partial Regex RunIdPattern();
}
