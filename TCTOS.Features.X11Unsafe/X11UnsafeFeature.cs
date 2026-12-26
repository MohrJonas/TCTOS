using System.Text.RegularExpressions;
using TCTOS.Abstractions.Incus.Devices;
using TCTOS.Common;
using TCTOS.Features.Abstractions;

namespace TCTOS.Features.X11Unsafe;

// ReSharper disable once UnusedType.Global
public sealed class X11UnsafeFeature : IFeature
{
    private const string DeviceName = "x11-unsafe";
    private const string XauthorityDeviceName = "x11-unsafe-xauthority";

    private const string ContainerXauthorityPath = "/run/host/xauthority";

    private static readonly Regex LocalDisplayPattern = new(@"^:(\d+)(\.\d+)?$");

    private static string GetSocketPath(string display) => $"/tmp/.X11-unix/X{GetDisplayNumber(display)}";

    private static string GetDisplayNumber(string display) => LocalDisplayPattern.Match(display).Groups[1].Value;

    private static string? GetHostXauthorityPath(FeatureContext featureContext)
    {
        var provider = featureContext.EnvironmentVariableProvider;
        if (provider.HasVariable("XAUTHORITY"))
            return provider.GetVariableValue("XAUTHORITY");
        if (provider.HasVariable("HOME"))
            return Path.Combine(provider.GetVariableValue("HOME"), ".Xauthority");
        return null;
    }

    private static string? GetGeneratedXauthorityPath(string containerName, FeatureContext featureContext)
    {
        var provider = featureContext.EnvironmentVariableProvider;
        if (!provider.HasVariable("XDG_RUNTIME_DIR"))
            return null;
        return Path.Combine(provider.GetVariableValue("XDG_RUNTIME_DIR"), "tctos", "x11-unsafe", $"{containerName}.xauth");
    }

    public Task<Result<DescribedValue<bool>>> IsApplicable(string containerName, FeatureContext featureContext) =>
        ResultStatics.RunCatchingAsync(async () =>
        {
            if (!featureContext.EnvironmentVariableProvider.HasVariable("DISPLAY"))
                return new DescribedValue<bool>(false, "$DISPLAY is not set");
            var display = featureContext.EnvironmentVariableProvider.GetVariableValue("DISPLAY");
            if (!LocalDisplayPattern.IsMatch(display))
                return new DescribedValue<bool>(false,
                    $"$DISPLAY \"{display}\" is not a local display (expected \":N\")");
            var socketPath = GetSocketPath(display);
            if (!File.Exists(socketPath))
                return new DescribedValue<bool>(false, $"Socket path \"{socketPath}\" does not exist");
            return new DescribedValue<bool>(true, $"Socket path \"{socketPath}\" exists");
        });

    public Task<Result> Apply(string containerName, FeatureContext featureContext, StartupReason _) =>
        ResultStatics.RunCatchingAsync(async () =>
        {
            var display = featureContext.EnvironmentVariableProvider.GetVariableValue("DISPLAY");
            if (featureContext.ContainerEnvironmentVariables.ContainsKey("DISPLAY"))
                throw new Exception("$DISPLAY is already set by another feature, cannot combine with x11-unsafe");
            if (featureContext.ContainerEnvironmentVariables.ContainsKey("XAUTHORITY"))
                throw new Exception("$XAUTHORITY is already set by another feature, cannot combine with x11-unsafe");

            var socketPath = GetSocketPath(display);
            (await IncusHelper.AddDeviceAsync(featureContext.IncusClient, containerName, DeviceName,
                new IncusDiskDevice
                {
                    Path = socketPath,
                    Source = socketPath,
                    Shift = true
                })).ThrowIfFailed();
            featureContext.ContainerEnvironmentVariables["DISPLAY"] = display;

            var hostXauthorityPath = GetHostXauthorityPath(featureContext);
            if (hostXauthorityPath is not null && File.Exists(hostXauthorityPath))
            {
                var generatedXauthorityPath = GetGeneratedXauthorityPath(containerName, featureContext)
                    ?? throw new Exception("$XDG_RUNTIME_DIR is not set, cannot write the x11-unsafe Xauthority file");
                XauthorityFile.WriteWithLocalAlias(hostXauthorityPath, generatedXauthorityPath, containerName,
                    GetDisplayNumber(display));

                (await IncusHelper.AddDeviceAsync(featureContext.IncusClient, containerName, XauthorityDeviceName,
                    new IncusDiskDevice
                    {
                        Path = ContainerXauthorityPath,
                        Source = generatedXauthorityPath,
                        Shift = true,
                        ReadOnly = true
                    })).ThrowIfFailed();
                featureContext.ContainerEnvironmentVariables["XAUTHORITY"] = ContainerXauthorityPath;
            }
        });

    public Task<Result> Unapply(string containerName, FeatureContext featureContext, ShutdownReason _) =>
        ResultStatics.RunCatchingAsync(async () =>
        {
            (await IncusHelper.RemoveDeviceAsync(featureContext.IncusClient, containerName, DeviceName)).ThrowIfFailed();
            (await IncusHelper.RemoveDeviceAsync(featureContext.IncusClient, containerName, XauthorityDeviceName))
                .ThrowIfFailed();

            // Without $XDG_RUNTIME_DIR the generated file could never have been written, so there is nothing to delete.
            // The file may also be absent if Apply never reached the Xauthority step; File.Delete would throw on a missing directory.
            var generatedXauthorityPath = GetGeneratedXauthorityPath(containerName, featureContext);
            if (generatedXauthorityPath is not null && File.Exists(generatedXauthorityPath))
                File.Delete(generatedXauthorityPath);
        });
}
