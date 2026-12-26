using Microsoft.Extensions.Logging;
using TCTOS.Abstractions;
using TCTOS.Abstractions.Data;
using TCTOS.Abstractions.Incus.DTOs;
using TCTOS.Common;
using TCTOS.Operations.Exceptions;

namespace TCTOS.Operations;

public static class SnapshotOperation
{
    public static Task<Result<Snapshot[]>> ListSnapshotsAsync(
        string containerName,
        ILogger logger,
        IIncusClient incusClient
    ) => RunCatchingAsync(async () =>
    {
        logger.LogDebug("Listing snapshots for container {ContainerName}", containerName);
        await EnsureContainerExistsAsync(containerName, incusClient);

        var snapshots = (await incusClient.GetSnapshotsAsync(containerName)).Metadata;

        logger.LogInformation("Container {ContainerName} has {SnapshotCount} snapshot(s)", containerName, snapshots.Length);
        return snapshots.Select(static s => new Snapshot(
            s.Name,
            s.CreatedAt,
            s.Stateful ?? false,
            // Incus reports -1 when the disk usage is unknown and the zero time when a snapshot never expires.
            s.Size is >= 0 ? s.Size : null,
            s.ExpiresAt is null or { Year: 1 } ? null : s.ExpiresAt
        )).ToArray();
    });

    public static Task<Result> CreateSnapshotAsync(
        string containerName,
        string snapshotName,
        ILogger logger,
        IIncusClient incusClient
    ) => RunCatchingAsync(async () =>
    {
        logger.LogDebug("Creating snapshot {SnapshotName} for container {ContainerName}", snapshotName, containerName);
        await EnsureContainerExistsAsync(containerName, incusClient);

        var existingSnapshotNames = (await incusClient.GetSnapshotsAsync(containerName)).Metadata.Select(static s => s.Name);
        if (existingSnapshotNames.Contains(snapshotName))
        {
            logger.LogWarning("Snapshot {SnapshotName} already exists for container {ContainerName}", snapshotName, containerName);
            throw new SnapshotAlreadyExistsException(containerName, snapshotName);
        }

        var response = await incusClient.CreateSnapshotAsync(containerName, new InstanceSnapshotsPost
        {
            Name = snapshotName
        });
        response.ThrowOnError();
        (await incusClient.WaitForOperationAsync(response.Operation!)).ThrowOnError();

        logger.LogInformation("Created snapshot {SnapshotName} for container {ContainerName}", snapshotName, containerName);
    });

    public static Task<Result> DeleteSnapshotAsync(
        string containerName,
        string snapshotName,
        ILogger logger,
        IIncusClient incusClient
    ) => RunCatchingAsync(async () =>
    {
        logger.LogDebug("Deleting snapshot {SnapshotName} of container {ContainerName}", snapshotName, containerName);
        await EnsureContainerExistsAsync(containerName, incusClient);
        await EnsureSnapshotExistsAsync(containerName, snapshotName, logger, incusClient);

        var response = await incusClient.DeleteSnapshotAsync(containerName, snapshotName);
        response.ThrowOnError();
        (await incusClient.WaitForOperationAsync(response.Operation!)).ThrowOnError();

        logger.LogInformation("Deleted snapshot {SnapshotName} of container {ContainerName}", snapshotName, containerName);
    });

    public static Task<Result> RestoreSnapshotAsync(
        string containerName,
        string snapshotName,
        ILogger logger,
        IIncusClient incusClient
    ) => RunCatchingAsync(async () =>
    {
        logger.LogDebug("Restoring snapshot {SnapshotName} of container {ContainerName}", snapshotName, containerName);
        await EnsureContainerExistsAsync(containerName, incusClient);
        await EnsureSnapshotExistsAsync(containerName, snapshotName, logger, incusClient);

        var response = await incusClient.RestoreSnapshotAsync(containerName, snapshotName);
        response.ThrowOnError();
        (await incusClient.WaitForOperationAsync(response.Operation!)).ThrowOnError();

        logger.LogInformation("Restored snapshot {SnapshotName} of container {ContainerName}", snapshotName, containerName);
    });

    private static async Task EnsureContainerExistsAsync(string containerName, IIncusClient incusClient)
    {
        var existingContainerNames
            = (await incusClient.GetContainersAsync()).Metadata.Select(static i => i.Name);

        if (!existingContainerNames.Contains(containerName))
            throw new NoSuchContainerException(containerName);
    }

    private static async Task EnsureSnapshotExistsAsync(
        string containerName,
        string snapshotName,
        ILogger logger,
        IIncusClient incusClient
    )
    {
        var existingSnapshotNames = (await incusClient.GetSnapshotsAsync(containerName)).Metadata.Select(static s => s.Name);

        if (!existingSnapshotNames.Contains(snapshotName))
        {
            logger.LogWarning("Snapshot {SnapshotName} does not exist for container {ContainerName}", snapshotName, containerName);
            throw new SnapshotNotFoundException(containerName, snapshotName);
        }
    }
}
