using Microsoft.Extensions.Logging;
using System.CommandLine;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Client.Common;
using TCTOS.Common;
using TCTOS.Console.Commands.Acl;

namespace TCTOS.Console.Commands.Container.Acl;

public sealed class AttachAclCommand(DiContainer container) : CommandBase("attach", "Attach network ACLs to a container. ACLs are evaluated in the order they are attached", container,
        arguments: [SharedArguments.ContainerNameArgument, AclArguments.AclNamesArgument])
{
    protected override async Task RunAsync(ParseResult parseResult, CancellationToken token)
    {
        var plain = parseResult.GetRequiredValue(SharedOptions.PlainOption);
        var containerName = parseResult.GetRequiredValue(SharedArguments.ContainerNameArgument);
        var aclNames = parseResult.GetRequiredValue(AclArguments.AclNamesArgument);
        var socketPath = parseResult.GetRequiredValue(SharedOptions.SocketPathOption);

        logger.LogDebug("Attaching network ACLs {AclNames} to container {ContainerName}", string.Join(", ", aclNames), containerName);

        var writer = container.Get<Func<string, UnixSocketWriter>>()(socketPath);

        var task = writer.WriteAsync(new AttachNetworkAclsSocketMessage(containerName, aclNames));

        var response = plain
            ? await task
            : await Spectre.Console.SpinnerExtensions.Spinner(task);

        if (response.Error is not null)
            logger.LogDebug("Attaching network ACLs to container {ContainerName} was rejected: {Error}", containerName, response.Error);

        response.ExitOnError();

        logger.LogInformation("Attached network ACLs {AclNames} to container {ContainerName}", string.Join(", ", aclNames), containerName);
    }
}
