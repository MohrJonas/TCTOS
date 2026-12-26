using System.Text.Json.Serialization;

namespace TCTOS.Abstractions.Incus.DTOs;

public sealed record InstanceState
{
    [JsonPropertyName("status")] public required string Status { init; get; }

    // Null for instances that are not running, since they have no network state.
    [JsonPropertyName("network")] public Dictionary<string, InstanceStateNetwork>? Network { init; get; }
}
