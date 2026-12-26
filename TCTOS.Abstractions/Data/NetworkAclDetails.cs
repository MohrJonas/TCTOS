using System.Text.Json.Serialization;

namespace TCTOS.Abstractions.Data;

public sealed record NetworkAclDetails(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("description")] string? Description,
    [property: JsonPropertyName("usedBy")] string[] UsedBy,
    [property: JsonPropertyName("rules")] NetworkAclRuleEntry[] Rules
);
