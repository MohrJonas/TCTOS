using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using TCTOS.Abstractions;
using TCTOS.Common;

namespace TCTOS.Impls.Local;

public sealed class SystemdBackgroundCommandRunner(ILogger<SystemdBackgroundCommandRunner>? logger = null)
    : IBackgroundCommandRunner
{
    private readonly ILogger<SystemdBackgroundCommandRunner> _logger =
        logger ?? NullLogger<SystemdBackgroundCommandRunner>.Instance;

    public Task<Result<object?>> RunCommandInBackground(string command, string[]? args = null, string? stdin = null,
        Dictionary<string, string>? env = null, string? cwd = null)
    {
        return RunCatchingAsync<object?>(async () =>
        {
            _logger.LogDebug("Starting background command {CommandName}", command);
            var unitName = Guid.NewGuid().ToString();
            try
            {
                var startInfo = new ProcessStartInfo
                {
                    FileName = "systemd-run",
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                List<string> commandArgs =
                [
                    "--unit",
                    unitName,
                    command
                ];

                if (args != null)
                    commandArgs.AddRange(args);

                startInfo.Arguments = string.Join(" ", commandArgs);

                if (env != null)
                    foreach (var (key, value) in env)
                        startInfo.Environment.Add(key, value);
                if (cwd != null)
                    startInfo.WorkingDirectory = cwd;

                var process = Process.Start(startInfo);
                if (process == null)
                {
                    _logger.LogError("Could not start systemd-run for background command {CommandName}", command);
                    return null;
                }

                if (stdin != null)
                {
                    await process.StandardInput.WriteAsync(stdin);
                    await process.StandardInput.FlushAsync();
                    process.StandardInput.Close();
                }

                var outputTask = process.StandardOutput.ReadToEndAsync();
                var errorTask = process.StandardError.ReadToEndAsync();
                await Task.WhenAll(outputTask, errorTask, process.WaitForExitAsync());

                // Without --wait, systemd-run only reports whether the unit was queued, not how the command exits later.
                if (process.ExitCode != 0)
                    throw new Exception($"Failed to start background command {command}: {await errorTask}");

                _logger.LogInformation("Queued background command {CommandName} as unit {UnitName}", command, unitName);
                return unitName;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Background command {CommandName} failed to start as unit {UnitName}",
                    command, unitName);
                throw;
            }
        });
    }

    public Task<Result> StopBackgroundCommand(object identifier)
    {
        return RunCatchingAsync(async () =>
        {
            var unitName = identifier.ToString()!;
            _logger.LogInformation("Stopping background unit {UnitName}", unitName);
            try
            {
                var startInfo = new ProcessStartInfo
                {
                    FileName = "systemctl",
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                startInfo.ArgumentList.Add("stop");
                startInfo.ArgumentList.Add(unitName);

                using var process = Process.Start(startInfo) ?? throw new Exception("Failed to start systemctl");
                var outputTask = process.StandardOutput.ReadToEndAsync();
                var errorTask = process.StandardError.ReadToEndAsync();
                await Task.WhenAll(outputTask, errorTask, process.WaitForExitAsync());

                // Exit code 5 means the unit is not loaded, i.e. it has already exited, which is the desired state.
                // Units from RunCommandInBackground are system-manager units, so no --user here.
                if (process.ExitCode == 5)
                {
                    _logger.LogDebug("Background unit {UnitName} was not loaded, it had already exited", unitName);
                    return;
                }
                if (process.ExitCode != 0)
                    throw new Exception($"Failed to stop background command {identifier}: {await errorTask}");

                _logger.LogDebug("Stopped background unit {UnitName}", unitName);
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Failed to stop background unit {UnitName}", unitName);
                throw;
            }
        });
    }
}
