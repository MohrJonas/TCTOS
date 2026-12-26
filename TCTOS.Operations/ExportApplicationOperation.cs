using System.Text;
using Microsoft.Extensions.Logging;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using TCTOS.Abstractions;
using TCTOS.Abstractions.Data.DesktopFiles;
using TCTOS.Common;

namespace TCTOS.Operations;

public static class ExportApplicationOperation
{
    private static string GetDesktopFileName(string containerName, string containerFilePath)
        => $"{containerName}.{Path.GetFileName(containerFilePath)}";

    public static Task<Result> ExportApplicationAsync(
        string containerName,
        string containerDesktopFilePath,
        ILogger logger,
        IComputer computer,
        IIncusFileSystem incusFileSystem,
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
                // TryExec names a binary inside the container, which the host can't resolve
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
                    var iconBytes = (await incusFileSystem.GetIconBytesAsync(containerName, iconDesktopFileLine.Value)).GetOrThrow();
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

    private static async Task<string?> TryStoreModulatedIconAsync(
        string containerName,
        string iconName,
        byte[] iconBytes,
        TCTOS.Abstractions.Data.Color color,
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
}
