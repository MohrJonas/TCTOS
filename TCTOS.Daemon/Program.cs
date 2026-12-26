using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;
using TCTOS.Abstractions;
using TCTOS.Abstractions.Data;
using TCTOS.Common;
using TCTOS.Features.Abstractions;
using TCTOS.Impls.Local;

namespace TCTOS.Daemon;

internal static class Program
{
    private static async Task Main()
    {
        var variableProvider = new LocalEnvironmentVariableProviderImpl();

        var persistentDataRootPath = variableProvider.HasVariable("TCTOS_DATA_ROOT")
            ? variableProvider.GetVariableValue("TCTOS_DATA_ROOT")
            : FixedPaths.DefaultPersistentRootPath;

        var socketPath = variableProvider.HasVariable("TCTOS_SOCKET_PATH")
            ? variableProvider.GetVariableValue("TCTOS_SOCKET_PATH")
            : FixedPaths.DefaultSocketPath;

        var logLevel = variableProvider.HasVariable("TCTOS_LOGLEVEL")
            ? Enum.Parse<LogLevel>(variableProvider.GetVariableValue("TCTOS_LOGLEVEL"), true)
            : LogLevel.Trace;

        var loggerFactory = LoggingSetup.CreateConsoleLoggerFactory(logLevel, LoggerColorBehavior.Enabled);

        var logger = loggerFactory.CreateLogger("Daemon");
        logger.LogDebug("Base dir: {BaseDirectory}", AppContext.BaseDirectory);
        logger.LogDebug("B.dll location: {AssemblyLocation}", typeof(FeatureContext).Assembly.Location);

        var cancellationTokenSource = new CancellationTokenSource();
        PosixSignalRegistration.Create(PosixSignal.SIGINT, ctx =>
        {
            ctx.Cancel = true;
            cancellationTokenSource.Cancel();
        });

        var fileSystem = new LocalFileSystemImpl(
            loggerFactory.CreateLogger<LocalFileSystemImpl>(),
            persistentDataRootPath
        );

        var configuration = (await fileSystem.GetConfigurationAsync()).GetOrThrow()!;

        var container = new DiContainer();
        container
            .Add<IFileSystem>(fileSystem)
            .AddLazy(ILogger () => loggerFactory.CreateLogger("Daemon"))
            .AddLazy(IIncusClient () => new LocalUnixSocketIncusClient(loggerFactory.CreateLogger<LocalUnixSocketIncusClient>()))
            .AddLazy(IContainerProvisioner () =>
                            new AnsibleContainerProvisionerImpl(
                                                            loggerFactory.CreateLogger<AnsibleContainerProvisionerImpl>(),
                                                            container.Get<ICommandRunner>(),
                                                            persistentDataRootPath
                                                        ))
            .AddLazy(IFeatureRunner () => new CSharpFeatureRunner(loggerFactory))
            .AddLazy(IEnvironmentVariableProvider () => new LocalEnvironmentVariableProviderImpl())
            .AddLazy(INonPersistentStorage () => new LocalFileSystemNonPersistentStorageImpl(
                            loggerFactory.CreateLogger<LocalFileSystemNonPersistentStorageImpl>(),
                configuration.NonPersistentRoot
            ))
            .AddLazy(IUserInformationCollector () => new LocalUserInformationCollector())
            .AddLazy(ICommandRunner () => new LocalCommandRunnerImpl(loggerFactory.CreateLogger<LocalCommandRunnerImpl>()))
            .AddLazy(IFeatureProvider () => new DllFeatureProvider(loggerFactory.CreateLogger<DllFeatureProvider>(), persistentDataRootPath))
            .AddLazy(IBackgroundCommandRunner () => new SystemdBackgroundCommandRunner(loggerFactory.CreateLogger<SystemdBackgroundCommandRunner>()))
            .AddLazy(IIncusFileSystem () => new IncusFileSystem(loggerFactory.CreateLogger<IncusFileSystem>(), container.Get<IIncusClient>()))
            .AddLazy(IComputer () => new LocalComputerImpl(loggerFactory.CreateLogger<LocalComputerImpl>(), persistentDataRootPath));

        using var socketListener =
            new LocalUnixSocketListener(socketPath, loggerFactory.CreateLogger<LocalUnixSocketListener>());

        socketListener.OnMessage += message =>
        {
            logger.LogDebug("Running socket message handler");
            var task = HandleMessage(message, container, logger);
            task.Wait(cancellationTokenSource.Token);
            logger.LogTrace("Handler result is {Result}", task.Result);
            return task.Result;
        };
        await socketListener.ListenAsync(cancellationTokenSource.Token);

        await ShutdownContainers(container);
    }

    private static async Task<object?> HandleMessage(SocketMessage message, DiContainer container, ILogger logger)
    {
        logger.LogTrace("Getting message handler from factory");
        var messageHandler = HandlerFactory.GetHandlerByMessageType(message.MessageType, container);
        logger.LogTrace("Message handler is {Handler}", messageHandler);
        if (messageHandler == null)
        {
            logger.LogWarning("No handler for message type {MessageType} found", message.MessageType);
            return new SocketResponse(error: $"No handler for message type {message.MessageType}");
        }

        logger.LogTrace("Running message handler");
        var messageResult = await messageHandler.HandleMessage(message);
        logger.LogTrace("Message handler result is {Result}", messageResult);
        if (!messageResult.HasFailed)
            return messageResult.GetOrThrow();

        logger.LogError(messageResult.Exception!, "Message handler for {MessageType} failed", message.MessageType);
        return new SocketResponse(error: messageResult.Exception!.Message);
    }

    private static async Task ShutdownContainers(DiContainer container)
    {
        var logger = container.Get<ILogger>();
        var client = container.Get<IIncusClient>();
        var instancesResult = await client.GetContainersAsync();
        if (instancesResult.IsError())
        {
            logger.LogError("Error getting instances: {Error}", instancesResult.Error);
            return;
        }

        var instances = instancesResult.Metadata;
        foreach (var instance in instances)
        {
            logger.LogInformation("Stopping container: {ContainerName}", instance.Name);
            var stopResult = await client.StopContainerAsync(instance.Name);
            if (stopResult.IsError())
            {
                logger.LogError("Error stopping container {ContainerName}: {Error}", instance.Name, stopResult.Error);
                return;
            }

            var waitResult = await client.WaitForOperationAsync(stopResult.Operation!);
            if (!waitResult.IsError()) continue;
            logger.LogError(
                "Error waiting for container {ContainerName} to stop: {Error}",
                instance.Name,
                waitResult.ErrorMessage
            );
            return;
        }
        logger.LogInformation("Shutdown completed");
    }
}
