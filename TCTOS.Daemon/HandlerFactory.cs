using TCTOS.Abstractions.Data;
using TCTOS.Common;
using TCTOS.Daemon.Handlers;
using TCTOS.Daemon.Handlers.Applications;
using TCTOS.Daemon.Handlers.Binaries;
using TCTOS.Daemon.Handlers.Container;
using TCTOS.Daemon.Handlers.Features;
using TCTOS.Daemon.Handlers.Network;
using TCTOS.Daemon.Handlers.Provision;

namespace TCTOS.Daemon;

public static class HandlerFactory
{
    public static IMessageHandler? GetHandlerByMessageType(string messageType, DiContainer container) => messageType switch
    {
        SocketMessageTypes.Launch => new LaunchHandler(container),
        SocketMessageTypes.StopContainer => new StopContainerHandler(container),
        SocketMessageTypes.StartContainer => new StartContainerHandler(container),
        SocketMessageTypes.ListContainers => new ListContainersHandler(container),
        SocketMessageTypes.CreateContainer => new CreateContainerHandler(container),
        SocketMessageTypes.DeleteContainer => new DeleteContainersHandler(container),
        SocketMessageTypes.CreateSnapshot => new CreateSnapshotHandler(container),
        SocketMessageTypes.ListSnapshots => new ListSnapshotsHandler(container),
        SocketMessageTypes.DeleteSnapshot => new DeleteSnapshotHandler(container),
        SocketMessageTypes.RestoreSnapshot => new RestoreSnapshotHandler(container),
        SocketMessageTypes.ProvisionContainer => new ProvisionContainerHandler(container),
        SocketMessageTypes.GetProvisioningContent => new GetProvisionContentHandler(container),
        SocketMessageTypes.SetProvisioningContent => new SetProvisionContentHandler(container),
        SocketMessageTypes.ListAllFeatures => new ListAllFeaturesHandler(container),
        SocketMessageTypes.ListContainerFeatures => new ListContainerFeaturesHandler(container),
        SocketMessageTypes.AddFeature => new AddFeatureHandler(container),
        SocketMessageTypes.RemoveFeature => new RemoveFeatureHandler(container),
        SocketMessageTypes.ListExportedApplications => new ListExportedApplicationsHandler(container),
        SocketMessageTypes.ExportApplication => new ExportApplicationHandler(container),
        SocketMessageTypes.ListExportableApplications => new ListExportableApplicationsHandler(container),
        SocketMessageTypes.UnexportApp => new UnExportApplicationHandler(container),
        SocketMessageTypes.ListNetworkAcls => new ListNetworkAclsHandler(container),
        SocketMessageTypes.ShowNetworkAcl => new ShowNetworkAclHandler(container),
        SocketMessageTypes.CreateNetworkAcl => new CreateNetworkAclHandler(container),
        SocketMessageTypes.DeleteNetworkAcl => new DeleteNetworkAclHandler(container),
        SocketMessageTypes.AddNetworkAclRule => new AddNetworkAclRuleHandler(container),
        SocketMessageTypes.RemoveNetworkAclRule => new RemoveNetworkAclRuleHandler(container),
        SocketMessageTypes.AttachNetworkAcls => new AttachNetworkAclsHandler(container),
        SocketMessageTypes.DetachNetworkAcls => new DetachNetworkAclsHandler(container),
        SocketMessageTypes.ExportBinary => new ExportBinaryHandler(container),
        SocketMessageTypes.ListExportableBinaries => new ListExportableBinariesHandler(container),
        SocketMessageTypes.Doctor => new DoctorHandler(container),
        _ => null
    };
}
