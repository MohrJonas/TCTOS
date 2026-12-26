using System.Text.Json.Serialization;

namespace TCTOS.Abstractions.Data.Messages;

public sealed record DeleteNetworkAclSocketMessage(
    [property: JsonPropertyName("aclName")] string AclName
) : SocketMessage(SocketMessageTypes.DeleteNetworkAcl);
