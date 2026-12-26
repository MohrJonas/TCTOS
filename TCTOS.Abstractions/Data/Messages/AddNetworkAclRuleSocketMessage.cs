using System.Text.Json.Serialization;

namespace TCTOS.Abstractions.Data.Messages;

public sealed record AddNetworkAclRuleSocketMessage(
    [property: JsonPropertyName("aclName")] string AclName,
    [property: JsonPropertyName("action")] string Action,
    [property: JsonPropertyName("destination")] string Destination,
    [property: JsonPropertyName("protocol")] string? Protocol,
    [property: JsonPropertyName("port")] string? Port,
    [property: JsonPropertyName("index")] int? Index
) : SocketMessage(SocketMessageTypes.AddNetworkAclRule);
