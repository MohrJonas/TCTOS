namespace TCTOS.Abstractions.Data;

public static class SocketMessageTypes
{
    public const string Launch = "launch";

    // Container lifetime
    public const string StartContainer = "startContainer";
    public const string StopContainer = "stopContainer";
    public const string ListContainers = "listContainers";
    public const string CreateContainer = "createContainer";
    public const string DeleteContainer = "deleteContainer";

    // Doctor
    public const string Doctor = "doctor";

    // Provisioning
    public const string ProvisionContainer = "provisionContainer";
    public const string SetProvisioningContent = "setProvision";
    public const string GetProvisioningContent = "getProvision";

    // Features
    public const string ListAllFeatures = "listFeatures";
    public const string ListContainerFeatures = "listContainerFeatures";
    public const string AddFeature = "addFeature";
    public const string RemoveFeature = "removeFeature";

    // Application export
    public const string ListExportedApplications = "listExportedApps";
    public const string ListExportableApplications = "listExportableApps";
    public const string ExportApplication = "exportApp";
    public const string UnexportApp = "unexportApp";

    //Binary export
    public const string ListExportedBinaries = "listExportedBinaries";
    public const string ListExportableBinaries = "listExportableBinaries";
    public const string ExportBinary = "exportBinary";
    public const string UnexportBinary = "unexportBinary";

    // Snapshots
    public const string CreateSnapshot = "createSnapshot";
    public const string ListSnapshots = "listSnapshots";
    public const string DeleteSnapshot = "deleteSnapshot";
    public const string RestoreSnapshot = "restoreSnapshot";

    // Network ACLs
    public const string ListNetworkAcls = "listNetworkAcls";
    public const string ShowNetworkAcl = "showNetworkAcl";
    public const string CreateNetworkAcl = "createNetworkAcl";
    public const string DeleteNetworkAcl = "deleteNetworkAcl";
    public const string AddNetworkAclRule = "addNetworkAclRule";
    public const string RemoveNetworkAclRule = "removeNetworkAclRule";
    public const string AttachNetworkAcls = "attachNetworkAcls";
    public const string DetachNetworkAcls = "detachNetworkAcls";
}
