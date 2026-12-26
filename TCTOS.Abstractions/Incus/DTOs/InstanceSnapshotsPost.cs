using System.Text.Json.Serialization;

namespace TCTOS.Abstractions.Incus.DTOs;

public sealed record InstanceSnapshotsPost
{
    [JsonPropertyName("name")] public required string Name { init; get; }

    [JsonPropertyName("stateful")] public bool? Stateful { init; get; }

    [JsonPropertyName("expires_at")] public DateTime? ExpiresAt { init; get; }
}
