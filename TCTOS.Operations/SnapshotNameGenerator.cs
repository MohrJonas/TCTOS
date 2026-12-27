namespace TCTOS.Operations;

public static class SnapshotNameGenerator
{
    public static string Default(DateTime utcNow) => utcNow.ToString("yyyyMMdd-HHmmss");
}
