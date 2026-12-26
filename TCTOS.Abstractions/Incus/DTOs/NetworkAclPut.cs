using System.Text.Json.Serialization;

namespace TCTOS.Abstractions.Incus.DTOs;

public sealed record NetworkAclPut
{
    [JsonPropertyName("description")] public string? Description { get; set; }

    [JsonPropertyName("egress")] public NetworkAclRule[]? Egress { get; set; }

    [JsonPropertyName("ingress")] public NetworkAclRule[]? Ingress { get; set; }

    [JsonPropertyName("config")] public Dictionary<string, string>? Config { get; set; }
}
