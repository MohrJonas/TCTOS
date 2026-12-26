namespace TCTOS.Testing.Release.Infrastructure;

public static class Incus
{
    public static async Task<Dictionary<string, string>> StatesAsync()
    {
        var result = await ProcessRunner.RunAsync("incus", new[] { "list", "-f", "csv", "-c", "ns" }, Timeouts.Normal);
        RequireSuccess(result, "incus list");

        var states = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var line in SplitLines(result.StdOut))
        {
            var fields = line.Split(',');
            if (fields.Length < 2)
            {
                continue;
            }

            states[fields[0].Trim('"')] = fields[1].Trim('"');
        }

        return states;
    }

    public static async Task<string?> StateOfAsync(string name)
    {
        var states = await StatesAsync();
        return states.TryGetValue(name, out var state) ? state : null;
    }

    public static async Task<int> ImageCountAsync()
    {
        var result = await ProcessRunner.RunAsync("incus", new[] { "image", "list", "-f", "csv" }, Timeouts.Normal);
        RequireSuccess(result, "incus image list");
        return SplitLines(result.StdOut).Length;
    }

    public static async Task<ProcessResult> DeleteAsync(string name)
    {
        await ProcessRunner.RunAsync("incus", new[] { "config", "set", name, "security.protection.delete=false" }, Timeouts.Normal);
        return await ProcessRunner.RunAsync("incus", new[] { "delete", "-f", name }, Timeouts.StopStart);
    }

    public static Task<ProcessResult> ExecAsync(string name, uint uid, uint gid, params string[] command)
    {
        var args = new List<string> { "exec", name, "--user", uid.ToString(), "--group", gid.ToString(), "--" };
        args.AddRange(command);
        return ProcessRunner.RunAsync("incus", args, Timeouts.Normal);
    }

    public static Task<ProcessResult> ExecRootAsync(string name, params string[] command)
    {
        var args = new List<string> { "exec", name, "--" };
        args.AddRange(command);
        return ProcessRunner.RunAsync("incus", args, Timeouts.Normal);
    }

    public static async Task<string[]> DeviceListAsync(string name)
    {
        var result = await ProcessRunner.RunAsync("incus", new[] { "config", "device", "list", name }, Timeouts.Normal);
        RequireSuccess(result, "incus config device list " + name);

        // Incus 7.x prints a box-drawing table ("│ NAME │ TYPE │"), not one name per line.
        return SplitLines(result.StdOut)
            .Where(line => line.StartsWith('│'))
            .Select(line => line.Split('│', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Where(columns => columns.Length > 0)
            .Select(columns => columns[0])
            .Where(device => !string.Equals(device, "NAME", StringComparison.Ordinal))
            .OrderBy(device => device, StringComparer.Ordinal)
            .ToArray();
    }

    public static async Task<string> ConfigGetAsync(string name, string key)
    {
        var result = await ProcessRunner.RunAsync("incus", new[] { "config", "get", name, key }, Timeouts.Normal);
        RequireSuccess(result, $"incus config get {name} {key}");
        return result.StdOut.Trim();
    }

    private static string[] SplitLines(string text)
        => text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static void RequireSuccess(ProcessResult result, string what)
    {
        if (result.TimedOut || result.ExitCode != 0)
        {
            throw new InvalidOperationException($"{what} failed: {result.Describe()}");
        }
    }
}
