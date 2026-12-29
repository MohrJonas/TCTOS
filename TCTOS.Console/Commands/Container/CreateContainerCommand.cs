using Microsoft.Extensions.Logging;
using System.CommandLine;

using TCTOS.Abstractions.Data;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Abstractions;
using TCTOS.Client.Common;
using TCTOS.Common;
using TCTOS.Operations;

namespace TCTOS.Console.Commands.Container;

public static class CreateContainerCommandOptions
{
    public static readonly Option<string> ContainerDescriptionOption = new("--description", "-d")
    {
        Description = "Description of the container",
        DefaultValueFactory = static _ => string.Empty
    };

    public static readonly Option<string[]> ContainerFeaturesOption = new("--feature", "-f")
    {
        Description = "Enable the given feature for the container",
        DefaultValueFactory = static _ => []
    };

    public static readonly Option<bool> ContainerPrivilegedOption = new("-p", "--privileged")
    {
        Description = "Make this container privileged",
        DefaultValueFactory = static _ => false
    };

    public static readonly Option<string> ContainerDiskSizeOption = new("-d", "--disk-size")
    {
        Description = "Size of the root disk the container gets",
        DefaultValueFactory = static _ => "32GB"
    };

    public static readonly Option<Color> ContainerColorOption = new("--color", "-c")
    {
        Description = "Specify the color of the container. Icons of exported applications will be this color",
        DefaultValueFactory = _ => new Color
        {
            Red = 0,
            Green = 255,
            Blue = 0
        },
        CustomParser = res =>
        {
            if (res.Tokens.Count != 1)
            {
                res.AddError("--color requires a string in the format: \"<red>, <green>, <blue>\" or a color constant");
                return null;
            }

            var result = ColorParser.Parse(res.Tokens[0].Value);
            foreach (var error in result.Errors)
                res.AddError(error);
            return result.Color;
        }
    };
}

public static class CreateContainerCommandArguments
{
    public static readonly Argument<string> ImageNameArgument = new("image_name")
    {
        Description = "Name of the image to use"
    };
}

public sealed class CreateContainerCommand(DiContainer container) : CommandBase("create", "Create a new container", container, ["new"],
        arguments: [CreateContainerCommandArguments.ImageNameArgument, SharedArguments.ContainerNameArgument],
        options:
            [
                CreateContainerCommandOptions.ContainerDescriptionOption,
                CreateContainerCommandOptions.ContainerFeaturesOption,
                CreateContainerCommandOptions.ContainerColorOption
            ])
{
    protected override async Task RunAsync(ParseResult parseResult, CancellationToken token)
    {
        var plain = parseResult.GetRequiredValue(SharedOptions.PlainOption);
        var containerName = parseResult.GetRequiredValue(SharedArguments.ContainerNameArgument);
        var image = parseResult.GetRequiredValue(CreateContainerCommandArguments.ImageNameArgument);
        var color = parseResult.GetRequiredValue(CreateContainerCommandOptions.ContainerColorOption);
        var enabledFeatures = parseResult.GetRequiredValue(CreateContainerCommandOptions.ContainerFeaturesOption);
        var description = parseResult.GetRequiredValue(CreateContainerCommandOptions.ContainerDescriptionOption);
        var privileged = parseResult.GetRequiredValue(CreateContainerCommandOptions.ContainerPrivilegedOption);
        var diskSize = parseResult.GetRequiredValue(CreateContainerCommandOptions.ContainerDiskSizeOption);

        var socketPath = parseResult.GetRequiredValue(SharedOptions.SocketPathOption);

        logger.LogDebug("Creating container {ContainerName} from image {ImageName} with {FeatureCount} features", containerName, image, enabledFeatures.Length);

        var writer = container.Get<Func<string, UnixSocketWriter>>()(socketPath);

        var userInformationCollector = container.Get<IUserInformationCollector>();

        var task = writer.WriteAsync<Abstractions.Data.Container[]>(new CreateContainerSocketMessage
        {
            ContainerName = containerName,
            Color = color,
            Features = enabledFeatures,
            Image = image,
            Description = description,
            Uid = userInformationCollector.GetUid(),
            Gid = userInformationCollector.GetGid(),
            Privileged = privileged,
            DiskSize = diskSize
        });

        var response = plain
            ? await task
            : await Spectre.Console.SpinnerExtensions.Spinner(task);

        if (response.Error is not null)
            logger.LogDebug("Creating container {ContainerName} from image {ImageName} was rejected: {Error}", containerName, image, response.Error);

        response.ExitOnError();

        logger.LogInformation("Created container {ContainerName} from image {ImageName}", containerName, image);
    }
}
