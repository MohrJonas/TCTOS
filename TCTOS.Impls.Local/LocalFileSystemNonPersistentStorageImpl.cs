using System.Text.Json;
using Microsoft.Extensions.Logging;
using TCTOS.Abstractions;

namespace TCTOS.Impls.Local;

public sealed class LocalFileSystemNonPersistentStorageImpl(ILogger<LocalFileSystemNonPersistentStorageImpl> logger, string nonPersistentStorageRoot) : INonPersistentStorage
{
    public void PutValue<TData>(string key, TData value)
    {
        logger.LogTrace("Putting value for key {Key}", key);
        File.WriteAllText(BuildPathForKey(key), JsonSerializer.Serialize(value));
    }

    public TData GetValue<TData>(string key)
    {
        logger.LogTrace("Getting and removing value for key {Key}", key);
        var path = BuildPathForKey(key);
        var value = JsonSerializer.Deserialize<TData>(File.ReadAllText(path))!;
        File.Delete(path);
        return value;
    }

    public TData PeekValue<TData>(string key)
    {
        logger.LogTrace("Peeking value for key {Key}", key);
        return JsonSerializer.Deserialize<TData>(File.ReadAllText(BuildPathForKey(key)))!;
    }

    public bool HasKey(string key)
    {
        var exists = File.Exists(BuildPathForKey(key));
        logger.LogTrace("Checked key {Key}, exists: {Exists}", key, exists);
        return exists;
    }

    public void RemoveValue(string key)
    {
        logger.LogTrace("Removing value for key {Key}", key);
        File.Delete(BuildPathForKey(key));
    }

    private static string SanitizeKeyForPath(string key)
    {
        return Path.GetInvalidFileNameChars()
            .Aggregate(key, (s, c) => s.Replace(c.ToString(), string.Empty));
    }

    private string BuildPathForKey(string key)
    {
        return Path.Combine(nonPersistentStorageRoot, SanitizeKeyForPath(key));
    }
}
