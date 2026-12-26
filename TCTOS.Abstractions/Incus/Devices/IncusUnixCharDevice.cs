using System.Text.Json.Serialization;

namespace TCTOS.Abstractions.Incus.Devices;

public sealed record IncusUnixCharDevice : IIncusDevice
{
    [JsonPropertyName("path")] public required string Path { init; get; }

    [JsonPropertyName("source")] public string? Source { init; get; }

    [JsonPropertyName("type")] public string Type => "unix-char";
}
