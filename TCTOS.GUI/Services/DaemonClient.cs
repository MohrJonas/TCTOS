using TCTOS.Abstractions.Data;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Client.Common;
using TCTOS.Common;
using TCTOS.Features.Abstractions;
using TCTOS.Impls.Local;
using TCTOS.Operations;

namespace TCTOS.GUI.Services;

public sealed record DaemonResult(string? Error, string? Message)
{
    public bool IsSuccess => Error is null;
}

public sealed record DaemonResult<T>(string? Error, string? Message, T? Data) where T : class
{
    public bool IsSuccess => Error is null;
}

public sealed class DaemonClient
{
    private readonly LocalUserInformationCollector _userInfo = new();

    public string SocketPath { get; set; } = FixedPaths.DefaultSocketPath;

    public uint CallerUid => _userInfo.GetUid();
    public uint CallerGid => _userInfo.GetGid();

    public async Task<DaemonResult> ExecuteAsync(SocketMessage message)
    {
        try
        {
            var response = await new UnixSocketWriter(SocketPath).WriteAsync(message);
            return new DaemonResult(response.Error, response.Message);
        }
        catch (Exception ex)
        {
            return new DaemonResult(ex.Message, null);
        }
    }

    public async Task<DaemonResult<T>> CallAsync<T>(SocketMessage message) where T : class
    {
        try
        {
            var response = await new UnixSocketWriter(SocketPath).WriteAsync(message);
            var typed = response.Into<T>();
            return new DaemonResult<T>(typed.Error, response.Message, typed.Data);
        }
        catch (Exception ex)
        {
            return new DaemonResult<T>(ex.Message, null, null);
        }
    }

    public Task<DaemonResult> StartContainerAsync(string containerName) => ExecuteAsync(new StartContainerSocketMessage
    {
        ContainerName = containerName,
        Uid = CallerUid,
        Gid = CallerGid,
        Environment = ProcessEnvironment.GetCurrentEnvironment(),
        StartupReason = StartupReason.ManualStart
    });

    public Task<DaemonResult> StopContainerAsync(string containerName) => ExecuteAsync(new StopContainerSocketMessage
    {
        ContainerName = containerName,
        ShutdownReason = ShutdownReason.ManualShutdown
    });

    public Task<DaemonResult> DeleteContainerAsync(string containerName) =>
        ExecuteAsync(new DeleteContainerSocketMessage(containerName));
}
