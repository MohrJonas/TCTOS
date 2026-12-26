using System.Text.Json.Serialization;
using TCTOS.Features.Abstractions;

namespace TCTOS.Abstractions.Data.Messages;

public sealed record StopContainerSocketMessage() : SocketMessage(SocketMessageTypes.StopContainer)
{
    [JsonPropertyName("containerName")]
    public required string ContainerName { init; get; }

    [JsonPropertyName("shutdownReason")]
    [JsonConverter(typeof(JsonStringEnumConverter<ShutdownReason>))]
    public required ShutdownReason ShutdownReason { init; get; }
}