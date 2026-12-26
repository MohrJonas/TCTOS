using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using TCTOS.Abstractions;
using TCTOS.Abstractions.Data;
using TCTOS.Common;

namespace TCTOS.Impls.Local;

public sealed class LocalCommandRunnerImpl(ILogger<LocalCommandRunnerImpl>? logger = null) : ICommandRunner
{
    private readonly ILogger<LocalCommandRunnerImpl> _logger = logger ?? NullLogger<LocalCommandRunnerImpl>.Instance;

    public Task<Result<CommandResult>> RunCommand(string command, string[]? args = null, string? stdin = null,
        Dictionary<string, string>? env = null, string? cwd = null)
    {
        return RunCatchingAsync(async () =>
        {
            _logger.LogDebug("Running command {CommandName}", command);
            try
            {
                var startInfo = new ProcessStartInfo
                {
                    FileName = command,
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                if (args != null)
                    foreach (var arg in args)
                        startInfo.ArgumentList.Add(arg);
                if (env != null)
                    foreach (var (key, value) in env)
                        startInfo.Environment[key] = value;
                if (cwd != null)
                    startInfo.WorkingDirectory = cwd;

                using var process = Process.Start(startInfo);
                if (process == null)
                {
                    _logger.LogError("Command {CommandName} did not start, no process was returned", command);
                    return new CommandResult(null, null, null);
                }

                _logger.LogTrace("Started process {ProcessId} for command {CommandName}", process.Id, command);

                // Drain both pipes before writing stdin or waiting for exit. Waiting first deadlocks once the
                // child fills a pipe buffer (about 64 KB) and blocks on the write.
                Task<string> outputTask = process.StandardOutput.ReadToEndAsync();
                Task<string> errorTask = process.StandardError.ReadToEndAsync();

                try
                {
                    if (stdin != null)
                        await process.StandardInput.WriteAsync(stdin);
                    process.StandardInput.Close();
                }
                catch (IOException)
                {
                    // The child exited without consuming all of stdin. Its exit code still reports the outcome.
                }

                await Task.WhenAll(outputTask, errorTask, process.WaitForExitAsync());
                LogExitCode(command, process.ExitCode);
                return new CommandResult(await outputTask, await errorTask, process.ExitCode);
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Command {CommandName} failed", command);
                throw;
            }
        });
    }

    public Task<Result<int?>> RunCommandInteractively(string command, string[]? args = null,
        Dictionary<string, string>? env = null, string? cwd = null)
    {
        return RunCatchingAsync<int?>(async () =>
        {
            _logger.LogDebug("Running command {CommandName} interactively", command);
            try
            {
                var startInfo = new ProcessStartInfo
                {
                    FileName = command
                };
                if (args != null)
                    foreach (var arg in args)
                        startInfo.ArgumentList.Add(arg);
                if (env != null)
                    foreach (var (key, value) in env)
                        startInfo.Environment[key] = value;
                if (cwd != null)
                    startInfo.WorkingDirectory = cwd;

                var process = Process.Start(startInfo);
                if (process == null)
                {
                    _logger.LogError("Command {CommandName} did not start, no process was returned", command);
                    return null;
                }

                _logger.LogTrace("Started process {ProcessId} for command {CommandName}", process.Id, command);
                await process.WaitForExitAsync();
                LogExitCode(command, process.ExitCode);
                return process.ExitCode;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Interactive command {CommandName} failed", command);
                throw;
            }
        });
    }

    private void LogExitCode(string command, int exitCode)
    {
        if (exitCode == 0)
            _logger.LogDebug("Command {CommandName} exited successfully", command);
        else
            _logger.LogWarning("Command {CommandName} exited with code {ExitCode}", command, exitCode);
    }
}
