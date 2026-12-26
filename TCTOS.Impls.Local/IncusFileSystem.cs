using System.Text;
using Microsoft.Extensions.Logging;
using TCTOS.Abstractions;
using TCTOS.Abstractions.Incus.Response;
using TCTOS.Common;

namespace TCTOS.Impls.Local;

public sealed class IncusFileSystem(ILogger<IncusFileSystem> logger, IIncusClient incusClient) : IIncusFileSystem
{
    private const string HicolorThemeDirectory = "/usr/share/icons/hicolor";
    private const int MaxSymlinkHops = 16;

    // Formats ImageSharp can decode, so SVG icons are skipped instead of failing later
    private static readonly HashSet<string> RasterIconExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp", ".tga", ".tif", ".tiff", ".qoi", ".pbm"
    };

    public Task<Result<string[]>> ListFilesAsync(string containerName, string containerPath) => RunCatchingAsync(async () =>
    {
        logger.LogDebug("Listing {ContainerPath} in {ContainerName}", containerPath, containerName);
        var directory = await ResolveAsync(containerName, containerPath);
        if (directory is not { Type: InstanceFileType.Directory })
            throw new DirectoryNotFoundException($"{containerPath} is not a directory in {containerName}");
        return directory.DirectoryEntries.Select(name => Path.Combine(containerPath, name)).ToArray();
    });

    public Task<Result<byte[]>> GetFileAsync(string containerName, string containerPath) => RunCatchingAsync(async () =>
    {
        var file = await ResolveAsync(containerName, containerPath);
        if (file is not { Type: InstanceFileType.File })
            throw new FileNotFoundException($"{containerPath} is not a file in {containerName}", containerPath);
        return file.Content;
    });

    public Task<Result<bool>> DoesFileExistAsync(string containerName, string containerPath) => RunCatchingAsync(async () =>
        (await ResolveAsync(containerName, containerPath))?.Type == InstanceFileType.File
    );

    public Task<Result<bool>> DoesDirectoryExistAsync(string containerName, string containerPath) => RunCatchingAsync(async () =>
        (await ResolveAsync(containerName, containerPath))?.Type == InstanceFileType.Directory
    );

    public Task<Result<byte[]?>> GetIconBytesAsync(string containerName, string iconName) => RunCatchingAsync<byte[]?>(async () =>
    {
        logger.LogDebug("Looking up icon {IconName} in {ContainerName}", iconName, containerName);
        var indexFile = await ResolveAsync(containerName, Path.Combine(HicolorThemeDirectory, "index.theme"));
        if (indexFile is not { Type: InstanceFileType.File })
        {
            logger.LogDebug("No hicolor index.theme in {ContainerName}", containerName);
            return null;
        }
        var indexFileContent = Encoding.UTF8.GetString(indexFile.Content);
        var themeFile = ThemeFileParser.ParseThemeFileFromText(indexFileContent);

        var folderIconPaths = themeFile["Icon Theme"]["Directories"]
            .Split(',')
            .Where(path => themeFile[path]["Context"] == "Applications")
            .OrderByDescending(path =>
            {
                var size = int.Parse(themeFile[path]["Size"]);
                var scale = themeFile[path].ContainsKey("Scale")
                    ? int.Parse(themeFile[path]["Scale"])
                    : 1;
                return size / scale;
            })
            .Select(path => Path.Combine(HicolorThemeDirectory, path));

        foreach (var folderIconPath in folderIconPaths)
        {
            var filesInDirectoryResult = (await ListFilesAsync(containerName, folderIconPath));
            if (filesInDirectoryResult.HasFailed)
            {
                logger.LogDebug(
                    filesInDirectoryResult.Exception,
                    "Skipping icon folder {IconFolder} in {ContainerName}",
                    folderIconPath,
                    containerName
                );
                continue;
            }

            var filesInDirectory = filesInDirectoryResult.GetOrThrow();
            foreach (var file in filesInDirectory)
            {
                if (Path.GetFileNameWithoutExtension(file) == iconName
                    && RasterIconExtensions.Contains(Path.GetExtension(file)))
                {
                    logger.LogDebug("Found icon {IconName} at {IconPath} in {ContainerName}", iconName, file, containerName);
                    return (await GetFileAsync(containerName, file)).GetOrThrow();
                }
            }
        }

        logger.LogDebug("No raster icon {IconName} found in {ContainerName}", iconName, containerName);
        return null;
    });

    // Incus reports symlinks as their own type, with the link target as content, so they are followed here.
    private async Task<InstanceFileResponse?> ResolveAsync(string containerName, string containerPath)
    {
        var path = containerPath;
        for (var hop = 0; hop <= MaxSymlinkHops; hop++)
        {
            var entry = await incusClient.GetInstanceFileAsync(containerName, path);
            if (entry is not { Type: InstanceFileType.Symlink })
                return entry;

            var target = Encoding.UTF8.GetString(entry.Content);
            logger.LogTrace("Following symlink {Path} to {Target} at hop {Hop}", path, target, hop);
            path = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path) ?? "/", target));
        }

        var exception = new IOException($"Too many symbolic links while resolving {containerPath} in {containerName}");
        logger.LogError(
            exception,
            "Too many symbolic links while resolving {ContainerPath} in {ContainerName}, limit is {MaxSymlinkHops}",
            containerPath,
            containerName,
            MaxSymlinkHops
        );
        throw exception;
    }
}
