namespace TCTOS.Impls.Local;

public static class IoHelper
{
    public static readonly UnixFileMode DefaultFileMode =
        UnixFileMode.UserRead |
        UnixFileMode.UserWrite |
        UnixFileMode.GroupRead |
        UnixFileMode.OtherRead;

    public static readonly UnixFileMode DefaultDirectoryMode =
        UnixFileMode.UserRead |
        UnixFileMode.UserWrite |
        UnixFileMode.UserExecute |
        UnixFileMode.GroupRead |
        UnixFileMode.GroupExecute |
        UnixFileMode.OtherRead |
        UnixFileMode.OtherExecute;

    public static void CreateDirectory(string directoryPath, UnixFileMode fileMode)
    {
        Directory.CreateDirectory(directoryPath);
        File.SetUnixFileMode(directoryPath, fileMode);
    }

    public static async Task WriteTextFileAsync(string filePath, string fileContents, UnixFileMode fileMode)
    {
        await File.WriteAllTextAsync(filePath, fileContents);
        File.SetUnixFileMode(filePath, fileMode);
    }

    public static async Task WriteBinaryFileAsync(string filePath, byte[] fileContents, UnixFileMode fileMode)
    {
        await File.WriteAllBytesAsync(filePath, fileContents);
        File.SetUnixFileMode(filePath, fileMode);
    }
}