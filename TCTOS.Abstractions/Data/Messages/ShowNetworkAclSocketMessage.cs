using System.Text.Json.Serialization;

namespace TCTOS.Abstractions.Data.Messages;

public sealed record ShowNetworkAclSocketMessage(
    [property: JsonPropertyName("aclName")] string AclName
) : SocketMessage(SocketMessageTypes.ShowNetworkAcl);
