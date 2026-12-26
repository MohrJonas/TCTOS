using TCTOS.Abstractions.Incus.DTOs;
using TCTOS.Abstractions.Incus.Response;

namespace TCTOS.Abstractions;

public interface IIncusClient
{
    public Task<ResponseBase> StartContainerAsync(string containerName);
    public Task<ResponseBase> StopContainerAsync(string containerName);
    public Task<ResponseBase<Instance[]>> GetContainersAsync();
    public Task<ResponseBase<string[]>> GetContainerNamesAsync();
    public Task<ResponseBase<Image[]>> GetImagesAsync();
    public Task<ResponseBase> UpdateContainerPartiallyAsync(string containerName, InstancePut changes);
    public Task<ResponseBase> UpdateContainerAsync(string containerName, InstancePut changes);
    public Task<ResponseBase> CreateContainerAsync(InstancesPost containerParameters);
    public Task<ResponseBase<Instance>> GetContainerAsync(string containerName);
    public Task<ResponseBase<InstanceState>> GetContainerStateAsync(string containerName);
    public Task<ResponseBase<Image>> GetImageAsync(string fingerprint);
    public Task<OperationWaitResponse> WaitForOperationAsync(string operationUrl);
    public Task<ResponseBase> RunCommand(
        string containerName,
        string command,
        uint uid,
        uint gid,
        string[]? args = null,
        Dictionary<string, object>? env = null,
        string? cwd = null,
        bool recordOutput = false
    );
    public Task<ResponseBase> DeleteContainerAsync(string containerName);
    public Task<ResponseBase<InstanceSnapshot[]>> GetSnapshotsAsync(string containerName);
    public Task<ResponseBase> CreateSnapshotAsync(string containerName, InstanceSnapshotsPost snapshot);
    public Task<ResponseBase> DeleteSnapshotAsync(string containerName, string snapshotName);
    public Task<ResponseBase> RestoreSnapshotAsync(string containerName, string snapshotName);
    public Task<ResponseBase<NetworkAcl[]>> GetNetworkAclsAsync();
    public Task<ResponseBase<NetworkAcl>> GetNetworkAclAsync(string aclName);
    public Task<ResponseBase> CreateNetworkAclAsync(NetworkAclsPost acl);
    public Task<ResponseBase> UpdateNetworkAclAsync(string aclName, NetworkAclPut acl);
    public Task<ResponseBase> DeleteNetworkAclAsync(string aclName);
    public Task<ResponseBase<Network[]>> GetNetworksAsync();
    /// Returns null when the path does not exist in the container.
    public Task<InstanceFileResponse?> GetInstanceFileAsync(string containerName, string containerPath);
    public Task<string> GetRawTextAsync(string apiPath);
}
