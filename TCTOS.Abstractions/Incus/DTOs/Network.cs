using System.Text.Json.Serialization;

namespace TCTOS.Abstractions.Incus.DTOs;

public sealed record Network
{
    [JsonPropertyName("name")] public required string Name { init; get; }

    [JsonPropertyName("type")] public string? Type { init; get; }

    [JsonPropertyName("config")] public Dictionary<string, string>? Config { init; get; }
}
