using System.Text.Json.Serialization;

namespace TCTOS.Abstractions.Data.Messages;

public sealed record ListExportedBinariesSocketMessage(
    [property: JsonPropertyName("containerName")] string ContainerName)
    : SocketMessage(SocketMessageTypes.ListExportedBinaries)
{
}