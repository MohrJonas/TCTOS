using Microsoft.Extensions.Logging;
using System.CommandLine;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Client.Common;
using TCTOS.Common;

namespace TCTOS.Console.Commands.Container.Feature;

public static class RemoveFeatureCommandArguments
{
    public static readonly Argument<string> FeatureNameArgument = new("feature_name")
    {
        Description = "Name of the feature to remove"
    };
}

public sealed class RemoveFeatureCommand(DiContainer container) : CommandBase("remove", "Remove the specified feature from the container", container,
        arguments: [SharedArguments.ContainerNameArgument, RemoveFeatureCommandArguments.FeatureNameArgument])
{
    protected override async Task RunAsync(ParseResult parseResult, CancellationToken token)
    {
        var containerName = parseResult.GetRequiredValue(SharedArguments.ContainerNameArgument);
        var featureName = parseResult.GetRequiredValue(RemoveFeatureCommandArguments.FeatureNameArgument);

        var socketPath = parseResult.GetRequiredValue(SharedOptions.SocketPathOption);

        logger.LogDebug("Removing feature {FeatureName} from container {ContainerName}", featureName, containerName);

        var writer = container.Get<Func<string, UnixSocketWriter>>()(socketPath);

        var response = await writer.WriteAsync(new RemoveFeatureSocketMessage
        {
            ContainerName = containerName,
            FeatureName = featureName
        });

        if (response.Error is not null)
            logger.LogDebug("Removing feature {FeatureName} from container {ContainerName} was rejected: {Error}", featureName, containerName, response.Error);

        response.ExitOnError();

        logger.LogInformation("Removed feature {FeatureName} from container {ContainerName}", featureName, containerName);
    }
}