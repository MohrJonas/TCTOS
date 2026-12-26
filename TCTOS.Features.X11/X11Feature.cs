using Microsoft.Extensions.Logging;
using TCTOS.Abstractions.Incus.Devices;
using TCTOS.Common;
using TCTOS.Features.Abstractions;

namespace TCTOS.Features.X11;

// ReSharper disable once UnusedType.Global
public sealed class X11Feature : IFeature
{
    private const string DeviceName = "x11";

    private static string GetUnitName(string containerName) => $"tctos-x11-{containerName}";

    public Task<Result<DescribedValue<bool>>> IsApplicable(string containerName, FeatureContext featureContext) =>
        ResultStatics.RunCatchingAsync(async () =>
        {
            try
            {
                featureContext.Logger.LogTrace("Checking xwayland-satellite version");
                var versionResult = await featureContext.CommandRunner.RunCommand("xwayland-satellite", ["-version"]);
                if (versionResult.HasFailed)
                {
                    featureContext.Logger.LogWarning("xwayland-satellite failed to start for {ContainerName}",
                        containerName);
                    return new DescribedValue<bool>(false, $"\"xwayland-satellite\" failed to start");
                }

                var commandOutput = versionResult.GetOrThrow();
                if (commandOutput.ExitCode != 0)
                {
                    featureContext.Logger.LogWarning(
                        "xwayland-satellite -version exited with code {ExitCode} for {ContainerName}",
                        commandOutput.ExitCode, containerName);
                    return new DescribedValue<bool>(false,
                        $"\"xwayland-satellite -version\" exited with code {commandOutput.ExitCode}");
                }

                var version = commandOutput.Stdout?.Trim();
                featureContext.Logger.LogDebug("Detected xwayland-satellite version {Version}", version);
                return new DescribedValue<bool>(true,
                    $"xwayland-satellite version {version} seems to work correctly");
            }
            catch (Exception exception)
            {
                featureContext.Logger.LogError(exception, "Failed to check X11 applicability for {ContainerName}",
                    containerName);
                throw;
            }
        });

    public Task<Result> Apply(string containerName, FeatureContext featureContext, StartupReason _) =>
        ResultStatics.RunCatchingAsync(async () =>
        {
            try
            {
                if (featureContext.ContainerEnvironmentVariables.ContainsKey("DISPLAY"))
                    throw new Exception("$DISPLAY is already set by another feature, cannot combine with x11");

                var unitName = GetUnitName(containerName);
                var path = featureContext.EnvironmentVariableProvider.GetVariableValue("PATH");
                var displayId = Random.Shared.Next(0, short.MaxValue);
                featureContext.Logger.LogDebug("Using display id {DisplayId} and unit {UnitName} for container {ContainerName}",
                    displayId, unitName, containerName);

                featureContext.Logger.LogTrace("Clearing failed unit {UnitName}", unitName);
                await featureContext.CommandRunner.RunCommand("systemctl",
                    ["--machine", "1000@", "--user", "reset-failed", unitName]);

                featureContext.Logger.LogTrace("Starting unit {UnitName} on display {DisplayId}", unitName, displayId);
                var startResult = (await featureContext.CommandRunner.RunCommand("systemd-run",
                [
                    "--user",
                    "--machine", "1000@",
                    "--unit", unitName,
                    "-p", $"ExecSearchPath={path}",
                    "--setenv", $"PATH={path}",
                    "xwayland-satellite",
                    $":{displayId}",
                    "-ac",
                    "-nolisten", "tcp",
                    "-extension", "MIT-SHM",
                    "+extension", "SECURITY"
                ])).GetOrThrow();
                if (startResult.ExitCode != 0)
                    throw new Exception($"Failed to start {unitName}: {startResult.Stderr}");
                featureContext.Logger.LogInformation("Started unit {UnitName} on display {DisplayId}", unitName,
                    displayId);

                await Task.Delay(500);
                var socketPath = $"/tmp/.X11-unix/X{displayId}";
                featureContext.Logger.LogTrace("Adding device {DeviceName} with socket {SocketPath} to container {ContainerName}",
                    DeviceName, socketPath, containerName);
                (await IncusHelper.AddDeviceAsync(featureContext.IncusClient, containerName, DeviceName, new IncusDiskDevice
                {
                    Path = socketPath,
                    Source = socketPath,
                    Shift = true
                })).ThrowIfFailed();
                featureContext.ContainerEnvironmentVariables.Add("DISPLAY", $":{displayId}");
                featureContext.Logger.LogInformation("Passed X11 display {DisplayId} through to container {ContainerName}",
                    displayId, containerName);
            }
            catch (Exception exception)
            {
                featureContext.Logger.LogError(exception, "Failed to apply X11 to container {ContainerName}",
                    containerName);
                throw;
            }
        });

    public Task<Result> Unapply(string containerName, FeatureContext featureContext, ShutdownReason shutdownReason) =>
        ResultStatics.RunCatchingAsync(async () =>
        {
            try
            {
                var unitName = GetUnitName(containerName);
                // systemd refuses new transient-unit jobs while shutting down, and the satellite exits together
                // with the user manager anyway, so only the device has to be removed in that case.
                if (shutdownReason == ShutdownReason.HostShutdown)
                {
                    featureContext.Logger.LogWarning(
                        "System is shutting down, leaving unit {UnitName} to stop with the user session", unitName);
                }
                else
                {
                    featureContext.Logger.LogTrace("Stopping unit {UnitName}", unitName);
                    var stopResult = (await featureContext.CommandRunner.RunCommand("systemctl",
                        ["--machine", "1000@", "--user", "stop", unitName])).GetOrThrow();
                    // Exit code 5 means the unit is not loaded, i.e. the satellite is already gone.
                    if (stopResult.ExitCode is not (0 or 5))
                        throw new Exception($"Failed to stop {unitName}: {stopResult.Stderr}");
                    if (stopResult.ExitCode == 5)
                        featureContext.Logger.LogWarning("Unit {UnitName} is not loaded, the satellite was already gone",
                            unitName);
                    else
                        featureContext.Logger.LogInformation("Stopped unit {UnitName}", unitName);

                    featureContext.Logger.LogTrace("Clearing failed unit {UnitName}", unitName);
                    await featureContext.CommandRunner.RunCommand("systemctl",
                        ["--machine", "1000@", "--user", "reset-failed", unitName]);
                }

                featureContext.Logger.LogTrace("Removing device {DeviceName} from container {ContainerName}",
                    DeviceName, containerName);
                (await IncusHelper.RemoveDeviceAsync(featureContext.IncusClient, containerName, DeviceName))
                    .ThrowIfFailed();
                featureContext.Logger.LogInformation("Removed X11 display from container {ContainerName}",
                    containerName);
            }
            catch (Exception exception)
            {
                featureContext.Logger.LogError(exception, "Failed to unapply X11 from container {ContainerName}",
                    containerName);
                throw;
            }
        });
}