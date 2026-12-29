using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Tiff.Constants;
using SixLabors.ImageSharp.PixelFormats;
using TCTOS.Abstractions;
using TCTOS.Abstractions.Data.DesktopFiles;
using TCTOS.Common;
using TCTOS.Daemon;

namespace TCTOS.Operations;

internal sealed record DirectoryResulution(int Width, int Height, int Scale)
{
    public int ActualWidth => Width * Scale;
    public int ActualHeight => Height * Scale;
}

public static partial class ExportApplicationOperation
{
    private static readonly HashSet<string> RasterIconExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp", ".tga", ".tif", ".tiff", ".qoi", ".pbm"
    };

    private static string GetDesktopFileName(string containerName, string containerFilePath)
        => $"{containerName}.{Path.GetFileName(containerFilePath)}";

    public static Task<Result> ExportApplicationAsync(
        string containerName,
        string containerDesktopFilePath,
        ILogger logger,
        IComputer computer,
        IIncusFileSystem incusFileSystem,
        IIncusClient incusClient,
        IFileSystem fileSystem
    ) => RunCatchingAsync(async () =>
    {
        var desktopFileName = GetDesktopFileName(containerName, containerDesktopFilePath);

        try
        {
            logger.LogInformation("Exporting application {ContainerName} from {ContainerDesktopFilePath}",
                containerName, containerDesktopFilePath);

            var fileBytes = (await incusFileSystem.GetFileAsync(containerName, containerDesktopFilePath)).GetOrThrow();
            var fileContents = Encoding.UTF8.GetString(fileBytes).TrimStart('\uFEFF');
            var desktopFile = DesktopFileParser.ParseFromText(fileContents, logger);

            logger.LogDebug("Parsed desktop file with {LineCount} lines for {ContainerName}",
                desktopFile.Lines.Length, containerName);

            var containerConfig = (await fileSystem.GetContainerConfigurationAsync(containerName)).GetOrThrow()!;

            List<IDesktopFileLine> lines = [];
            foreach (var line in desktopFile.Lines)
            {
                if (line is KeyValueDesktopFileLine { Key: "TryExec" })
                {
                    logger.LogDebug("Dropped TryExec line for {ContainerName}", containerName);
                    continue;
                }
                if (line is KeyValueDesktopFileLine { Key: "Exec" } execDesktopFileLine)
                {
                    var command = $"tccc launch {containerName} {execDesktopFileLine.Value}";
                    lines.Add(execDesktopFileLine with { Value = command });
                    logger.LogDebug("Rewrote Exec line to launch through tctos for {ContainerName}", containerName);
                }
                else if (line is KeyValueDesktopFileLine { Key: "Icon" } iconDesktopFileLine)
                {
                    var iconBytes = await TryGetIconBytesAsync(containerName, iconDesktopFileLine.Value, logger, incusFileSystem, incusClient);
                    var iconPath = iconBytes is null
                        ? null
                        : await TryStoreModulatedIconAsync(containerName, iconDesktopFileLine.Value, iconBytes,
                            containerConfig.Color, logger, computer);
                    if (iconPath != null)
                    {
                        lines.Add(iconDesktopFileLine with { Value = iconPath });
                        logger.LogDebug("Stored modulated icon {IconPath} for {ContainerName}", iconPath, containerName);
                    }
                    else
                    {
                        lines.Add(line);
                        logger.LogWarning("Icon {IconName} not usable in {ContainerName}, keeping original value",
                            iconDesktopFileLine.Value, containerName);
                    }
                }
                else if (line is KeyValueDesktopFileLine nameFileLine && nameFileLine.Key.Contains("Name"))
                {
                    lines.Add(nameFileLine with { Value = $"({containerName})-{nameFileLine.Value}" });
                    logger.LogDebug("Prefixed {Key} line with container name {ContainerName}",
                        nameFileLine.Key, containerName);
                }
                else
                    lines.Add(line);
            }

            desktopFile = new DesktopFile(lines.ToArray());

            (await computer.AddDesktopFileAsync(desktopFileName, desktopFile)).ThrowIfFailed();

            logger.LogInformation("Exported application {DesktopFileName}", desktopFileName);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Failed to export application {ContainerName} from {ContainerDesktopFilePath}",
                containerName, containerDesktopFilePath);
            throw;
        }
    });

    private static async Task<byte[]?> TryGetIconBytesAsync(
        string containerName,
        string iconName,
        ILogger logger,
        IIncusFileSystem incusFileSystem,
        IIncusClient incusClient
    )
    {
        logger.LogInformation("Attempting to resolve icon {IconName}", iconName);

        if (Path.IsPathRooted(iconName))
        {
            logger.LogDebug("Resolving absolute icon path");
            return await TryGetAbsoluteIconBytesAsync(containerName, iconName, logger, incusFileSystem);
        }

        var shellPath = await IncusHelpers.GetShellAsync(containerName, logger, incusClient);
        logger.LogTrace("Shell path is {ShellPath}", shellPath);
        if (shellPath != null)
        {
            var xdgDataDirString = await IncusHelpers.GetContainerVariableAsync(containerName, shellPath, "XDG_DATA_DIRS", logger, incusClient);
            if(string.IsNullOrEmpty(xdgDataDirString))
                xdgDataDirString = "/usr/share";
            logger.LogTrace("XDG_DATA_DIRS is {Value}", xdgDataDirString);
            var xdgDataDirs = xdgDataDirString.Split(":");
            foreach (var xdgDataDir in xdgDataDirs)
            {
                logger.LogTrace("Trying {Value}", xdgDataDir);

                var hicolorPath = Path.Combine(xdgDataDir, "icons", "hicolor");
                logger.LogTrace("Hicolor icon theme path is {Path}", hicolorPath);

                var doesDirectoryExistResult = await incusFileSystem.DoesDirectoryExistAsync(containerName, hicolorPath);
                if (doesDirectoryExistResult.HasFailed || !doesDirectoryExistResult.GetOrThrow())
                {
                    logger.LogTrace("Directory either does not exist or error retrieving its status, continuing");
                    continue;
                }

                var icon = await TryGetIconFromIconSet(containerName, iconName, hicolorPath, logger, incusFileSystem);
                if (icon != null)
                    return icon;
            }
        }

        logger.LogDebug("Trying to get icon from nix store");
        return await TryGetIconFromNixStoreAsync(containerName, iconName, logger, incusFileSystem, incusClient);
    }

    private static DirectoryResulution? TryGetDirectoryResolution(string path, ILogger logger)
    {
        if (!DirectoryResolutionRegex().IsMatch(path))
        {
            logger.LogTrace("Path does not match resolution regex, returning null");
            return null;
        }

        var match = DirectoryResolutionRegex().Match(path);
        logger.LogTrace("Match is {Match}", match);

        var widthString = match.Groups[1].Value;
        logger.LogTrace("Width is {Width}", widthString);

        var heightString = match.Groups[2].Value;
        logger.LogTrace("Height is {Height}", heightString);

        var scaleString = match.Groups.Count == 4 && !string.IsNullOrEmpty(match.Groups[3].Value)
            ? match.Groups[3].Value : null;
        logger.LogTrace("Scale is {Scale}", scaleString);

        return new DirectoryResulution(
            int.Parse(widthString),
            int.Parse(heightString),
            scaleString != null ? int.Parse(scaleString) : 1
        );
    }

    private static async Task<byte[]?> TryGetIconFromIconSet(string containerName, string iconName, string iconSetPath, ILogger logger, IIncusFileSystem fileSystem)
    {
        var listEntriesResult = await fileSystem.ListFilesAsync(containerName, iconSetPath);
        if (listEntriesResult.HasFailed)
        {
            logger.LogWarning(
                "Failed to list files in icon set path {IconSetPath} in container {ContainerName}.",
                iconSetPath,
                containerName);
            return null;
        }

        var directoriesToSearch = listEntriesResult.GetOrThrow()
            .Where(e => TryGetDirectoryResolution(e, logger) != null)
            .OrderByDescending(e =>
            {
                var resolution = TryGetDirectoryResolution(e, logger)!;
                return resolution.Width * resolution.Height;
            })
            .Select(static e => Path.Combine(e, "apps"));

        foreach (var directory in directoriesToSearch)
        {
            logger.LogDebug("Searching for icon {IconName} in directory {Directory}.", iconName, directory);

            var doesDirectoryExistResult = await fileSystem.DoesDirectoryExistAsync(containerName, directory);
            if (doesDirectoryExistResult.HasFailed)
            {
                logger.LogWarning(
                    "Failed to check whether directory {Directory} exists in container {ContainerName}.",
                    directory,
                    containerName);
                continue;
            }

            if (!doesDirectoryExistResult.GetOrThrow())
            {
                logger.LogDebug("Directory {Directory} does not exist. Skipping.", directory);
                continue;
            }

            var listFilesResult = await fileSystem.ListFilesAsync(containerName, directory);
            if (listFilesResult.HasFailed)
            {
                logger.LogWarning(
                    "Failed to list files in directory {Directory} in container {ContainerName}.",
                    directory,
                    containerName);
                continue;
            }

            foreach (var entry in listFilesResult.GetOrThrow())
            {
                if (Path.GetFileNameWithoutExtension(entry) == iconName
                    && RasterIconExtensions.Contains(Path.GetExtension(entry)))
                {
                    logger.LogDebug("Found matching icon file {Entry}. Attempting to read it.", entry);

                    var readIconResult = await fileSystem.GetFileAsync(containerName, entry);
                    if (!readIconResult.HasFailed)
                    {
                        logger.LogInformation("Successfully found and loaded icon {IconName} from {Entry}.", iconName, entry);
                        return readIconResult.GetOrThrow();
                    }

                    logger.LogWarning("Failed to read icon file {Entry} from container {ContainerName}.", entry, containerName);
                }
            }
        }

        logger.LogInformation(
            "Icon {IconName} was not found in icon set path {IconSetPath}.",
            iconName,
            iconSetPath);

        return null;
    }

    private static async Task<byte[]?> TryGetAbsoluteIconBytesAsync(string containerName, string iconName, ILogger logger, IIncusFileSystem incusFileSystem)
    {
        var doesIconExistResult = await incusFileSystem.DoesFileExistAsync(containerName, iconName);
        if (doesIconExistResult.HasFailed)
        {
            logger.LogWarning(
                "Failed to check whether icon {IconName} exists in container {ContainerName}.",
                iconName,
                containerName);
            return null;
        }

        if (!doesIconExistResult.GetOrThrow())
        {
            logger.LogDebug(
                "Icon {IconName} does not exist in container {ContainerName}.",
                iconName,
                containerName);
            return null;
        }

        var iconReadResult = await incusFileSystem.GetFileAsync(containerName, iconName);
        if (iconReadResult.HasFailed)
        {
            logger.LogWarning(
                "Failed to read icon {IconName} from container {ContainerName}.",
                iconName,
                containerName);
            return null;
        }

        logger.LogDebug(
            "Successfully loaded icon {IconName} from container {ContainerName}.",
            iconName,
            containerName);

        return iconReadResult.GetOrThrow();
    }

    private static async Task<byte[]?> TryGetIconFromNixStoreAsync(string containerName, string iconName, ILogger logger, IIncusFileSystem incusFileSystem, IIncusClient incusClient)
    {
        var doesDirectoryExistResult = await incusFileSystem.DoesDirectoryExistAsync(containerName, "/nix/store");
        if (doesDirectoryExistResult.HasFailed)
        {
            logger.LogWarning(
                "Failed to check whether /nix/store exists in container {ContainerName}.",
                containerName);
            return null;
        }

        if (!doesDirectoryExistResult.GetOrThrow())
        {
            logger.LogDebug(
                "Directory /nix/store does not exist in container {ContainerName}.",
                containerName);
            return null;
        }

        logger.LogDebug("Querying Nix store references in container {ContainerName}.", containerName);

        var response = await incusClient.RunCommand(
            containerName,
            "/run/current-system/sw/bin/nix-store",
            0, 0,
            ["--query", "--references", "/run/current-system/sw"],
            recordOutput: true
        );

        if (response.IsError())
        {
            logger.LogWarning(
                "Failed to execute nix-store reference query in container {ContainerName}.",
                containerName);
            return null;
        }

        var waitResponse = await incusClient.WaitForOperationAsync(response.Operation!);
        var stdoutPath = waitResponse.Metadata.StdoutPath;

        if (stdoutPath == null)
        {
            logger.LogWarning(
                "Nix store reference query returned no stdout path in container {ContainerName}.",
                containerName);
            return null;
        }

        var storePaths = (await incusClient.GetRawTextAsync(stdoutPath))
            .Trim()
            .Split("\n", StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

        logger.LogDebug(
            "Found {StorePathCount} Nix store references in container {ContainerName}.",
            storePaths.Length,
            containerName);

        foreach (var storePath in storePaths)
        {
            var iconSetPath = Path.Combine(storePath, "share", "icons", "hicolor");

            doesDirectoryExistResult = await incusFileSystem.DoesDirectoryExistAsync(containerName, iconSetPath);
            if (doesDirectoryExistResult.HasFailed)
            {
                logger.LogWarning(
                    "Failed to check whether icon set directory {IconSetPath} exists in container {ContainerName}.",
                    iconSetPath,
                    containerName);
                continue;
            }

            if (!doesDirectoryExistResult.GetOrThrow())
            {
                logger.LogDebug(
                    "Icon set directory {IconSetPath} does not exist. Skipping.",
                    iconSetPath);
                continue;
            }

            logger.LogDebug(
                "Searching for icon {IconName} in Nix store icon set {IconSetPath}.",
                iconName,
                iconSetPath);

            var icon = await TryGetIconFromIconSet(containerName, iconName, iconSetPath, logger, incusFileSystem);
            if (icon != null)
            {
                logger.LogInformation(
                    "Successfully found icon {IconName} in Nix store path {StorePath} of container {ContainerName}.",
                    iconName,
                    storePath,
                    containerName);

                return icon;
            }
        }

        logger.LogDebug(
            "Icon {IconName} was not found in any Nix store icon set in container {ContainerName}.",
            iconName,
            containerName);

        return null;
    }

    private static async Task<string?> TryStoreModulatedIconAsync(
        string containerName,
        string iconName,
        byte[] iconBytes,
        Abstractions.Data.Color color,
        ILogger logger,
        IComputer computer
    )
    {
        try
        {
            using var imageBytesStream = new MemoryStream(iconBytes);
            using var image = await Image.LoadAsync<Rgba32>(imageBytesStream);
            using var modulatedImage = ColorModulator.ModulateImage(image, color);
            using var modulatedImageBytesStream = new MemoryStream();
            await modulatedImage.SaveAsync(modulatedImageBytesStream, image.Metadata.DecodedImageFormat!);
            return (await computer.AddIconFileAsync(Guid.NewGuid().ToString(), containerName,
                modulatedImageBytesStream.ToArray())).GetOrThrow();
        }
        catch (ImageFormatException exception)
        {
            logger.LogWarning(exception, "Icon {IconName} in {ContainerName} cannot be decoded", iconName, containerName);
            return null;
        }
    }

    public static Task<Result> UnexportApplicationAsync(
        string containerName,
        string containerDesktopFilePath,
        ILogger logger,
        IComputer computer
    ) => RunCatchingAsync(async () =>
    {
        var desktopFileName = GetDesktopFileName(containerName, containerDesktopFilePath);

        try
        {
            logger.LogInformation("Unexporting application {DesktopFileName}", desktopFileName);

            (await computer.RemoveDesktopFileAsync(desktopFileName)).ThrowIfFailed();

            logger.LogInformation("Unexported application {DesktopFileName}", desktopFileName);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Failed to unexport application {DesktopFileName}", desktopFileName);
            throw;
        }
    });

    [GeneratedRegex(@"(\d+)x(\d+)(?:@(\d+))?")]
    private static partial Regex DirectoryResolutionRegex();
}
