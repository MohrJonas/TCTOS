using TCTOS.Common;

namespace TCTOS.Abstractions;

public interface IIncusFileSystem
{
    public Task<Result<string[]>> ListFilesAsync(string containerName, string containerPath);
    public Task<Result<byte[]>> GetFileAsync(string containerName, string containerPath);
    public Task<Result<bool>> DoesFileExistAsync(string containerName, string containerPath);
    public Task<Result<bool>> DoesDirectoryExistAsync(string containerName, string containerPath);
    public Task<Result<byte[]?>> GetIconBytesAsync(string containerName, string iconName);
}
