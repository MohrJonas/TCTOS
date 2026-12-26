using System.ComponentModel;
using System.Diagnostics;

namespace TCTOS.Testing.Release.Infrastructure;

public sealed record ProcessResult(int? ExitCode, string StdOut, string StdErr, bool TimedOut)
{
    public string Combined => StdOut + "\n" + StdErr;

    public string Describe()
    {
        var exit = TimedOut ? "timed out" : ExitCode?.ToString() ?? "unknown";
        return $"exit={exit}, stdout=\"{Check.Trimmed(StdOut)}\", stderr=\"{Check.Trimmed(StdErr)}\"";
    }
}

public static class ProcessRunner
{
    public static async Task<ProcessResult> RunAsync(
        string fileName,
        IEnumerable<string> args,
        TimeSpan timeout,
        IReadOnlyDictionary<string, string>? env = null)
    {
        var argArray = args.ToArray();
        var result = await RunCoreAsync(fileName, argArray, timeout, env);

        ReleaseLog.Write(
            "process",
            $"{fileName} {string.Join(' ', argArray.Select(Quote))}{Environment.NewLine}" +
            $"result: {(result.TimedOut ? "timed out" : $"exit {result.ExitCode}")}{Environment.NewLine}" +
            $"--- stdout ---{Environment.NewLine}{result.StdOut}{Environment.NewLine}" +
            $"--- stderr ---{Environment.NewLine}{result.StdErr}");

        return result;
    }

    private static async Task<ProcessResult> RunCoreAsync(
        string fileName,
        string[] args,
        TimeSpan timeout,
        IReadOnlyDictionary<string, string>? env)
    {
        var startInfo = new ProcessStartInfo(fileName)
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };

        foreach (var arg in args)
        {
            startInfo.ArgumentList.Add(arg);
        }

        if (env is not null)
        {
            foreach (var pair in env)
            {
                startInfo.Environment[pair.Key] = pair.Value;
            }
        }

        using Process process = Process.Start(startInfo)!;
        process.StandardInput.Close();

        Task<string> outputTask = process.StandardOutput.ReadToEndAsync();
        Task<string> errorTask = process.StandardError.ReadToEndAsync();
        Task allTask = Task.WhenAll(outputTask, errorTask, process.WaitForExitAsync());
        Task timeoutTask = Task.Delay(timeout);

        if (!ReferenceEquals(await Task.WhenAny(allTask, timeoutTask), allTask))
        {
            KillTree(process);
            await Task.WhenAny(allTask, Task.Delay(TimeSpan.FromSeconds(5)));

            var completed = allTask.IsCompletedSuccessfully;
            return new ProcessResult(
                null,
                completed ? outputTask.Result : string.Empty,
                completed ? errorTask.Result : string.Empty,
                true);
        }

        return new ProcessResult(process.ExitCode, outputTask.Result, errorTask.Result, false);
    }

    private static string Quote(string arg)
        => arg.Length > 0 && arg.IndexOfAny([' ', '\t', '"']) < 0 ? arg : "\"" + arg.Replace("\"", "\\\"") + "\"";

    private static void KillTree(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
        }
        catch (Win32Exception)
        {
        }
    }
}
