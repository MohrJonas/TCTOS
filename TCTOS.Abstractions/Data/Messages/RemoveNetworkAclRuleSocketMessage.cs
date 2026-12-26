using System.Text.Json.Serialization;

namespace TCTOS.Abstractions.Data.Messages;

public sealed record RemoveNetworkAclRuleSocketMessage(
    [property: JsonPropertyName("aclName")] string AclName,
    [property: JsonPropertyName("index")] int Index
) : SocketMessage(SocketMessageTypes.RemoveNetworkAclRule);
