namespace TCTOS.GUI.ViewModels;

internal static class Format
{
    public static string Join(IEnumerable<string> values) => string.Join(", ", values);

    public static string OrDash(string? value) => string.IsNullOrWhiteSpace(value) ? "-" : value;

    public const int MaxShortNameLength = 20;

    public static string ShortName(string name) =>
        name.Length <= MaxShortNameLength ? name : string.Concat(name.AsSpan(0, MaxShortNameLength - 1), "…");

    public static string UsedBy(string[] usedBy) =>
        usedBy.Length == 0 ? "Unused" : $"Used by {Join(usedBy)}";

    public static string FormatTime(DateTime? time) =>
        time is null ? "-" : time.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm");

    public static string FormatSize(long? bytes)
    {
        if (bytes is null) return "-";

        double size = bytes.Value;
        string[] units = ["B", "KB", "MB", "GB"];
        var unit = 0;
        while (size >= 1024 && unit < units.Length - 1)
        {
            size /= 1024;
            unit++;
        }

        return unit == 0 ? $"{size:0} B" : $"{size:0.0} {units[unit]}";
    }
}
