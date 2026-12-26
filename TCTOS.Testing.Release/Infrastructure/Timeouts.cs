namespace TCTOS.Testing.Release.Infrastructure;

public static class Timeouts
{
    /// <summary>Raw daemon reads that are expected to be quick, including malformed input.</summary>
    public static readonly TimeSpan Probe = TimeSpan.FromSeconds(10);

    public static readonly TimeSpan Normal = TimeSpan.FromSeconds(60);

    /// <summary>Starting or stopping a container, including the start-up simlog and dbus work.</summary>
    public static readonly TimeSpan StopStart = TimeSpan.FromMinutes(3);

    /// <summary>Image pulls and full provisioning runs.</summary>
    public static readonly TimeSpan Long = TimeSpan.FromMinutes(30);
}
