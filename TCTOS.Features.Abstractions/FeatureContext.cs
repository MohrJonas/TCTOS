using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using TCTOS.Abstractions;

namespace TCTOS.Features.Abstractions;

public sealed class FeatureContext
{
    public required IIncusClient IncusClient { init; get; }
    public required IUserInformationCollector UserInformationCollector { init; get; }
    public required INonPersistentStorage NonPersistentStorage { init; get; }
    public required IFileSystem FileSystem { init; get; }
    public required IEnvironmentVariableProvider EnvironmentVariableProvider { init; get; }
    public required IBackgroundCommandRunner BackgroundCommandRunner { init; get; }
    public required ICommandRunner CommandRunner { init; get; }
    public required IDictionary<string, string> ContainerEnvironmentVariables { init; get; }

    // Only set while applying a feature at container start: the uid/gid the container user runs as.
    public uint? ContainerUid { init; get; }
    public uint? ContainerGid { init; get; }
    public ILogger Logger { init; get; } = NullLogger.Instance;
}
