using Microsoft.Extensions.Logging;
using TCTOS.Abstractions.Incus.Devices;
using TCTOS.Common;
using TCTOS.Features.Abstractions;

namespace TCTOS.Features.KVM;

// ReSharper disable once UnusedType.Global
public sealed class KvmFeature : IFeature
{
    private const string DeviceName = "kvm";
    private const string DevicePath = "/dev/kvm";

    public Task<Result<DescribedValue<bool>>> IsApplicable(string containerName, FeatureContext featureContext) =>
        ResultStatics.RunCatchingAsync(() =>
        {
            try
            {
                if (!File.Exists(DevicePath))
                {
                    featureContext.Logger.LogDebug("Not applicable to {ContainerName}, {DevicePath} does not exist",
                        containerName, DevicePath);
                    return Task.FromResult(new DescribedValue<bool>(false, $"Device {DevicePath} does not exist"));
                }

                return Task.FromResult(new DescribedValue<bool>(true, $"Device {DevicePath} exists"));
            }
            catch (Exception exception)
            {
                featureContext.Logger.LogError(exception, "Failed to check KVM applicability for {ContainerName}",
                    containerName);
                return Task.FromException<DescribedValue<bool>>(exception);
            }
        });

    public Task<Result> Apply(string containerName, FeatureContext featureContext, StartupReason _) =>
        ResultStatics.RunCatchingAsync(async () =>
        {
            try
            {
                featureContext.Logger.LogTrace("Adding device {DeviceName} to container {ContainerName}",
                    DeviceName, containerName);
                (await IncusHelper.AddDeviceAsync(featureContext.IncusClient, containerName, DeviceName,
                    new IncusUnixCharDevice
                    {
                        Path = DevicePath,
                        Source = DevicePath,
                        Uid = featureContext.ContainerUid ??
                              throw new InvalidOperationException("Container uid is not set"),
                        Gid = featureContext.ContainerGid ??
                              throw new InvalidOperationException("Container gid is not set"),
                        Mode = "0660"
                    })).ThrowIfFailed();
                featureContext.Logger.LogInformation("Added KVM device {DeviceName} to container {ContainerName}",
                    DeviceName, containerName);
            }
            catch (Exception exception)
            {
                featureContext.Logger.LogError(exception, "Failed to add KVM device to container {ContainerName}",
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
                    DeviceName, containerName);
                (await IncusHelper.RemoveDeviceAsync(featureContext.IncusClient, containerName, DeviceName))
                    .ThrowIfFailed();
                featureContext.Logger.LogInformation(
                    "Removed KVM device {DeviceName} from container {ContainerName}", DeviceName, containerName);
            }
            catch (Exception exception)
            {
                featureContext.Logger.LogError(exception,
                    "Failed to remove KVM device from container {ContainerName}", containerName);
                throw;
            }
        });
}
