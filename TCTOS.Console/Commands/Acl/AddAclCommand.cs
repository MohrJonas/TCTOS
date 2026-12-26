using Microsoft.Extensions.Logging;
using System.CommandLine;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Client.Common;
using TCTOS.Common;

namespace TCTOS.Console.Commands.Acl;

public static class AddAclCommandOptions
{
    public static readonly Option<string?> DescriptionOption = new("--description", "-d")
    {
        Description = "Description of the network ACL"
    };
}

public sealed class AddAclCommand(DiContainer container) : CommandBase("add", "Create a new network ACL", container,
        arguments: [AclArguments.AclNameArgument],
        options: [AddAclCommandOptions.DescriptionOption])
{
    protected override async Task RunAsync(ParseResult parseResult, CancellationToken token)
    {
        var plain = parseResult.GetRequiredValue(SharedOptions.PlainOption);
        var aclName = parseResult.GetRequiredValue(AclArguments.AclNameArgument);
        var description = parseResult.GetValue(AddAclCommandOptions.DescriptionOption);
        var socketPath = parseResult.GetRequiredValue(SharedOptions.SocketPathOption);

        logger.LogDebug("Creating network ACL {AclName}", aclName);

        var writer = container.Get<Func<string, UnixSocketWriter>>()(socketPath);

        var task = writer.WriteAsync(new CreateNetworkAclSocketMessage(aclName, description));

        var response = plain
            ? await task
            : await Spectre.Console.SpinnerExtensions.Spinner(task);

        if (response.Error is not null)
            logger.LogDebug("Creating network ACL {AclName} was rejected: {Error}", aclName, response.Error);

        response.ExitOnError();

        logger.LogInformation("Created network ACL {AclName}", aclName);
    }
}
