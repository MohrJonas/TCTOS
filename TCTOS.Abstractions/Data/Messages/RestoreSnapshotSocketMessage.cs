using System.Text.Json.Serialization;

namespace TCTOS.Abstractions.Data.Messages;

public sealed record RestoreSnapshotSocketMessage(
    [property: JsonPropertyName("containerName")] string ContainerName,
    [property: JsonPropertyName("snapshotName")] string SnapshotName
) : SocketMessage(SocketMessageTypes.RestoreSnapshot);
