using System.Text.Json.Serialization;

namespace TCTOS.Abstractions.Incus.DTOs;

public sealed record InstanceSnapshot
{
    [JsonPropertyName("architecture")] public string? Architecture { init; get; }

    [JsonPropertyName("config")] public Dictionary<string, object>? Config { init; get; }

    [JsonPropertyName("created_at")] public DateTime? CreatedAt { init; get; }

    [JsonPropertyName("description")] public string? Description { init; get; }

    [JsonPropertyName("devices")] public Dictionary<string, object>? Devices { init; get; }

    [JsonPropertyName("ephemeral")] public bool? Ephemeral { init; get; }

    [JsonPropertyName("expanded_config")] public Dictionary<string, object>? ExpandedConfig { init; get; }

    [JsonPropertyName("expanded_devices")] public Dictionary<string, object>? ExpandedDevices { init; get; }

    [JsonPropertyName("expires_at")] public DateTime? ExpiresAt { init; get; }

    [JsonPropertyName("last_used_at")] public DateTime? LastUsedAt { init; get; }

    // Short snapshot name without the container prefix, e.g. "snap0".
    [JsonPropertyName("name")] public required string Name { init; get; }

    [JsonPropertyName("profiles")] public string[]? Profiles { init; get; }

    // Disk usage in bytes. Only reported when the server supports the snapshot_disk_usage extension.
    [JsonPropertyName("size")] public long? Size { init; get; }

    [JsonPropertyName("stateful")] public bool? Stateful { init; get; }
}
