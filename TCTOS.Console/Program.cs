using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;
using TCTOS.Abstractions;
using TCTOS.Abstractions.Data;
using TCTOS.Client.Common;
using TCTOS.Common;
using TCTOS.Console.Commands;
using TCTOS.Impls.Local;

namespace TCTOS.Console;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        var variableProvider = new LocalEnvironmentVariableProviderImpl();

        var persistentDataRootPath = variableProvider.HasVariable("TCTOS_DATA_ROOT")
            ? variableProvider.GetVariableValue("TCTOS_DATA_ROOT")
            : FixedPaths.DefaultPersistentRootPath;

        var logLevel = variableProvider.HasVariable("TCTOS_LOGLEVEL")
            ? Enum.Parse<LogLevel>(variableProvider.GetVariableValue("TCTOS_LOGLEVEL"), true)
            : LogLevel.Warning;

        var loggerFactory = LoggingSetup.CreateConsoleLoggerFactory(logLevel, LoggerColorBehavior.Default);

        var fileSystem = new LocalFileSystemImpl(
            loggerFactory.CreateLogger<LocalFileSystemImpl>(),
            persistentDataRootPath
        );

        var configuration = (await fileSystem.GetConfigurationAsync()).GetOrThrow()!;

        var container = new DiContainer();
        container
            .Add<IFileSystem>(fileSystem)
            .AddLazy(ILogger () => loggerFactory.CreateLogger("Console"))
            .AddLazy(INonPersistentStorage () => new LocalFileSystemNonPersistentStorageImpl(
                            loggerFactory.CreateLogger<LocalFileSystemNonPersistentStorageImpl>(),
                configuration.NonPersistentRoot
            ))
            .AddLazy(IUserInformationCollector () => new LocalUserInformationCollector())
            .AddLazy(ICommandRunner () => new LocalCommandRunnerImpl(loggerFactory.CreateLogger<LocalCommandRunnerImpl>()))
            .Add<Func<string, UnixSocketWriter>>(socketPath => new UnixSocketWriter(socketPath));

        var command = new BaseCommand(container);

        var parseResult = command.Parse(args);
        foreach (var error in parseResult.Errors)
            await System.Console.Error.WriteLineAsync(error.Message);
        if (parseResult.Errors.Count != 0)
            Environment.Exit(1);

        return await parseResult.InvokeAsync();
    }
}
