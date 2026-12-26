using System.Text.Json.Serialization;

namespace TCTOS.Abstractions.Incus.DTOs;

public sealed record NetworkAclRule
{
    [JsonPropertyName("action")] public string? Action { get; set; }

    [JsonPropertyName("state")] public string? State { get; set; }

    [JsonPropertyName("description")] public string? Description { get; set; }

    [JsonPropertyName("source")] public string? Source { get; set; }

    [JsonPropertyName("destination")] public string? Destination { get; set; }

    [JsonPropertyName("protocol")] public string? Protocol { get; set; }

    [JsonPropertyName("source_port")] public string? SourcePort { get; set; }

    [JsonPropertyName("destination_port")] public string? DestinationPort { get; set; }

    [JsonPropertyName("icmp_type")] public string? IcmpType { get; set; }

    [JsonPropertyName("icmp_code")] public string? IcmpCode { get; set; }
}
