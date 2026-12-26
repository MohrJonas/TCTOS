using System.Globalization;

namespace TCTOS.Testing.Release.Infrastructure;

public sealed record HostIdentity(uint Uid, uint Gid)
{
    public static HostIdentity Current()
    {
        uint? uid = null;
        uint? gid = null;

        foreach (var line in File.ReadLines("/proc/self/status"))
        {
            if (line.StartsWith("Uid:", StringComparison.Ordinal))
            {
                uid = RealId(line);
            }
            else if (line.StartsWith("Gid:", StringComparison.Ordinal))
            {
                gid = RealId(line);
            }
        }

        return new HostIdentity(
            uid ?? throw new InvalidOperationException("Could not read Uid from /proc/self/status."),
            gid ?? throw new InvalidOperationException("Could not read Gid from /proc/self/status."));
    }

    private static uint RealId(string line)
    {
        var fields = line.Split(new[] { '\t', ' ' }, StringSplitOptions.RemoveEmptyEntries);
        return uint.Parse(fields[1], CultureInfo.InvariantCulture);
    }
}
