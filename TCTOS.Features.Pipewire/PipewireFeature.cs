using Microsoft.Extensions.Logging;
using TCTOS.Abstractions.Incus.Devices;
using TCTOS.Common;
using TCTOS.Features.Abstractions;

namespace TCTOS.Features.Pipewire;

// ReSharper disable once UnusedType.Global
public sealed class PipewireFeature : IFeature
{
    private const string DeviceName = "pipewire";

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
                var pipewireSocketPath = Path.Combine(runtimeDir, "pipewire-0");
                featureContext.Logger.LogDebug("Checking pipewire socket {SocketPath}", pipewireSocketPath);
                if (!File.Exists(pipewireSocketPath))
                {
                    featureContext.Logger.LogDebug(
                        "Not applicable to {ContainerName}, pipewire socket {SocketPath} does not exist",
                        containerName, pipewireSocketPath);
                    return Task.FromResult(new DescribedValue<bool>(false,
                        $"Socket path \"{pipewireSocketPath}\" does not exist"));
                }

                return Task.FromResult(new DescribedValue<bool>(true, $"Socket path \"{pipewireSocketPath}\" exists"));
            }
            catch (Exception exception)
            {
                featureContext.Logger.LogError(exception, "Failed to check pipewire applicability for {ContainerName}",
                    containerName);
                return Task.FromException<DescribedValue<bool>>(exception);
            }
        });

    public Task<Result> Apply(string containerName, FeatureContext featureContext, StartupReason _) =>
        ResultStatics.RunCatchingAsync(async () =>
        {
            try
            {
                if (featureContext.ContainerEnvironmentVariables.ContainsKey("PIPEWIRE_REMOTE"))
                    throw new Exception("$PIPEWIRE_REMOTE is already set by another feature, cannot combine with pipewire");

                var runtimeDir = featureContext.EnvironmentVariableProvider.GetVariableValue("XDG_RUNTIME_DIR");
                var hostSocketPath = Path.Combine(runtimeDir, "pipewire-0");
                var containerSocketPath = "/run/host/pipewire-0";
                featureContext.Logger.LogTrace(
                    "Adding device {DeviceName} with host socket {HostSocketPath} to container {ContainerName}",
                    DeviceName, hostSocketPath, containerName);
                (await IncusHelper.AddDeviceAsync(featureContext.IncusClient, containerName, DeviceName, new IncusDiskDevice
                {
                    Source = hostSocketPath,
                    Path = containerSocketPath,
                    Shift = true
                })).ThrowIfFailed();
                featureContext.ContainerEnvironmentVariables.Add("PIPEWIRE_REMOTE", containerSocketPath);
                featureContext.Logger.LogInformation(
                    "Passed pipewire socket {HostSocketPath} through to container {ContainerName}",
                    hostSocketPath, containerName);
            }
            catch (Exception exception)
            {
                featureContext.Logger.LogError(exception,
                    "Failed to pass pipewire socket through to container {ContainerName}", containerName);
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
                    "Removed pipewire device {DeviceName} from container {ContainerName}", DeviceName, containerName);
            }
            catch (Exception exception)
            {
                featureContext.Logger.LogError(exception,
                    "Failed to remove pipewire device from container {ContainerName}", containerName);
                throw;
            }
        });
}
