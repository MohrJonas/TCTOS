namespace TCTOS.Testing.Release.Infrastructure;

/// <summary>
/// Full-fidelity run log. Every daemon exchange and process invocation is appended here untruncated,
/// so the console (xunit) output can stay readable while nothing is lost.
/// </summary>
public static class ReleaseLog
{
    private static readonly object Gate = new();
    private static string? logFile;

    public static string? LogFile => logFile;

    public static void Configure(string path)
    {
        var full = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);

        lock (Gate)
        {
            logFile = full;
        }

        Write("run", $"Release run log: {full}");
    }

    public static void Write(string category, string text)
    {
        lock (Gate)
        {
            if (logFile is null)
            {
                return;
            }

            var stamp = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff");
            File.AppendAllText(logFile, $"{stamp} [{category}] {text}{Environment.NewLine}");
        }
    }

    public static void Note(string text)
    {
        Console.Error.WriteLine(text);
        Write("note", text);
    }
}
