using System.Text.Json.Serialization;

namespace TCTOS.Abstractions.Data.Messages;

public sealed record CreateSnapshotSocketMessage() : SocketMessage(SocketMessageTypes.CreateSnapshot)
{
    [JsonPropertyName("containerName")]
    public required string ContainerName { init; get; }

    [JsonPropertyName("snapshotName")]
    public string? SnapshotName { init; get; }
}
