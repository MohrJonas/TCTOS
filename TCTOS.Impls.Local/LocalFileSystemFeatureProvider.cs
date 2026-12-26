using System.Text.Json;
using Microsoft.Extensions.Logging;
using TCTOS.Abstractions;
using TCTOS.Abstractions.Data;
using TCTOS.Common;

namespace TCTOS.Impls.Local;

public sealed class LocalFileSystemFeatureProvider(ILogger<LocalFileSystemFeatureProvider> logger, string persistentRootPath) : IFeatureProvider
{
    public Task<Result<FeatureDescriptor[]>> GetAvailableFeaturesAsync()
    {
        return RunCatchingAsync(async () =>
        {
            var root = PathHelper.GetFeaturesRootPath(persistentRootPath);
            try
            {
                var descriptors = await Task.WhenAll(Directory.GetDirectories(root)
                    .Select(async path =>
                    {
                        var featureName = Path.GetFileName(path);
                        var descriptorPath = PathHelper.GetFeatureDescriptorPath(persistentRootPath, featureName);
                        logger.LogDebug("Reading descriptor for feature {FeatureName}", featureName);
                        var contents = await File.ReadAllTextAsync(descriptorPath);
                        return JsonSerializer.Deserialize<FeatureDescriptor>(contents)!;
                    }));
                logger.LogDebug("Found {FeatureCount} features in {FeaturesRoot}", descriptors.Length, root);
                return descriptors;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Failed to read feature descriptors from {FeaturesRoot}", root);
                throw;
            }
        });
    }

    public Task<Result<string>> GetFeatureScriptTextAsync(string featureName)
    {
        return RunCatchingAsync(async () =>
        {
            var scriptPath = PathHelper.GetFeatureExecutablePath(persistentRootPath, featureName);
            try
            {
                logger.LogDebug("Reading feature script for {FeatureName} from {ScriptPath}", featureName, scriptPath);
                return await File.ReadAllTextAsync(scriptPath);
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Failed to read feature script for {FeatureName} from {ScriptPath}", featureName, scriptPath);
                throw;
            }
        });
    }
}
