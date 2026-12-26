using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using TCTOS.Abstractions;
using TCTOS.Abstractions.Data;
using TCTOS.Abstractions.Incus.DTOs;
using TCTOS.Common;
using TCTOS.Operations.Exceptions;

namespace TCTOS.Operations;

public static class NetworkAclOperation
{
    private const string IncusNamePrefix = "tctos-";
    private const string BridgeNetworkType = "bridge";
    private const string RulesConfigKey = "user.tctos.rules";
    private const string AllowAction = "allow";
    private const string DenyAction = "deny";
    private const string IncusDropAction = "drop";

    private static readonly Regex PortPattern = new("^[0-9]+(-[0-9]+)?$", RegexOptions.CultureInvariant);

    public static Task<Result<NetworkAclSummary[]>> ListAsync(
        ILogger logger,
        IIncusClient incusClient
    ) => RunCatchingAsync(async () =>
    {
        logger.LogDebug("Listing network ACLs");
        var acls = await GetManagedAclsAsync(incusClient);

        return acls.Select(static a => new NetworkAclSummary(
            a.Name[IncusNamePrefix.Length..],
            LoadRules(a).Count,
            ToUsedBy(a.UsedBy)
        )).ToArray();
    });

    public static Task<Result<NetworkAclDetails>> ShowAsync(
        string name,
        ILogger logger,
        IIncusClient incusClient
    ) => RunCatchingAsync(async () =>
    {
        logger.LogDebug("Showing network ACL {AclName}", name);
        var acl = await GetAclAsync(name, incusClient);

        var rules = LoadRules(acl).Select(static (rule, i) => new NetworkAclRuleEntry(
            i + 1,
            rule.Action,
            rule.Destination,
            rule.Protocol ?? "all",
            rule.Port
        )).ToArray();

        return new NetworkAclDetails(
            name,
            string.IsNullOrEmpty(acl.Description) ? null : acl.Description,
            ToUsedBy(acl.UsedBy),
            rules
        );
    });

    public static Task<Result> CreateAsync(
        string name,
        string? description,
        ILogger logger,
        IIncusClient incusClient
    ) => RunCatchingAsync(async () =>
    {
        logger.LogDebug("Creating network ACL {AclName}", name);
        var incusName = ToIncusName(name);

        var existingAcls = await GetManagedAclsAsync(incusClient);
        if (existingAcls.Any(a => a.Name == incusName))
        {
            logger.LogWarning("Network ACL {AclName} already exists", name);
            throw new NetworkAclAlreadyExistsException(name);
        }

        var response = await incusClient.CreateNetworkAclAsync(new NetworkAclsPost
        {
            Name = incusName,
            Description = description,
            Config = new Dictionary<string, string> { [RulesConfigKey] = "[]" }
        });
        response.ThrowOnError();

        logger.LogInformation("Created network ACL {AclName}", name);
    });

    public static Task<Result> DeleteAsync(
        string name,
        ILogger logger,
        IIncusClient incusClient
    ) => RunCatchingAsync(async () =>
    {
        logger.LogDebug("Deleting network ACL {AclName}", name);
        await GetAclAsync(name, incusClient);

        var response = await incusClient.DeleteNetworkAclAsync(ToIncusName(name));
        response.ThrowOnError();

        logger.LogInformation("Deleted network ACL {AclName}", name);
    });

    // Returns a warning when a deny rule overlaps a bridge network. The rule is still added.
    public static Task<Result<string?>> AddRuleAsync(
        string name,
        string action,
        string destination,
        string? protocol,
        string? port,
        int? index,
        ILogger logger,
        IIncusClient incusClient
    ) => RunCatchingAsync(async () =>
    {
        logger.LogDebug("Adding rule to network ACL {AclName}", name);
        var normalizedAction = ParseAction(action);
        var network = ParseDestination(destination);
        var normalizedProtocol = ParseProtocol(protocol, port);
        var normalizedPort = ParsePort(port);

        var acl = await GetAclAsync(name, incusClient);
        var rules = LoadRules(acl);

        var position = index ?? rules.Count + 1;
        if (position < 1 || position > rules.Count + 1)
            throw new InvalidNetworkAclRuleException($"index {position} is out of range, expected 1 to {rules.Count + 1}");

        string? warning = null;
        if (normalizedAction == DenyAction)
            warning = await FindOverlapWarningAsync(network, incusClient);

        rules.Insert(position - 1, new StoredRule(
            normalizedAction,
            destination.Trim(),
            normalizedProtocol,
            normalizedPort
        ));

        await SaveRulesAsync(acl, rules, incusClient);

        logger.LogInformation("Added rule at index {Index} to network ACL {AclName}", position, name);
        return warning;
    });

    public static Task<Result> RemoveRuleAsync(
        string name,
        int index,
        ILogger logger,
        IIncusClient incusClient
    ) => RunCatchingAsync(async () =>
    {
        logger.LogDebug("Removing rule {Index} from network ACL {AclName}", index, name);
        var acl = await GetAclAsync(name, incusClient);
        var rules = LoadRules(acl);

        if (index < 1 || index > rules.Count)
            throw new NoSuchNetworkAclRuleException(name, index);

        rules.RemoveAt(index - 1);

        await SaveRulesAsync(acl, rules, incusClient);

        logger.LogInformation("Removed rule {Index} from network ACL {AclName}", index, name);
    });

    internal static string ToIncusName(string name)
    {
        if (!NameValidator.IsValidNetworkAclName(name))
            throw new InvalidNetworkAclNameException(name);
        return IncusNamePrefix + name;
    }

    internal static async Task<NetworkAcl> GetAclAsync(string name, IIncusClient incusClient)
    {
        var response = await incusClient.GetNetworkAclAsync(ToIncusName(name));
        if (response.ErrorCode == 404)
            throw new NoSuchNetworkAclException(name);
        response.ThrowOnError();
        return response.Metadata;
    }

    private static async Task<NetworkAcl[]> GetManagedAclsAsync(IIncusClient incusClient)
    {
        var response = await incusClient.GetNetworkAclsAsync();
        response.ThrowOnError();
        return response.Metadata
            .Where(static a => a.Name.StartsWith(IncusNamePrefix, StringComparison.Ordinal))
            .ToArray();
    }

    // The ordered rule list is the source of truth. Incus ignores rule order, so the list is
    // compiled into drop rules and only the compiled rules are written to Incus egress.
    private static async Task SaveRulesAsync(NetworkAcl acl, List<StoredRule> rules, IIncusClient incusClient)
    {
        var compiled = NetworkAclCompiler.Compile(rules.Select(ToSpec).ToList());

        var config = new Dictionary<string, string>(acl.Config ?? new Dictionary<string, string>());
        config[RulesConfigKey] = JsonSerializer.Serialize(rules);

        var response = await incusClient.UpdateNetworkAclAsync(acl.Name, new NetworkAclPut
        {
            Description = acl.Description,
            Egress = compiled.Select(static drop => new NetworkAclRule
            {
                Action = IncusDropAction,
                State = "enabled",
                Destination = drop.Destination,
                Protocol = drop.Protocol,
                DestinationPort = drop.Port
            }).ToArray(),
            Ingress = acl.Ingress,
            Config = config
        });
        response.ThrowOnError();
    }

    private static List<StoredRule> LoadRules(NetworkAcl acl)
    {
        if (acl.Config is not null && acl.Config.TryGetValue(RulesConfigKey, out var json))
            return JsonSerializer.Deserialize<List<StoredRule>>(json) ?? new List<StoredRule>();

        // ACLs saved before the ordered list was stored only have their egress rules. Those are
        // converted once here, and the list is written on the next change.
        return (acl.Egress ?? []).Select(static rule => new StoredRule(
            rule.Action == IncusDropAction ? DenyAction : AllowAction,
            rule.Destination ?? "0.0.0.0/0",
            rule.Protocol,
            string.IsNullOrEmpty(rule.DestinationPort) ? null : rule.DestinationPort
        )).ToList();
    }

    private static NetworkAclRuleSpec ToSpec(StoredRule rule) => new(
        rule.Action == DenyAction,
        ParseDestination(rule.Destination),
        rule.Protocol,
        ParsePortRange(rule.Port));

    private static string[] ToUsedBy(string[]? usedBy) => (usedBy ?? []).Select(static entry =>
    {
        // Entries look like "/1.0/instances/testct?project=default". Instances show just the name;
        // other types keep "type/name", e.g. "profiles/default".
        var path = entry.Split('?')[0];
        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length < 2)
            return path;
        return segments[^2] == "instances" ? segments[^1] : $"{segments[^2]}/{segments[^1]}";
    }).ToArray();

    private static string ParseAction(string action)
    {
        if (action is not (AllowAction or DenyAction))
            throw new InvalidNetworkAclRuleException("action must be allow or deny");
        return action;
    }

    private static IPNetwork ParseDestination(string destination)
    {
        var text = destination.Trim();

        if (text.Contains('/'))
        {
            if (IPNetwork.TryParse(text, out var network))
                return network;
        }
        else if (IPAddress.TryParse(text, out var address))
        {
            var prefixLength = address.AddressFamily == AddressFamily.InterNetworkV6 ? 128 : 32;
            return new IPNetwork(address, prefixLength);
        }

        throw new InvalidNetworkAclRuleException($"'{destination}' is not a valid IP address or CIDR");
    }

    private static string? ParseProtocol(string? protocol, string? port)
    {
        if (protocol is null)
        {
            if (port is not null)
                throw new InvalidNetworkAclRuleException("--port requires --protocol tcp or udp");
            return null;
        }

        var text = protocol.Trim().ToLowerInvariant();
        if (text is not ("tcp" or "udp"))
            throw new InvalidNetworkAclRuleException("--protocol must be tcp or udp");
        return text;
    }

    private static string? ParsePort(string? port)
    {
        if (port is null)
            return null;

        var text = port.Trim();
        if (!PortPattern.IsMatch(text))
            throw new InvalidNetworkAclRuleException($"'{port}' is not a valid port or port range");

        var values = text.Split('-').Select(static p => int.TryParse(p, out var v) ? v : -1).ToArray();
        if (values.Any(static v => v is < 1 or > 65535))
            throw new InvalidNetworkAclRuleException($"port '{port}' must be between 1 and 65535");
        if (values.Length == 2 && values[0] > values[1])
            throw new InvalidNetworkAclRuleException($"port range '{port}' starts after it ends");

        return text;
    }

    // Accepts the text produced by ParsePort, which is already validated.
    private static PortRange? ParsePortRange(string? port)
    {
        if (port is null)
            return null;

        var parts = port.Split('-');
        var low = int.Parse(parts[0]);
        return new PortRange(low, parts.Length == 2 ? int.Parse(parts[1]) : low);
    }

    private static async Task<string?> FindOverlapWarningAsync(IPNetwork destination, IIncusClient incusClient)
    {
        var networks = await incusClient.GetNetworksAsync();
        networks.ThrowOnError();

        var overlaps = new List<string>();
        foreach (var network in networks.Metadata)
        {
            if (network.Type != BridgeNetworkType || network.Config is null)
                continue;

            foreach (var key in new[] { "ipv4.address", "ipv6.address" })
            {
                if (!network.Config.TryGetValue(key, out var value))
                    continue;

                value = value.Trim();
                if (value is "" or "none")
                    continue;
                if (!IPNetwork.TryParse(value, out var subnet))
                    continue;
                if (subnet.BaseAddress.AddressFamily != destination.BaseAddress.AddressFamily)
                    continue;

                if (subnet.Contains(destination.BaseAddress) || destination.Contains(subnet.BaseAddress))
                    overlaps.Add($"{network.Name} ({value})");
            }
        }

        if (overlaps.Count == 0)
            return null;

        return $"Destination overlaps bridge network(s) {string.Join(", ", overlaps)}. " +
               "The deny rule can block traffic to those networks.";
    }

    private sealed record StoredRule(
        [property: JsonPropertyName("action")] string Action,
        [property: JsonPropertyName("destination")] string Destination,
        [property: JsonPropertyName("protocol")] string? Protocol,
        [property: JsonPropertyName("port")] string? Port);
}
