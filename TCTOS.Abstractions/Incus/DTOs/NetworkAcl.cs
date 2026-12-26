using System.Text.Json.Serialization;

namespace TCTOS.Abstractions.Incus.DTOs;

public sealed record NetworkAcl
{
    [JsonPropertyName("name")] public required string Name { init; get; }

    [JsonPropertyName("description")] public string? Description { init; get; }

    [JsonPropertyName("egress")] public NetworkAclRule[]? Egress { init; get; }

    [JsonPropertyName("ingress")] public NetworkAclRule[]? Ingress { init; get; }

    [JsonPropertyName("used_by")] public string[]? UsedBy { init; get; }

    [JsonPropertyName("config")] public Dictionary<string, string>? Config { init; get; }
}
