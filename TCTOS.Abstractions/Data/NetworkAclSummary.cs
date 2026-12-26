using System.Text.Json.Serialization;

namespace TCTOS.Abstractions.Data;

public sealed record NetworkAclSummary(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("ruleCount")] int RuleCount,
    [property: JsonPropertyName("usedBy")] string[] UsedBy
);
