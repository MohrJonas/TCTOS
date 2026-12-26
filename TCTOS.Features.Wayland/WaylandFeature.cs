using Microsoft.Extensions.Logging;
using TCTOS.Abstractions.Incus.Devices;
using TCTOS.Common;
using TCTOS.Features.Abstractions;

namespace TCTOS.Features.Wayland;

// ReSharper disable once UnusedType.Global
public sealed class WaylandFeature : IFeature
{
    private const string DeviceName = "wayland";

    public Task<Result<DescribedValue<bool>>> IsApplicable(string containerName, FeatureContext featureContext) =>
        ResultStatics.RunCatchingAsync(async () =>
        {
            try
            {
                if (!featureContext.EnvironmentVariableProvider.HasVariable("XDG_RUNTIME_DIR"))
                {
                    featureContext.Logger.LogDebug("Not applicable to {ContainerName}, XDG_RUNTIME_DIR is not set",
                        containerName);
                    return new DescribedValue<bool>(false, "$XDG_RUNTIME_DIR is not set");
                }

                if (!featureContext.EnvironmentVariableProvider.HasVariable("WAYLAND_DISPLAY"))
                {
                    featureContext.Logger.LogDebug("Not applicable to {ContainerName}, WAYLAND_DISPLAY is not set",
                        containerName);
                    return new DescribedValue<bool>(false, "$WAYLAND_DISPLAY is not set");
                }

                var runtimeDir = featureContext.EnvironmentVariableProvider.GetVariableValue("XDG_RUNTIME_DIR");
                var socketName = featureContext.EnvironmentVariableProvider.GetVariableValue($"WAYLAND_DISPLAY");
                var socketPath = Path.Combine(runtimeDir, socketName);
                featureContext.Logger.LogDebug("Checking wayland socket {SocketPath}", socketPath);
                if (!File.Exists(socketPath))
                {
                    featureContext.Logger.LogDebug(
                        "Not applicable to {ContainerName}, wayland socket {SocketPath} does not exist",
                        containerName, socketPath);
                    return new DescribedValue<bool>(false, $"Socket path \"{socketPath}\" does not exist");
                }

                return new DescribedValue<bool>(true, $"Socket path \"{socketPath}\" exists");
            }
            catch (Exception exception)
            {
                featureContext.Logger.LogError(exception, "Failed to check wayland applicability for {ContainerName}",
                    containerName);
                throw;
            }
        });

    public Task<Result> Apply(string containerName, FeatureContext featureContext, StartupReason _) =>
        ResultStatics.RunCatchingAsync(async () =>
        {
            try
            {
                if (featureContext.ContainerEnvironmentVariables.ContainsKey("WAYLAND_DISPLAY"))
                    throw new Exception("$WAYLAND_DISPLAY is already set by another feature, cannot combine with wayland");

                var runtimeDir = featureContext.EnvironmentVariableProvider.GetVariableValue("XDG_RUNTIME_DIR");
                var socketName = featureContext.EnvironmentVariableProvider.GetVariableValue($"WAYLAND_DISPLAY");
                var hostSocketPath = Path.Combine(runtimeDir, socketName);
                // An absolute WAYLAND_DISPLAY is used as-is by libwayland, so no XDG_RUNTIME_DIR is needed in the container.
                var containerSocketPath = $"/run/host/{socketName}";
                featureContext.Logger.LogTrace(
                    "Adding device {DeviceName} with host socket {HostSocketPath} to container {ContainerName}",
                    DeviceName, hostSocketPath, containerName);
                (await IncusHelper.AddDeviceAsync(featureContext.IncusClient, containerName, DeviceName,
                    new IncusDiskDevice
                    {
                        Path = containerSocketPath,
                        Source = hostSocketPath,
                        Shift = true
                    })).ThrowIfFailed();
                featureContext.ContainerEnvironmentVariables.Add("WAYLAND_DISPLAY", containerSocketPath);
                featureContext.Logger.LogInformation(
                    "Passed wayland socket {HostSocketPath} through to container {ContainerName}",
                    hostSocketPath, containerName);
            }
            catch (Exception exception)
            {
                featureContext.Logger.LogError(exception,
                    "Failed to pass wayland socket through to container {ContainerName}", containerName);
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
                    "Removed wayland device {DeviceName} from container {ContainerName}", DeviceName, containerName);
            }
            catch (Exception exception)
            {
                featureContext.Logger.LogError(exception,
                    "Failed to remove wayland device from container {ContainerName}", containerName);
                throw;
            }
        });
}
