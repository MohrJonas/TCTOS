using Microsoft.Extensions.Logging;
using TCTOS.Abstractions.Incus.Devices;
using TCTOS.Common;
using TCTOS.Features.Abstractions;

namespace TCTOS.Features.Pulseaudio;

// ReSharper disable once UnusedType.Global
public sealed class PulseaudioFeature : IFeature
{
    private const string DeviceName = "pulse";

    public Task<Result<DescribedValue<bool>>> IsApplicable(string containerName, FeatureContext featureContext) =>
        ResultStatics.RunCatchingAsync(() =>
        {
            try
            {
                if (!featureContext.EnvironmentVariableProvider.HasVariable("XDG_RUNTIME_DIR"))
                {
                    featureContext.Logger.LogDebug("Not applicable to {ContainerName}, XDG_RUNTIME_DIR is not set",
                        containerName);
                    return Task.FromResult(new DescribedValue<bool>(false, "$XDG_RUNTIME_DIR is not set"));
                }

                var runtimeDir = featureContext.EnvironmentVariableProvider.GetVariableValue("XDG_RUNTIME_DIR");
                var pulseSocketPath = Path.Combine(runtimeDir, "pulse", "native");
                featureContext.Logger.LogDebug("Checking pulse socket {SocketPath}", pulseSocketPath);
                if (!File.Exists(pulseSocketPath))
                {
                    featureContext.Logger.LogDebug(
                        "Not applicable to {ContainerName}, pulse socket {SocketPath} does not exist",
                        containerName, pulseSocketPath);
                    return Task.FromResult(new DescribedValue<bool>(false,
                        $"Socket path \"{pulseSocketPath}\" does not exist"));
                }

                return Task.FromResult(new DescribedValue<bool>(true, $"Socket path \"{pulseSocketPath}\" exists"));
            }
            catch (Exception exception)
            {
                featureContext.Logger.LogError(exception, "Failed to check pulse applicability for {ContainerName}",
                    containerName);
                return Task.FromException<DescribedValue<bool>>(exception);
            }
        });

    public Task<Result> Apply(string containerName, FeatureContext featureContext, StartupReason _) =>
        ResultStatics.RunCatchingAsync(async () =>
        {
            try
            {
                if (featureContext.ContainerEnvironmentVariables.ContainsKey("PULSE_SERVER"))
                    throw new Exception("$PULSE_SERVER is already set by another feature, cannot combine with pulse");

                var runtimeDir = featureContext.EnvironmentVariableProvider.GetVariableValue("XDG_RUNTIME_DIR");
                var hostSocketPath = Path.Combine(runtimeDir, "pulse", "native");
                var containerSocketPath = "/run/host/pulse/native";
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
                featureContext.ContainerEnvironmentVariables.Add("PULSE_SERVER", $"unix:{containerSocketPath}");
                featureContext.Logger.LogInformation(
                    "Passed pulse socket {HostSocketPath} through to container {ContainerName}",
                    hostSocketPath, containerName);
            }
            catch (Exception exception)
            {
                featureContext.Logger.LogError(exception,
                    "Failed to pass pulse socket through to container {ContainerName}", containerName);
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
                    "Removed pulse device {DeviceName} from container {ContainerName}", DeviceName, containerName);
            }
            catch (Exception exception)
            {
                featureContext.Logger.LogError(exception,
                    "Failed to remove pulse device from container {ContainerName}", containerName);
                throw;
            }
        });
}
