using System.Text.Json.Serialization;

namespace TCTOS.Abstractions.Incus.DTOs;

public sealed record InstanceStateAddress
{
    [JsonPropertyName("family")] public required string Family { init; get; }

    [JsonPropertyName("address")] public required string Address { init; get; }

    [JsonPropertyName("netmask")] public required string Netmask { init; get; }

    [JsonPropertyName("scope")] public required string Scope { init; get; }
}
