using System.Net;
using System.Net.Sockets;

namespace TCTOS.Operations;

// Compiles an ordered, first-match rule list into Incus egress drop rules.
// The default action is allow, so allow rules are never emitted. Incus ignores rule order
// and resolves drops and allows by action, so the compiler instead emits only the drops
// that cover the packets whose first matching rule is a deny.
internal static class NetworkAclCompiler
{
    private const int MaxPort = 65535;
    private const int IPv4Width = 32;
    private const int IPv6Width = 128;

    public static List<CompiledDropRule> Compile(IReadOnlyList<NetworkAclRuleSpec> rules)
    {
        var result = new List<CompiledDropRule>();
        foreach (var width in new[] { IPv4Width, IPv6Width })
        {
            var familyRules = rules.Where(r => WidthOf(r.Destination) == width).ToList();
            if (familyRules.Count > 0)
                result.AddRange(CompileFamily(familyRules, width));
        }
        return result;
    }

    private static int WidthOf(IPNetwork network) =>
        network.BaseAddress.AddressFamily == AddressFamily.InterNetworkV6 ? IPv6Width : IPv4Width;

    private static List<CompiledDropRule> CompileFamily(List<NetworkAclRuleSpec> rules, int width)
    {
        var targets = rules.Select(rule =>
        {
            var prefix = rule.Destination.PrefixLength;
            var first = ToValue(rule.Destination.BaseAddress) & ~HostBits(width, prefix);
            return new Target(rule, first, first | HostBits(width, prefix));
        }).ToList();

        var leaves = new List<Leaf>();
        Partition(0, 0, width, targets, leaves);

        var intervals = PortIntervals(rules);
        var tcpBlocked = Blocked(leaves, intervals, "tcp");
        var udpBlocked = Blocked(leaves, intervals, "udp");
        var nonPortBlocked = leaves.Select(leaf => IsDenied(leaf, r => r.Protocol is null)).ToArray();

        // A leaf is fully blocked when every protocol is denied to it. An unset-protocol drop
        // covers exactly that, so it is emitted once for those leaves and they are left out of
        // the per-protocol rules. Incus cannot express "everything except tcp/udp/icmp" for
        // a leaf that is only partly blocked, so those leaves keep only their tcp/udp/icmp rules.
        var fullyBlocked = leaves.Select((_, i) =>
            nonPortBlocked[i] && tcpBlocked[i].All(b => b) && udpBlocked[i].All(b => b)).ToArray();

        var result = new List<CompiledDropRule>();

        var fullLeaves = Indices(fullyBlocked, true);
        if (fullLeaves.Count > 0)
            result.Add(new CompiledDropRule(null, Destinations(leaves, fullLeaves, width), null));

        var openLeaves = Indices(fullyBlocked, false);

        var icmpLeaves = openLeaves.Where(i => nonPortBlocked[i]).ToList();
        if (icmpLeaves.Count > 0)
            result.Add(new CompiledDropRule(
                width == IPv4Width ? "icmp4" : "icmp6",
                Destinations(leaves, icmpLeaves, width),
                null));

        result.AddRange(PortRules("tcp", tcpBlocked, openLeaves, intervals, leaves, width));
        result.AddRange(PortRules("udp", udpBlocked, openLeaves, intervals, leaves, width));
        return result;
    }

    private static IEnumerable<CompiledDropRule> PortRules(
        string protocol,
        bool[][] blocked,
        List<int> openLeaves,
        List<PortRange> intervals,
        List<Leaf> leaves,
        int width
    )
    {
        // Intervals that block the same set of destinations share one rule.
        var groups = new Dictionary<string, (List<int> Leaves, List<PortRange> Ports)>();
        for (var j = 0; j < intervals.Count; j++)
        {
            var blockedLeaves = openLeaves.Where(i => blocked[i][j]).ToList();
            if (blockedLeaves.Count == 0)
                continue;

            var key = string.Join(',', blockedLeaves);
            if (!groups.TryGetValue(key, out var group))
            {
                group = (blockedLeaves, []);
                groups[key] = group;
            }
            group.Ports.Add(intervals[j]);
        }

        foreach (var (groupLeaves, ports) in groups.Values)
        {
            yield return new CompiledDropRule(
                protocol,
                Destinations(leaves, groupLeaves, width),
                FormatPorts(MergeAdjacent(ports)));
        }
    }

    private static bool[][] Blocked(List<Leaf> leaves, List<PortRange> intervals, string protocol) =>
        leaves.Select(leaf => intervals.Select(interval =>
            IsDenied(leaf, r => MatchesProtocol(r, protocol) && MatchesPorts(r, interval))).ToArray()).ToArray();

    private static bool IsDenied(Leaf leaf, Func<NetworkAclRuleSpec, bool> matches) =>
        leaf.Matches.Select(t => t.Rule).FirstOrDefault(matches) is { Deny: true };

    private static bool MatchesProtocol(NetworkAclRuleSpec rule, string protocol) =>
        rule.Protocol is null || rule.Protocol == protocol;

    private static bool MatchesPorts(NetworkAclRuleSpec rule, PortRange interval) =>
        rule.Port is null || (rule.Port.Low <= interval.Low && interval.High <= rule.Port.High);

    // Splits the address space into aligned blocks. Each block is either disjoint from every
    // rule or fully inside every rule that touches it, so a first match is the same for all of it.
    private static void Partition(UInt128 first, int prefix, int width, List<Target> candidates, List<Leaf> leaves)
    {
        var last = first | HostBits(width, prefix);
        var overlapping = candidates.Where(t => t.First <= last && first <= t.Last).ToList();
        if (overlapping.Count == 0)
            return;

        if (overlapping.All(t => t.First <= first && last <= t.Last))
        {
            leaves.Add(new Leaf(first, prefix, overlapping));
            return;
        }

        var half = UInt128.One << (width - prefix - 1);
        Partition(first, prefix + 1, width, overlapping, leaves);
        Partition(first + half, prefix + 1, width, overlapping, leaves);
    }

    // Cuts 1-65535 at every port range boundary so each interval is wholly inside or outside each range. Port 0 is not valid for tcp or udp.
    private static List<PortRange> PortIntervals(List<NetworkAclRuleSpec> rules)
    {
        var starts = new SortedSet<int> { 1 };
        foreach (var port in rules.Select(r => r.Port).OfType<PortRange>())
        {
            starts.Add(port.Low);
            if (port.High < MaxPort)
                starts.Add(port.High + 1);
        }

        var list = starts.ToList();
        return list.Select((start, i) =>
            new PortRange(start, i + 1 < list.Count ? list[i + 1] - 1 : MaxPort)).ToList();
    }

    private static List<PortRange> MergeAdjacent(List<PortRange> ranges)
    {
        var merged = new List<PortRange>();
        foreach (var range in ranges)
        {
            if (merged.Count > 0 && merged[^1].High + 1 == range.Low)
                merged[^1] = merged[^1] with { High = range.High };
            else
                merged.Add(range);
        }
        return merged;
    }

    private static string? FormatPorts(List<PortRange> ranges)
    {
        if (ranges is [{ Low: 1, High: MaxPort }])
            return null;

        return string.Join(',', ranges.Select(r => r.Low == r.High ? $"{r.Low}" : $"{r.Low}-{r.High}"));
    }

    private static List<int> Indices(bool[] flags, bool value) =>
        Enumerable.Range(0, flags.Length).Where(i => flags[i] == value).ToList();

    private static string Destinations(List<Leaf> leaves, List<int> indices, int width) =>
        string.Join(',', indices.Select(i => FormatCidr(leaves[i].First, leaves[i].Prefix, width)));

    private static UInt128 HostBits(int width, int prefix)
    {
        var bits = width - prefix;
        return bits >= 128 ? UInt128.MaxValue : (UInt128.One << bits) - UInt128.One;
    }

    private static UInt128 ToValue(IPAddress address)
    {
        UInt128 value = 0;
        foreach (var b in address.GetAddressBytes())
            value = (value << 8) | b;
        return value;
    }

    private static string FormatCidr(UInt128 value, int prefix, int width)
    {
        var bytes = new byte[width / 8];
        for (var i = bytes.Length - 1; i >= 0; i--)
        {
            bytes[i] = (byte)value;
            value >>= 8;
        }
        return $"{new IPAddress(bytes)}/{prefix}";
    }

    private sealed record Target(NetworkAclRuleSpec Rule, UInt128 First, UInt128 Last);

    private sealed record Leaf(UInt128 First, int Prefix, List<Target> Matches);
}

internal sealed record PortRange(int Low, int High);

internal sealed record NetworkAclRuleSpec(bool Deny, IPNetwork Destination, string? Protocol, PortRange? Port);

// Null protocol means all protocols. Null port means all ports.
internal sealed record CompiledDropRule(string? Protocol, string Destination, string? Port);
