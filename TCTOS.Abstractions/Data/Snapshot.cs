using System.Text.Json.Serialization;

namespace TCTOS.Abstractions.Data;

public sealed record Snapshot(
    [property: JsonPropertyName("snapshotName")] string SnapshotName,
    [property: JsonPropertyName("createdAt")] DateTime? CreatedAt,
    [property: JsonPropertyName("stateful")] bool Stateful,
    [property: JsonPropertyName("size")] long? Size,
    [property: JsonPropertyName("expiresAt")] DateTime? ExpiresAt
);
