namespace TCTOS.Abstractions.Incus.Response;

public enum InstanceFileType
{
    File,
    Symlink,
    Directory
}

// Content is empty for directories and DirectoryEntries is empty for everything else.
public sealed record InstanceFileResponse(
    InstanceFileType Type,
    int Uid,
    int Gid,
    int Mode,
    DateTime Modified,
    byte[] Content,
    string[] DirectoryEntries
);
