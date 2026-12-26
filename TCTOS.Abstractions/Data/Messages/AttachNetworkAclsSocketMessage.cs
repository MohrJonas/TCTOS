using System.Text.Json.Serialization;

namespace TCTOS.Abstractions.Data.Messages;

public sealed record AttachNetworkAclsSocketMessage(
    [property: JsonPropertyName("containerName")] string ContainerName,
    [property: JsonPropertyName("aclNames")] string[] AclNames
) : SocketMessage(SocketMessageTypes.AttachNetworkAcls);
