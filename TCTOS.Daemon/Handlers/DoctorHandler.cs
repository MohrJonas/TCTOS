using Microsoft.Extensions.Logging;
using TCTOS.Abstractions;
using TCTOS.Abstractions.Data;
using TCTOS.Common;
using TCTOS.Operations;

namespace TCTOS.Daemon.Handlers;

public sealed class DoctorHandler(DiContainer container) : IMessageHandler
{
    public Task<Result<SocketResponse>> HandleMessage(SocketMessage message) => RunCatchingAsync(async () =>
    {
        var logger = container.Get<ILogger>(); 
        var fileSystem = container.Get<IFileSystem>(); 
        var nonPersistentStorage = container.Get<INonPersistentStorage>(); 
        var userInformationCollector = container.Get<IUserInformationCollector>();
        var environmentVariableProvider = container.Get<IEnvironmentVariableProvider>(); 
        var commandRunner = container.Get<ICommandRunner>();
        var backgroundCommandRunner = container.Get<IBackgroundCommandRunner>();
        var incusClient = container.Get<IIncusClient>();
        var featureRunner = container.Get<IFeatureRunner>(); 
        var featureProvider = container.Get<IFeatureProvider>();

        logger.LogInformation("Handling doctor message");

        try
        {
            await DoctorOperation.RunAsync(
            logger,
            fileSystem,
            nonPersistentStorage,
            userInformationCollector,
            environmentVariableProvider,
            commandRunner,
            backgroundCommandRunner,
            incusClient,
            featureRunner,
            featureProvider
            );

            return new SocketResponse();
        }
            catch(Exception e)
        {
            return new SocketResponse(error: e.Message);   
        }
    });
}