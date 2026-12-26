using System.Text.Json;
using System.Text.Json.Serialization;

namespace TCTOS.Abstractions.Incus.DTOs;

public sealed record IncusOperation
{
    [JsonPropertyName("status")] public string? Status { init; get; }

    [JsonPropertyName("status_code")] public int? StatusCode { init; get; }

    [JsonPropertyName("err")] public string? Err { init; get; }

    // Kept as raw JSON: operation metadata has different shapes per operation type, and a typed
    // object here would break deserialization of unrelated operations.
    [JsonPropertyName("metadata")] public JsonElement? Metadata { init; get; }

    [JsonIgnore]
    public int? ExitCode => Metadata is { ValueKind: JsonValueKind.Object } metadata
                            && metadata.TryGetProperty("return", out var value)
                            && value.ValueKind == JsonValueKind.Number
        ? value.GetInt32()
        : null;

    // Only present when the exec was started with record-output.
    [JsonIgnore] public string? StdoutPath => GetOutputPath("1");
    [JsonIgnore] public string? StderrPath => GetOutputPath("2");

    private string? GetOutputPath(string fileDescriptor)
        => Metadata is { ValueKind: JsonValueKind.Object } metadata
           && metadata.TryGetProperty("output", out var output)
           && output.ValueKind == JsonValueKind.Object
           && output.TryGetProperty(fileDescriptor, out var value)
           && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
