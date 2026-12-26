using System.Text;

namespace TCTOS.Features.X11Unsafe;

// Xauthority files use the libXau binary format: per record, a big-endian u16 family followed by the address,
// number, name and data fields, each a big-endian u16 length prefix plus that many bytes.
internal static class XauthorityFile
{
    private const ushort FamilyLocal = 256;

    private readonly record struct Entry(ushort Family, byte[] Address, byte[] Number, byte[] Name, byte[] Data);

    // Writes a copy of the source file that additionally authenticates local clients presenting localAddress as
    // their hostname for displayNumber. Xlib looks up the cookie by hostname, and a container's hostname is its name.
    public static void WriteWithLocalAlias(string sourcePath, string targetPath, string localAddress, string displayNumber)
    {
        var sourceEntries = Parse(File.ReadAllBytes(sourcePath));
        var outputEntries = new List<Entry>();
        foreach (var entry in sourceEntries)
        {
            outputEntries.Add(entry);
            if (Encoding.ASCII.GetString(entry.Number) == displayNumber)
                outputEntries.Add(entry with { Family = FamilyLocal, Address = Encoding.ASCII.GetBytes(localAddress) });
        }

        Directory.CreateDirectory(Path.GetDirectoryName(targetPath)!);
        var mode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        using (var stream = new FileStream(targetPath, new FileStreamOptions
        {
            Mode = FileMode.Create,
            Access = FileAccess.Write,
            Share = FileShare.None,
            UnixCreateMode = mode
        }))
        {
            stream.Write(Serialize(outputEntries));
        }
        File.SetUnixFileMode(targetPath, mode);
    }

    private static List<Entry> Parse(byte[] bytes)
    {
        var entries = new List<Entry>();
        var offset = 0;
        while (offset < bytes.Length)
        {
            var family = ReadUInt16(bytes, ref offset);
            var address = ReadField(bytes, ref offset);
            var number = ReadField(bytes, ref offset);
            var name = ReadField(bytes, ref offset);
            var data = ReadField(bytes, ref offset);
            entries.Add(new Entry(family, address, number, name, data));
        }
        return entries;
    }

    private static byte[] Serialize(List<Entry> entries)
    {
        using var stream = new MemoryStream();
        foreach (var entry in entries)
        {
            WriteUInt16(stream, entry.Family);
            WriteField(stream, entry.Address);
            WriteField(stream, entry.Number);
            WriteField(stream, entry.Name);
            WriteField(stream, entry.Data);
        }
        return stream.ToArray();
    }

    private static ushort ReadUInt16(byte[] bytes, ref int offset)
    {
        if (offset + 2 > bytes.Length)
            throw new InvalidDataException("Xauthority file is truncated");
        var value = (ushort)((bytes[offset] << 8) | bytes[offset + 1]);
        offset += 2;
        return value;
    }

    private static byte[] ReadField(byte[] bytes, ref int offset)
    {
        var length = ReadUInt16(bytes, ref offset);
        if (offset + length > bytes.Length)
            throw new InvalidDataException("Xauthority file is truncated");
        var field = bytes[offset..(offset + length)];
        offset += length;
        return field;
    }

    private static void WriteUInt16(Stream stream, ushort value)
    {
        stream.WriteByte((byte)(value >> 8));
        stream.WriteByte((byte)value);
    }

    private static void WriteField(Stream stream, byte[] field)
    {
        if (field.Length > ushort.MaxValue)
            throw new InvalidDataException("Xauthority field is too long");
        WriteUInt16(stream, (ushort)field.Length);
        stream.Write(field);
    }
}
