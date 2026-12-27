using System.Reflection;
using Microsoft.Extensions.Logging;
using TCTOS.Abstractions;
using TCTOS.Common;
using TCTOS.Features.Abstractions;

namespace TCTOS.Impls.Local;

public sealed class CSharpFeatureRunner(ILoggerFactory loggerFactory) : IFeatureRunner
{
    private readonly ILoggerFactory loggerFactory = loggerFactory;
    private readonly ILogger logger = loggerFactory.CreateLogger<CSharpFeatureRunner>();

    private IFeature GetFeatureFromBase64Assembly(string base64String)
    {
        logger.LogTrace("Decoding feature assembly from {Base64Length} base64 characters", base64String.Length);
        var assemblyBytes = Convert.FromBase64String(base64String);
        var assembly = Assembly.Load(assemblyBytes);
        var featureType = assembly.ExportedTypes.Single(type =>
        {
            var implementedInterfaces = type.GetInterfaces();
            return implementedInterfaces.Contains(typeof(IFeature));
        });
        logger.LogDebug("Loaded feature type {FeatureType} from assembly {AssemblyName}", featureType.FullName,
            assembly.GetName().Name);
        return (IFeature)Activator.CreateInstance(featureType)!;
    }

    private ILogger CreateFeatureLogger(IFeature featureInstance)
    {
        return loggerFactory.CreateLogger(featureInstance.GetType().FullName ?? featureInstance.GetType().Name);
    }

    public async Task<DescribedValue<bool>> CanApplyFeature(string featureScriptText, string containerName, IFileSystem fileSystem, IIncusClient incusClient,
        INonPersistentStorage nonPersistentStorage, IUserInformationCollector userInformationCollector,
        IEnvironmentVariableProvider environmentVariableProvider, ICommandRunner commandRunner,
        IBackgroundCommandRunner backgroundCommandRunner)
    {
        var featureInstance = GetFeatureFromBase64Assembly(featureScriptText);
        var featureLogger = CreateFeatureLogger(featureInstance);
        logger.LogDebug("Checking applicability of feature {FeatureType} for container {ContainerName}",
            featureInstance.GetType().FullName, containerName);
        var isApplicableResult = await featureInstance.IsApplicable(containerName, new FeatureContext
        {
            FileSystem = fileSystem,
            IncusClient = incusClient,
            NonPersistentStorage = nonPersistentStorage,
            UserInformationCollector = userInformationCollector,
            EnvironmentVariableProvider = environmentVariableProvider,
            BackgroundCommandRunner = backgroundCommandRunner,
            CommandRunner = commandRunner,
            ContainerEnvironmentVariables = new Dictionary<string, string>(),
            Logger = featureLogger
        });
        if (isApplicableResult.HasFailed)
        {
            logger.LogWarning(isApplicableResult.Exception!,
                "Applicability check of feature {FeatureType} for container {ContainerName} failed",
                featureInstance.GetType().FullName, containerName);
            return new DescribedValue<bool>(false,
                $"Applicability check failed with exception {isApplicableResult.Exception!.Message}");
        }
        var describedValue = isApplicableResult.GetOrThrow();
        logger.LogDebug("Feature {FeatureType} applicable for container {ContainerName}: {IsApplicable}",
            featureInstance.GetType().FullName, containerName, describedValue.Data);
        return describedValue;
    }

    public async Task<Result> ApplyFeature(string featureScriptText, string containerName, IFileSystem fileSystem, IIncusClient incusClient,
        INonPersistentStorage nonPersistentStorage, IUserInformationCollector userInformationCollector,
        IEnvironmentVariableProvider environmentVariableProvider, ICommandRunner commandRunner,
        IBackgroundCommandRunner backgroundCommandRunner, IDictionary<string, string> env, StartupReason startupReason,
        uint uid, uint gid)
    {
        var featureInstance = GetFeatureFromBase64Assembly(featureScriptText);
        var featureLogger = CreateFeatureLogger(featureInstance);
        logger.LogInformation("Applying feature {FeatureType} to container {ContainerName}",
            featureInstance.GetType().FullName, containerName);
        var result = await featureInstance.Apply(containerName, new FeatureContext
        {
            FileSystem = fileSystem,
            IncusClient = incusClient,
            NonPersistentStorage = nonPersistentStorage,
            UserInformationCollector = userInformationCollector,
            EnvironmentVariableProvider = environmentVariableProvider,
            BackgroundCommandRunner = backgroundCommandRunner,
            CommandRunner = commandRunner,
            ContainerEnvironmentVariables = env,
            ContainerUid = uid,
            ContainerGid = gid,
            Logger = featureLogger
        }, startupReason);
        if (result.HasFailed)
            logger.LogError(result.Exception!, "Applying feature {FeatureType} to container {ContainerName} failed",
                featureInstance.GetType().FullName, containerName);
        else
            logger.LogInformation("Applied feature {FeatureType} to container {ContainerName}",
                featureInstance.GetType().FullName, containerName);
        return result;
    }

    public async Task<Result> UnapplyFeature(string featureScriptText, string containerName, IFileSystem fileSystem, IIncusClient incusClient,
        INonPersistentStorage nonPersistentStorage, IUserInformationCollector userInformationCollector,
        IEnvironmentVariableProvider environmentVariableProvider, ICommandRunner commandRunner,
        IBackgroundCommandRunner backgroundCommandRunner, ShutdownReason shutdownReason)
    {
        var featureInstance = GetFeatureFromBase64Assembly(featureScriptText);
        var featureLogger = CreateFeatureLogger(featureInstance);
        logger.LogInformation("Unapplying feature {FeatureType} from container {ContainerName}",
            featureInstance.GetType().FullName, containerName);
        var result = await featureInstance.Unapply(containerName, new FeatureContext
        {
            FileSystem = fileSystem,
            IncusClient = incusClient,
            NonPersistentStorage = nonPersistentStorage,
            UserInformationCollector = userInformationCollector,
            EnvironmentVariableProvider = environmentVariableProvider,
            BackgroundCommandRunner = backgroundCommandRunner,
            CommandRunner = commandRunner,
            ContainerEnvironmentVariables = new Dictionary<string, string>(),
            Logger = featureLogger
        }, shutdownReason);
        if (result.HasFailed)
            logger.LogError(result.Exception!, "Unapplying feature {FeatureType} from container {ContainerName} failed",
                featureInstance.GetType().FullName, containerName);
        else
            logger.LogInformation("Unapplied feature {FeatureType} from container {ContainerName}",
                featureInstance.GetType().FullName, containerName);
        return result;
    }
}
