using Spectre.Console;
using TCTOS.Abstractions.Data;

namespace TCTOS.Console;

public static class Extensions
{
    public static void ExitWithError(this string? error, int exitCode = 1)
    {
        if (error == null)
            return;
        AnsiConsole.MarkupLine($"[bold red]{Markup.Escape(error)}[/]");
        Environment.Exit(exitCode);
    }

    public static void ExitOnError(this SocketResponse response) => ExitWithError(response.Error, response.ExitCode ?? 1);

    public static void ExitOnError<TData>(this SocketResponse<TData> response) => ExitWithError(response.Error);

    public static Spectre.Console.Color AsSpectreColor(this Abstractions.Data.Color color) => new(color.Red, color.Green, color.Blue);
}
