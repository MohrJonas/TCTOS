using Microsoft.Extensions.Logging;
using System.CommandLine;
using TCTOS.Common;

namespace TCTOS.Console.Commands;

public abstract class CommandBase : Command
{
    protected readonly DiContainer container;
    protected readonly ILogger logger;

    protected CommandBase(string name, string description, DiContainer container, string[]? aliases = null,
        Option[]? options = null, Argument[]? arguments = null)
        : base(name, description)
    {
        this.container = container;
        this.logger = container.Get<ILogger>();
        foreach (var alias in aliases ?? [])
            Aliases.Add(alias);
        foreach (var option in options ?? [])
            Options.Add(option);
        foreach (var argument in arguments ?? [])
            Arguments.Add(argument);
        SetAction(async (result, ct) =>
        {
            try
            {
                await RunAsync(result, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Command {CommandName} failed unexpectedly", Name);
                throw;
            }
        });
    }

    protected virtual Task RunAsync(ParseResult parseResult, CancellationToken token)
    {
        return Task.CompletedTask;
    }
}