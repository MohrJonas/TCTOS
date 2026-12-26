using Microsoft.Extensions.Logging;
using TCTOS.Abstractions;
using TCTOS.Common;

namespace TCTOS.Operations;

public static class ProvisionContainerOperation
{
    public static Task<Result> ProvisionContainerAsync(
        string containerName,
        uint uid,
        uint gid,
        string provisionFileContent,
        ILogger logger,
        IContainerProvisioner provisioner
    ) => RunCatchingAsync(async () =>
    {
        Dictionary<string, string> variables = new()
        {
            { "TCTOS_GID", gid.ToString() },
            { "TCTOS_UID", uid.ToString() },
            { "ansible_python_interpreter", "auto_silent" }
        };

        logger.LogDebug("Variables are: {Variables}",
            string.Join(", ", variables.Select(v => v.Key + " => " + v.Value)));

        (await provisioner.ProvisionContainer(containerName, provisionFileContent, variables)).ThrowIfFailed();
    });
}
