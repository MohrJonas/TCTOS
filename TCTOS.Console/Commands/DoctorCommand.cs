using System.CommandLine;
using Microsoft.Extensions.Logging;
using Spectre.Console;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.Client.Common;
using TCTOS.Common;

namespace TCTOS.Console.Commands;

public sealed class DoctorCommand(DiContainer container) : CommandBase("doctor", "Repair potentially broken container-state", container)
{
    protected override async Task RunAsync(ParseResult parseResult, CancellationToken token)
    {
        var plain = parseResult.GetRequiredValue(SharedOptions.PlainOption);
        var socketPath = parseResult.GetRequiredValue(SharedOptions.SocketPathOption);
        var writer = container.Get<Func<string, UnixSocketWriter>>()(socketPath);

        var task = writer.WriteAsync(new DoctorSocketMessage());

        var response = plain
            ? await task
            : await SpinnerExtensions.Spinner(task);

        if (response.Error is not null)
            logger.LogDebug("Error running doctor: {Error}", response.Error);

        response.ExitOnError();
    }
}
