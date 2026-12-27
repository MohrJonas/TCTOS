using System.Globalization;
using Microsoft.Extensions.Logging;
using TCTOS.Abstractions.Incus.Devices;
using TCTOS.Common;
using TCTOS.Features.Abstractions;

namespace TCTOS.Features.YubiKey;

// ReSharper disable once UnusedType.Global
public sealed class YubiKeyFeature : IFeature
{
    private const string YubiKeyVendorId = "1050";
    private const string UsbDeviceName = "yubikey-usb";
    private const string FidoDeviceName = "yubikey-fido";
    private const string HidrawClassDirectory = "/sys/class/hidraw";
    private const string HidrawPrefix = "hidraw";

    // HID usage page 0xF1D0 (FIDO Alliance), the report descriptor of the FIDO interface starts with it.
    private static readonly byte[] FidoReportDescriptorPrefix = [0x06, 0xD0, 0xF1];

    private sealed record YubiKey(string HidrawPath, string UsbBusNum, string UsbDevNum);

    public Task<Result<DescribedValue<bool>>> IsApplicable(string containerName, FeatureContext featureContext) =>
        ResultStatics.RunCatchingAsync(() =>
        {
            try
            {
                var yubiKey = FindFirstYubiKey(featureContext.Logger);
                if (yubiKey is null)
                    featureContext.Logger.LogDebug("Not applicable to {ContainerName}, no YubiKey found on the host",
                        containerName);
                return Task.FromResult(yubiKey is null
                    ? new DescribedValue<bool>(false, "No YubiKey found on the host")
                    : new DescribedValue<bool>(true,
                        $"YubiKey found at {yubiKey.HidrawPath} (USB bus {yubiKey.UsbBusNum}, device {yubiKey.UsbDevNum})"));
            }
            catch (Exception exception)
            {
                featureContext.Logger.LogError(exception, "Failed to check YubiKey applicability for {ContainerName}",
                    containerName);
                throw;
            }
        });

    public Task<Result> Apply(string containerName, FeatureContext featureContext, StartupReason _) =>
        ResultStatics.RunCatchingAsync(async () =>
        {
            try
            {
                var yubiKey = FindFirstYubiKey(featureContext.Logger) ??
                              throw new InvalidOperationException("No YubiKey found on the host");

                featureContext.Logger.LogTrace("Adding device {DeviceName} to container {ContainerName}",
                    UsbDeviceName, containerName);
                (await IncusHelper.AddDeviceAsync(featureContext.IncusClient, containerName, UsbDeviceName,
                    new IncusUsbDevice
                    {
                        VendorId = YubiKeyVendorId,
                        BusNum = yubiKey.UsbBusNum,
                        DevNum = yubiKey.UsbDevNum
                    })).ThrowIfFailed();

                featureContext.Logger.LogTrace("Adding device {DeviceName} to container {ContainerName}",
                    FidoDeviceName, containerName);
                (await IncusHelper.AddDeviceAsync(featureContext.IncusClient, containerName, FidoDeviceName,
                    new IncusUnixCharDevice
                    {
                        Path = yubiKey.HidrawPath,
                        Source = yubiKey.HidrawPath,
                        Uid = featureContext.ContainerUid ??
                              throw new InvalidOperationException("Container uid is not set"),
                        Gid = featureContext.ContainerGid ??
                              throw new InvalidOperationException("Container gid is not set"),
                        Mode = "0660"
                    })).ThrowIfFailed();
                featureContext.Logger.LogInformation(
                    "Passed YubiKey {HidrawPath} (USB bus {UsbBusNum}, device {UsbDevNum}) through to container {ContainerName}",
                    yubiKey.HidrawPath, yubiKey.UsbBusNum, yubiKey.UsbDevNum, containerName);
            }
            catch (Exception exception)
            {
                featureContext.Logger.LogError(exception, "Failed to pass YubiKey through to container {ContainerName}",
                    containerName);
                throw;
            }
        });

    public Task<Result> Unapply(string containerName, FeatureContext featureContext, ShutdownReason _) =>
        ResultStatics.RunCatchingAsync(async () =>
        {
            try
            {
                featureContext.Logger.LogTrace("Removing device {DeviceName} from container {ContainerName}",
                    UsbDeviceName, containerName);
                (await IncusHelper.RemoveDeviceAsync(featureContext.IncusClient, containerName, UsbDeviceName))
                    .ThrowIfFailed();
                featureContext.Logger.LogTrace("Removing device {DeviceName} from container {ContainerName}",
                    FidoDeviceName, containerName);
                (await IncusHelper.RemoveDeviceAsync(featureContext.IncusClient, containerName, FidoDeviceName))
                    .ThrowIfFailed();
                featureContext.Logger.LogInformation("Removed YubiKey devices from container {ContainerName}",
                    containerName);
            }
            catch (Exception exception)
            {
                featureContext.Logger.LogError(exception, "Failed to remove YubiKey devices from container {ContainerName}",
                    containerName);
                throw;
            }
        });

    private static YubiKey? FindFirstYubiKey(ILogger logger)
    {
        if (!Directory.Exists(HidrawClassDirectory))
        {
            logger.LogDebug("Hidraw class directory {HidrawClassDirectory} does not exist", HidrawClassDirectory);
            return null;
        }

        // Every candidate is read so the number of YubiKeys on the host can be logged.
        var yubiKeys = HidrawNamesInNumericOrder()
            .Select(hidrawName => TryReadYubiKey(hidrawName, logger))
            .OfType<YubiKey>()
            .ToList();
        logger.LogDebug("Detected {YubiKeyCount} YubiKey(s) on the host", yubiKeys.Count);

        var yubiKey = yubiKeys.FirstOrDefault();
        if (yubiKey is not null)
        {
            logger.LogDebug("Selected YubiKey at {HidrawPath} (USB bus {UsbBusNum}, device {UsbDevNum})",
                yubiKey.HidrawPath, yubiKey.UsbBusNum, yubiKey.UsbDevNum);
        }

        return yubiKey;
    }

    private static IEnumerable<string> HidrawNamesInNumericOrder() =>
        Directory.GetFileSystemEntries(HidrawClassDirectory)
            .Select(Path.GetFileName)
            .OfType<string>()
            .Where(name => name.StartsWith(HidrawPrefix, StringComparison.Ordinal))
            .Select(name => (Name: name,
                Index: int.TryParse(name.AsSpan(HidrawPrefix.Length), NumberStyles.None,
                    CultureInfo.InvariantCulture, out var index)
                    ? index
                    : -1))
            .Where(candidate => candidate.Index >= 0)
            .OrderBy(candidate => candidate.Index)
            .Select(candidate => candidate.Name);

    private static YubiKey? TryReadYubiKey(string hidrawName, ILogger logger)
    {
        var hidrawDirectory = ResolveSymbolicLink(Path.Combine(HidrawClassDirectory, hidrawName), HidrawClassDirectory);
        var hidrawDevicePath = hidrawDirectory is null
            ? null
            : ResolveSymbolicLink(Path.Combine(hidrawDirectory, "device"), hidrawDirectory);
        if (hidrawDevicePath is null)
        {
            logger.LogTrace("Skipping {HidrawName}, its sysfs links do not resolve", hidrawName);
            return null;
        }

        var hidrawDevice = new DirectoryInfo(hidrawDevicePath);
        var reportDescriptor = TryReadBytes(Path.Combine(hidrawDevice.FullName, "report_descriptor"), logger);
        if (reportDescriptor is null
            || !reportDescriptor.Take(FidoReportDescriptorPrefix.Length).SequenceEqual(FidoReportDescriptorPrefix))
        {
            logger.LogTrace("Skipping {HidrawName}, it is not a FIDO interface or its report descriptor is unreadable",
                hidrawName);
            return null;
        }

        var usbDevice = FindUsbDeviceDirectory(hidrawDevice);
        if (usbDevice is null)
        {
            logger.LogTrace("Skipping {HidrawName}, no USB device found above it", hidrawName);
            return null;
        }

        var vendorId = ReadTrimmedText(Path.Combine(usbDevice.FullName, "idVendor"), logger);
        if (vendorId != YubiKeyVendorId)
        {
            logger.LogTrace("Skipping {HidrawName}, USB vendor {VendorId} is not YubiKey", hidrawName, vendorId);
            return null;
        }

        var busNum = ReadTrimmedText(Path.Combine(usbDevice.FullName, "busnum"), logger);
        var devNum = ReadTrimmedText(Path.Combine(usbDevice.FullName, "devnum"), logger);
        if (busNum is null || devNum is null)
        {
            logger.LogWarning("Skipping {HidrawName}, USB bus or device number is unreadable", hidrawName);
            return null;
        }

        return new YubiKey($"/dev/{hidrawName}", busNum, devNum);
    }

    // The FIDO hidraw node sits below the USB interface, which sits below the USB device carrying idVendor.
    private static DirectoryInfo? FindUsbDeviceDirectory(DirectoryInfo hidrawDevice)
    {
        for (var directory = hidrawDevice.Parent; directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "idVendor")))
            {
                return directory;
            }
        }

        return null;
    }

    // sysfs links are relative to the physical directory holding them, not to the path they were reached through.
    private static string? ResolveSymbolicLink(string linkPath, string linkDirectory)
    {
        var target = new FileInfo(linkPath).LinkTarget;
        return target is null ? null : Path.GetFullPath(Path.Combine(linkDirectory, target));
    }

    // sysfs attribute files report a length of 0, so read to the end of the stream instead of trusting the length.
    private static byte[]? TryReadBytes(string path, ILogger logger)
    {
        try
        {
            using var stream = File.OpenRead(path);
            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            return buffer.ToArray();
        }
        catch (IOException exception)
        {
            logger.LogWarning(exception, "Failed to read sysfs attribute {SysfsPath}", path);
            return null;
        }
        catch (UnauthorizedAccessException exception)
        {
            logger.LogWarning(exception, "Not allowed to read sysfs attribute {SysfsPath}", path);
            return null;
        }
    }

    private static string? ReadTrimmedText(string path, ILogger logger)
    {
        var bytes = TryReadBytes(path, logger);
        return bytes is null ? null : System.Text.Encoding.ASCII.GetString(bytes).Trim();
    }
}
