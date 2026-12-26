using System.Text.Json.Serialization;

namespace TCTOS.Abstractions.Incus.Devices;

public sealed record IncusUsbDevice : IIncusDevice
{
    [JsonPropertyName("vendorid")] public required string VendorId { init; get; }

    [JsonPropertyName("busnum")] public string? BusNum { init; get; }

    [JsonPropertyName("devnum")] public string? DevNum { init; get; }

    [JsonPropertyName("type")] public string Type => "usb";
}
