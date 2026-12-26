using System.Text.Json;
using Microsoft.Extensions.Logging;
using TCTOS.Abstractions;
using TCTOS.Abstractions.Incus.DTOs;
using TCTOS.Common;
using TCTOS.Operations.Exceptions;

namespace TCTOS.Operations;

public static class ContainerNetworkAclOperation
{
    private const string NicDeviceType = "nic";
    private const string AclsKey = "security.acls";
    private const string EgressActionKey = "security.acls.default.egress.action";
    private const string IngressActionKey = "security.acls.default.ingress.action";
    private const string DefaultAction = "allow";

    public static Task<Result> AttachAsync(
        string containerName,
        string[] aclNames,
        ILogger logger,
        IIncusClient incusClient
    ) => RunCatchingAsync(async () =>
    {
        logger.LogDebug("Attaching network ACLs {AclNames} to container {ContainerName}", aclNames, containerName);
        var instance = await GetInstanceAsync(containerName, incusClient);
        var nicNames = GetNicNames(instance, containerName);
        var incusNames = GetAttachedIncusNames(instance, nicNames[0]);

        foreach (var aclName in aclNames)
        {
            await NetworkAclOperation.GetAclAsync(aclName, incusClient);

            var incusName = NetworkAclOperation.ToIncusName(aclName);
            if (incusNames.Contains(incusName))
                throw new NetworkAclAlreadyAttachedException(containerName, aclName);

            incusNames.Add(incusName);
        }

        await WriteAttachedAclsAsync(containerName, instance, nicNames, incusNames, incusClient);

        logger.LogInformation("Attached network ACLs {AclNames} to container {ContainerName}", aclNames, containerName);
    });

    public static Task<Result> DetachAsync(
        string containerName,
        string[] aclNames,
        ILogger logger,
        IIncusClient incusClient
    ) => RunCatchingAsync(async () =>
    {
        logger.LogDebug("Detaching network ACLs {AclNames} from container {ContainerName}", aclNames, containerName);
        var instance = await GetInstanceAsync(containerName, incusClient);
        var nicNames = GetNicNames(instance, containerName);
        var incusNames = GetAttachedIncusNames(instance, nicNames[0]);

        foreach (var aclName in aclNames)
        {
            if (!incusNames.Remove(NetworkAclOperation.ToIncusName(aclName)))
                throw new NetworkAclNotAttachedException(containerName, aclName);
        }

        await WriteAttachedAclsAsync(containerName, instance, nicNames, incusNames, incusClient);

        logger.LogInformation("Detached network ACLs {AclNames} from container {ContainerName}", aclNames, containerName);
    });

    private static async Task<Instance> GetInstanceAsync(string containerName, IIncusClient incusClient)
    {
        var response = await incusClient.GetContainerAsync(containerName);
        if (response.ErrorCode == 404)
            throw new NoSuchContainerException(containerName);
        response.ThrowOnError();
        return response.Metadata;
    }

    private static string[] GetNicNames(Instance instance, string containerName)
    {
        var nicNames = instance.ExpandedDevices
            .Where(static kv => GetDeviceType(kv.Value) == NicDeviceType)
            .Select(static kv => kv.Key)
            .OrderBy(static name => name, StringComparer.Ordinal)
            .ToArray();

        if (nicNames.Length == 0)
            throw new NoNetworkInterfaceException(containerName);

        return nicNames;
    }

    private static List<string> GetAttachedIncusNames(Instance instance, string nicName)
    {
        var device = ToDevice(instance.ExpandedDevices[nicName]);
        if (!device.TryGetValue(AclsKey, out var value))
            return [];

        return (value.GetString() ?? "")
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .ToList();
    }

    private static async Task WriteAttachedAclsAsync(
        string containerName,
        Instance instance,
        string[] nicNames,
        List<string> incusNames,
        IIncusClient incusClient
    )
    {
        var devices = new Dictionary<string, object>(instance.Devices);
        foreach (var nicName in nicNames)
        {
            if (!devices.ContainsKey(nicName))
                devices[nicName] = instance.ExpandedDevices[nicName];

            var device = ToDevice(devices[nicName]);
            if (incusNames.Count == 0)
            {
                device.Remove(AclsKey);
                device.Remove(EgressActionKey);
                device.Remove(IngressActionKey);
            }
            else
            {
                device[AclsKey] = JsonSerializer.SerializeToElement(string.Join(",", incusNames));
                device[EgressActionKey] = JsonSerializer.SerializeToElement(DefaultAction);
                device[IngressActionKey] = JsonSerializer.SerializeToElement(DefaultAction);
            }
            devices[nicName] = device;
        }

        var put = instance.ToInstancePut();
        put.Devices = devices;

        var response = await incusClient.UpdateContainerAsync(containerName, put);
        response.ThrowOnError();
        (await incusClient.WaitForOperationAsync(response.Operation!)).ThrowOnError();
    }

    private static string? GetDeviceType(object device) =>
        ToDevice(device).TryGetValue("type", out var type) ? type.GetString() : null;

    private static Dictionary<string, JsonElement> ToDevice(object device) =>
        ToJsonElement(device).Deserialize<Dictionary<string, JsonElement>>() ?? [];

    private static JsonElement ToJsonElement(object value) =>
        value is JsonElement element ? element : JsonSerializer.SerializeToElement(value);
}
