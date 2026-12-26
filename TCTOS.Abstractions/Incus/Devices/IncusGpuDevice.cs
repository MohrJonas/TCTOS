using System.Text.Json.Serialization;

namespace TCTOS.Abstractions.Incus.Devices;

public sealed record IncusGpuDevice : IIncusDevice
{
    [JsonPropertyName("type")] public string Type => "gpu";
}
