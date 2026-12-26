using System.Text.Json.Serialization;

namespace TCTOS.Abstractions.Data.Messages;

public sealed record ExportBinarySocketMessage() : SocketMessage(SocketMessageTypes.ExportBinary)
{
    [JsonPropertyName("containerName")]
    public required string ContainerName { init; get; }

    [JsonPropertyName("binaryPath")]
    public required string BinaryPath { init; get; }
}