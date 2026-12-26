using Microsoft.Extensions.Logging;
using TCTOS.Abstractions.Incus.Devices;
using TCTOS.Common;
using TCTOS.Features.Abstractions;

namespace TCTOS.Features.Gpu;

// ReSharper disable once UnusedType.Global
public sealed class GpuFeature : IFeature
{
    private const string DeviceName = "gpu";

    public Task<Result<DescribedValue<bool>>> IsApplicable(string containerName, FeatureContext featureContext) =>
        ResultStatics.RunCatchingAsync(() =>
        {
            try
            {
                if (!Directory.Exists("/dev/dri"))
                {
                    featureContext.Logger.LogDebug("Not applicable to {ContainerName}, /dev/dri does not exist",
                        containerName);
                    return Task.FromResult(new DescribedValue<bool>(false, "Directory /dev/dri does not exist"));
                }

                return Task.FromResult(new DescribedValue<bool>(true, "Directory /dev/dri exists"));
            }
            catch (Exception exception)
            {
                featureContext.Logger.LogError(exception, "Failed to check GPU applicability for {ContainerName}",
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
                    new IncusGpuDevice())).ThrowIfFailed();
                featureContext.Logger.LogInformation("Added GPU device {DeviceName} to container {ContainerName}",
                    DeviceName, containerName);
            }
            catch (Exception exception)
            {
                featureContext.Logger.LogError(exception, "Failed to add GPU device to container {ContainerName}",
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
                    "Removed GPU device {DeviceName} from container {ContainerName}", DeviceName, containerName);
            }
            catch (Exception exception)
            {
                featureContext.Logger.LogError(exception,
                    "Failed to remove GPU device from container {ContainerName}", containerName);
                throw;
            }
        });
}
