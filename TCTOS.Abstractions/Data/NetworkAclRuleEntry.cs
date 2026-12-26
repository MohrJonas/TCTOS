using System.Text.Json.Serialization;

namespace TCTOS.Abstractions.Data;

public sealed record NetworkAclRuleEntry(
    [property: JsonPropertyName("index")] int Index,
    [property: JsonPropertyName("action")] string Action,
    [property: JsonPropertyName("destination")] string Destination,
    [property: JsonPropertyName("protocol")] string Protocol,
    [property: JsonPropertyName("port")] string? Port
);
