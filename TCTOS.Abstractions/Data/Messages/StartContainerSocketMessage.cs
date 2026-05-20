using System.Text.Json.Serialization;

namespace TCTOS.Abstractions.Data.Messages;

public sealed record StartContainerSocketMessage() : SocketMessage(SocketMessageTypes.StartContainer)
{
    [JsonPropertyName("containerName")] public required string ContainerName { init; get; }

    [JsonPropertyName("uid")] public required uint Uid { init; get; }

    [JsonPropertyName("gid")] public required uint Gid { init; get; }
    
    [JsonPropertyName("env")] public required IDictionary<string, string> Environment { init; get; }
}