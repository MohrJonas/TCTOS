namespace TCTOS.Testing.Release.Infrastructure;

public sealed record HostSnapshot
{
    public required IReadOnlyList<string> IncusNames { get; init; }
    public required int ImageCount { get; init; }
    public required IReadOnlyList<string> DataDirNames { get; init; }

    public static async Task<HostSnapshot> TakeAsync(TestConfig config)
    {
        var incusNames = (await Incus.StatesAsync()).Keys.OrderBy(n => n, StringComparer.Ordinal).ToArray();
        var imageCount = await Incus.ImageCountAsync();

        var containersDir = Path.Combine(config.DataRoot, "containers");
        var dataDirNames = Directory.Exists(containersDir)
            ? Directory.GetDirectories(containersDir)
                .Select(d => Path.GetFileName(d) ?? string.Empty)
                .OrderBy(n => n, StringComparer.Ordinal)
                .ToArray()
            : Array.Empty<string>();

        return new HostSnapshot
        {
            IncusNames = incusNames,
            ImageCount = imageCount,
            DataDirNames = dataDirNames,
        };
    }

    public static void AssertUnchanged(HostSnapshot before, HostSnapshot after, string step)
    {
        Assert.True(
            before.IncusNames.SequenceEqual(after.IncusNames),
            $"{step}: incus instances changed. Before: [{string.Join(", ", before.IncusNames)}]. After: [{string.Join(", ", after.IncusNames)}].");
        Assert.True(
            before.ImageCount == after.ImageCount,
            $"{step}: incus image count changed from {before.ImageCount} to {after.ImageCount}.");
        Assert.True(
            before.DataDirNames.SequenceEqual(after.DataDirNames),
            $"{step}: container data directories changed. Before: [{string.Join(", ", before.DataDirNames)}]. After: [{string.Join(", ", after.DataDirNames)}].");
    }
}
