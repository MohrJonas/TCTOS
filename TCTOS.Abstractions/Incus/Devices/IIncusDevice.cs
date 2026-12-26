using System.Text.Json.Serialization;

namespace TCTOS.Abstractions.Incus.Devices;

[JsonDerivedType(typeof(IncusDiskDevice))]
[JsonDerivedType(typeof(IncusNicDevice))]
[JsonDerivedType(typeof(IncusGpuDevice))]
[JsonDerivedType(typeof(IncusUsbDevice))]
[JsonDerivedType(typeof(IncusUnixCharDevice))]
public interface IIncusDevice
{
    public string Type { get; }
}