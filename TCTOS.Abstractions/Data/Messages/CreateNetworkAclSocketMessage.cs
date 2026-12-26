using System.Text.Json.Serialization;

namespace TCTOS.Abstractions.Data.Messages;

public sealed record CreateNetworkAclSocketMessage(
    [property: JsonPropertyName("aclName")] string AclName,
    [property: JsonPropertyName("description")] string? Description
) : SocketMessage(SocketMessageTypes.CreateNetworkAcl);
