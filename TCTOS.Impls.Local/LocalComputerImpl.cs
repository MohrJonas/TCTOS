using Microsoft.Extensions.Logging;
using TCTOS.Abstractions;
using TCTOS.Abstractions.Data.DesktopFiles;
using TCTOS.Common;

namespace TCTOS.Impls.Local;

public sealed class LocalComputerImpl(ILogger<LocalComputerImpl> logger, string persistentRootPath) : IComputer
{
    private const UnixFileMode DefaultBinFileMode = 
        UnixFileMode.UserRead 
        | UnixFileMode.UserWrite 
        | UnixFileMode.UserExecute 
        | UnixFileMode.GroupRead 
        | UnixFileMode.GroupExecute 
        | UnixFileMode.OtherRead 
        | UnixFileMode.OtherExecute;

    public Task<Result> AddDesktopFileAsync(string name, DesktopFile desktopFile) => RunCatchingAsync(async () =>
    {
        var desktopFilePath = PathHelper.GetDesktopFilePath(persistentRootPath, name);
        try
        {
            var parentDirectory = Directory.GetParent(desktopFilePath);
            if (parentDirectory != null)
                IoHelper.CreateDirectory(parentDirectory.FullName, IoHelper.DefaultDirectoryMode);
            logger.LogDebug("Writing desktop file {DesktopFilePath}", desktopFilePath);
            await IoHelper.WriteTextFileAsync(desktopFilePath, desktopFile.SerializeToString(), IoHelper.DefaultFileMode);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Failed to write desktop file {DesktopFilePath}", desktopFilePath);
            throw;
        }
    });

    public Task<Result<string>> AddIconFileAsync(string name, string containerName, byte[] imageBytes) => RunCatchingAsync(async () =>
    {
        var iconFilePath = PathHelper.GetIconFilePath(persistentRootPath, containerName, name);
        try
        {
            var parentDirectory = Directory.GetParent(iconFilePath);
            if (parentDirectory != null)
                IoHelper.CreateDirectory(parentDirectory.FullName, IoHelper.DefaultDirectoryMode);
            logger.LogDebug("Writing icon {IconName} for {ContainerName} to {IconFilePath}", name, containerName, iconFilePath);
            await IoHelper.WriteBinaryFileAsync(iconFilePath, imageBytes, IoHelper.DefaultFileMode);
            return iconFilePath;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Failed to write icon {IconName} for {ContainerName} to {IconFilePath}", name, containerName, iconFilePath);
            throw;
        }
    });

    public Task<Result> RemoveDesktopFileAsync(string name) => RunCatchingAsync(() =>
    {
        try
        {
            var desktopFilePath = PathHelper.GetDesktopFilePath(persistentRootPath, name);
            logger.LogDebug("Deleting desktop file {DesktopFilePath}", desktopFilePath);
            File.Delete(desktopFilePath);
            return Task.CompletedTask;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Failed to delete desktop file {DesktopFileName}", name);
            return Task.FromException(exception);
        }
    });

    public Task<Result> RemoveIconFileAsync(string name, string containerName) => RunCatchingAsync(() =>
    {
        try
        {
            var iconFilePath = PathHelper.GetIconFilePath(persistentRootPath, containerName, name);
            logger.LogDebug("Deleting icon {IconName} for {ContainerName} at {IconFilePath}", name, containerName, iconFilePath);
            File.Delete(iconFilePath);
            return Task.CompletedTask;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Failed to delete icon {IconName} for {ContainerName}", name, containerName);
            return Task.FromException(exception);
        }
    });

    public Task<Result> RemoveContainerFiles(string containerName) => RunCatchingAsync(() =>
    {
        try
        {
            logger.LogInformation("Removing files for container {ContainerName}", containerName);
            var iconDirectoryPath = PathHelper.GetIconFileRootPath(persistentRootPath, containerName);
            if (Directory.Exists(iconDirectoryPath))
            {
                logger.LogDebug("Deleting icon directory {IconDirectoryPath}", iconDirectoryPath);
                Directory.Delete(iconDirectoryPath, true);
            }
            foreach (var desktopFilePath in GetContainerDesktopFilePaths(containerName))
            {
                logger.LogDebug("Deleting desktop file {DesktopFilePath}", desktopFilePath);
                File.Delete(desktopFilePath);
            }
            return Task.CompletedTask;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Failed to remove files for container {ContainerName}", containerName);
            return Task.FromException(exception);
        }
    });

    public Task<Result<string[]>> ListDesktopFilesAsync(string containerName) => RunCatchingAsync(async () =>
    {
        var desktopFilePaths = GetContainerDesktopFilePaths(containerName);
        logger.LogDebug("Found {DesktopFileCount} desktop files for {ContainerName}", desktopFilePaths.Length, containerName);
        return desktopFilePaths;
    });

    // Desktop files are named <container>.<file>. Incus container names can't contain dots,
    // so the first dot always ends the container name.
    private string[] GetContainerDesktopFilePaths(string containerName)
    {
        var desktopFilesDirectory = PathHelper.GetDesktopFilesRootPath(persistentRootPath);
        if (!Directory.Exists(desktopFilesDirectory))
            return [];
        return Directory.GetFiles(desktopFilesDirectory)
            .Where(p => Path.GetFileName(p).StartsWith($"{containerName}.", StringComparison.Ordinal))
            .ToArray();
    }

    public Task<Result> AddBinaryAsync(string name, byte[] bytes) => RunCatchingAsync(async () =>
    {
        var binFilePath = PathHelper.GetBinaryFilePath(persistentRootPath, name);
        try
        {
            logger.LogDebug("Adding binary at {FilePath}", binFilePath);
            var parentDirectory = Directory.GetParent(binFilePath);
            if (parentDirectory != null)
                IoHelper.CreateDirectory(parentDirectory.FullName, IoHelper.DefaultDirectoryMode);
            await IoHelper.WriteBinaryFileAsync(binFilePath, bytes, DefaultBinFileMode);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Failed to add bin at {FilePath}", binFilePath);
            throw;
        }
    });

    public Task<Result> RemoveBinaryAsync(string name)=> RunCatchingAsync(async () =>
    {
        var binFilePath = PathHelper.GetBinaryFilePath(persistentRootPath, name);
        try
        {
            logger.LogInformation("Removing binary at {FilePath}", binFilePath);
            File.Delete(binFilePath);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Failed to remove binary at {FilePath}", binFilePath);
            throw;
        }
    });
}
