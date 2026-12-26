using Microsoft.Extensions.Logging;
using System.CommandLine;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Client.Common;
using TCTOS.Common;

namespace TCTOS.Console.Commands.Container.Feature;

public static class AddFeatureCommandArguments
{
    public static readonly Argument<string> FeatureNameArgument = new("feature_name")
    {
        Description = "Name of the feature to remove"
    };
}

public sealed class AddFeatureCommand(DiContainer container) : CommandBase("add", "Add the specified feature to the container", container,
        arguments: [SharedArguments.ContainerNameArgument, AddFeatureCommandArguments.FeatureNameArgument])
{
    protected override async Task RunAsync(ParseResult parseResult, CancellationToken token)
    {
        var containerName = parseResult.GetRequiredValue(SharedArguments.ContainerNameArgument);
        var featureName = parseResult.GetRequiredValue(AddFeatureCommandArguments.FeatureNameArgument);

        var socketPath = parseResult.GetRequiredValue(SharedOptions.SocketPathOption);

        logger.LogDebug("Adding feature {FeatureName} to container {ContainerName}", featureName, containerName);

        var writer = container.Get<Func<string, UnixSocketWriter>>()(socketPath);

        var response = await writer.WriteAsync(new AddFeatureSocketMessage
        {
            ContainerName = containerName,
            FeatureName = featureName
        });

        if (response.Error is not null)
            logger.LogDebug("Adding feature {FeatureName} to container {ContainerName} was rejected: {Error}", featureName, containerName, response.Error);

        response.ExitOnError();

        logger.LogInformation("Added feature {FeatureName} to container {ContainerName}", featureName, containerName);
    }
}