using System.Text.Json.Serialization;

namespace TCTOS.Abstractions.Incus.DTOs;

public sealed record InstanceStateNetwork
{
    [JsonPropertyName("addresses")] public InstanceStateAddress[]? Addresses { init; get; }

    [JsonPropertyName("state")] public string? State { init; get; }
}
