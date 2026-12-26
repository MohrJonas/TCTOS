namespace TCTOS.Testing.Release.Infrastructure;

/// Writes and removes a throwaway .desktop file inside a container, so application export tests have a known input.
public static class DesktopProbe
{
    public const string FileName = "tctos-rt-probe.desktop";
    public const string ContainerPath = "/usr/share/applications/" + FileName;

    // Verbatim string: the backslash-n sequences reach printf unchanged.
    private const string Content = @"[Desktop Entry]\nType=Application\nName=TCTOS Release Probe\nExec=/bin/true\n";

    public static Task<ProcessResult> CreateAsync(string container) =>
        Incus.ExecRootAsync(container, "sh", "-c", $"mkdir -p /usr/share/applications && printf '{Content}' > {ContainerPath}");

    public static Task<ProcessResult> RemoveAsync(string container) =>
        Incus.ExecRootAsync(container, "rm", "-f", ContainerPath);
}
