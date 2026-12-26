using Microsoft.Extensions.Logging;
using System.CommandLine;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Client.Common;
using TCTOS.Common;
using TCTOS.Console.Commands.Acl;

namespace TCTOS.Console.Commands.Container.Acl;

public sealed class DetachAclCommand(DiContainer container) : CommandBase("detach", "Detach network ACLs from a container", container,
        arguments: [SharedArguments.ContainerNameArgument, AclArguments.AclNamesArgument])
{
    protected override async Task RunAsync(ParseResult parseResult, CancellationToken token)
    {
        var plain = parseResult.GetRequiredValue(SharedOptions.PlainOption);
        var containerName = parseResult.GetRequiredValue(SharedArguments.ContainerNameArgument);
        var aclNames = parseResult.GetRequiredValue(AclArguments.AclNamesArgument);
        var socketPath = parseResult.GetRequiredValue(SharedOptions.SocketPathOption);

        logger.LogDebug("Detaching network ACLs {AclNames} from container {ContainerName}", string.Join(", ", aclNames), containerName);

        var writer = container.Get<Func<string, UnixSocketWriter>>()(socketPath);

        var task = writer.WriteAsync(new DetachNetworkAclsSocketMessage(containerName, aclNames));

        var response = plain
            ? await task
            : await Spectre.Console.SpinnerExtensions.Spinner(task);

        if (response.Error is not null)
            logger.LogDebug("Detaching network ACLs from container {ContainerName} was rejected: {Error}", containerName, response.Error);

        response.ExitOnError();

        logger.LogInformation("Detached network ACLs {AclNames} from container {ContainerName}", string.Join(", ", aclNames), containerName);
    }
}
