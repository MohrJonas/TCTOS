using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Mime;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using TCTOS.Abstractions;
using TCTOS.Abstractions.Incus;
using TCTOS.Abstractions.Incus.DTOs;
using TCTOS.Abstractions.Incus.Response;

namespace TCTOS.Impls.Local;

public sealed class LocalUnixSocketIncusClient : IIncusClient
{
    private readonly SocketsHttpHandler _socketHandler = new()
    {
        ConnectCallback = async (_, _) =>
        {
            var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.IP);
            var endpoint = new UnixDomainSocketEndPoint("/var/lib/incus/unix.socket");
            await socket.ConnectAsync(endpoint);
            return new NetworkStream(socket, true);
        }
    };

    private readonly ILogger<LocalUnixSocketIncusClient> _logger;

    private readonly HttpClient _httpClient;

    // Waiting on an operation blocks until the instance command exits, which can take arbitrarily long.
    private readonly HttpClient _waitHttpClient;

    public LocalUnixSocketIncusClient(ILogger<LocalUnixSocketIncusClient>? logger = null)
    {
        _logger = logger ?? NullLogger<LocalUnixSocketIncusClient>.Instance;
        _httpClient = new HttpClient(_socketHandler);
        _waitHttpClient = new HttpClient(_socketHandler) { Timeout = Timeout.InfiniteTimeSpan };
    }

    private readonly JsonSerializerOptions _jsonSerializerOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public Task<ResponseBase> StartContainerAsync(string containerName)
    {
        return DoHttpRequest(
            $"/1.0/instances/{containerName}/state",
            HttpMethod.Put,
            MediaTypeNames.Application.Json,
            new InstanceStatePut
            {
                Action = "start",
                Force = false,
                Stateful = false,
                Timeout = 120
            }
        );
    }

    public Task<ResponseBase> StopContainerAsync(string containerName)
    {
        return DoHttpRequest(
            $"/1.0/instances/{containerName}/state",
            HttpMethod.Put,
            MediaTypeNames.Application.Json,
            new InstanceStatePut
            {
                Action = "stop",
                Force = false,
                Stateful = false,
                Timeout = 120
            }
        );
    }

    public Task<ResponseBase<Instance[]>> GetContainersAsync()
    {
        return DoHttpRequest<Instance[]>("/1.0/instances?recursion=1");
    }

    public Task<ResponseBase<string[]>> GetContainerNamesAsync()
    {
        return DoHttpRequest<string[]>("/1.0/instances");
    }

    public Task<ResponseBase<Image[]>> GetImagesAsync()
    {
        return DoHttpRequest<Image[]>("/1.0/images?recursion=1");
    }

    public Task<ResponseBase> UpdateContainerPartiallyAsync(string containerName, InstancePut changes)
    {
        return DoHttpRequest(
            $"/1.0/instances/{containerName}",
            HttpMethod.Patch,
            MediaTypeNames.Application.Json,
            changes
        );
    }

    public Task<ResponseBase> UpdateContainerAsync(string containerName, InstancePut changes)
    {
        return DoHttpRequest(
            $"/1.0/instances/{containerName}",
            HttpMethod.Put,
            MediaTypeNames.Application.Json,
            changes
        );
    }

    public Task<ResponseBase> CreateContainerAsync(InstancesPost containerParameters)
    {
        return DoHttpRequest(
            "/1.0/instances",
            HttpMethod.Post,
            MediaTypeNames.Application.Json,
            containerParameters
        );
    }

    public Task<ResponseBase<Instance>> GetContainerAsync(string containerName)
    {
        return DoHttpRequest<Instance>($"/1.0/instances/{containerName}");
    }

    public Task<ResponseBase<InstanceState>> GetContainerStateAsync(string containerName)
    {
        return DoHttpRequest<InstanceState>($"/1.0/instances/{containerName}/state");
    }

    public Task<ResponseBase<Image>> GetImageAsync(string fingerprint)
    {
        return DoHttpRequest<Image>($"/1.0/images/{fingerprint}");
    }

    public async Task<OperationWaitResponse> WaitForOperationAsync(string operationUrl)
    {
        _logger.LogDebug("Waiting for operation {OperationUrl}", operationUrl);
        var request = CreateRequestMessage($"{operationUrl}/wait");
        var response = await _waitHttpClient.SendAsync(request);
        LogUnsuccessfulResponse(request, response);
        return (await response.Content.ReadFromJsonAsync<OperationWaitResponse>())!;
    }

    public Task<ResponseBase> RunCommand(string containerName, string command, uint uid, uint gid, string[]? args = null,
        Dictionary<string, object>? env = null, string? cwd = null, bool recordOutput = false)
    {
        return DoHttpRequest($"/1.0/instances/{containerName}/exec", HttpMethod.Post, MediaTypeNames.Application.Json,
            new InstanceExecPost
            {
                Command = [command, .. args ?? []],
                Environment = env?.Select(pair => KeyValuePair.Create(pair.Key, pair.Value.ToString()!)).ToDictionary(),
                Cwd = "/",
                Group = (int?)gid,
                User = (int?)uid,
                RecordOutput = recordOutput
            });
    }

    public Task<ResponseBase> DeleteContainerAsync(string containerName)
        => DoHttpRequest($"/1.0/instances/{containerName}", HttpMethod.Delete);

    public Task<ResponseBase<InstanceSnapshot[]>> GetSnapshotsAsync(string containerName)
    {
        return DoHttpRequest<InstanceSnapshot[]>($"/1.0/instances/{containerName}/snapshots?recursion=1");
    }

    public Task<ResponseBase> CreateSnapshotAsync(string containerName, InstanceSnapshotsPost snapshot)
    {
        return DoHttpRequest(
            $"/1.0/instances/{containerName}/snapshots",
            HttpMethod.Post,
            MediaTypeNames.Application.Json,
            snapshot
        );
    }

    public Task<ResponseBase> DeleteSnapshotAsync(string containerName, string snapshotName)
    {
        return DoHttpRequest(
            $"/1.0/instances/{containerName}/snapshots/{Uri.EscapeDataString(snapshotName)}",
            HttpMethod.Delete
        );
    }

    public Task<ResponseBase> RestoreSnapshotAsync(string containerName, string snapshotName)
    {
        return DoHttpRequest(
            $"/1.0/instances/{containerName}",
            HttpMethod.Put,
            MediaTypeNames.Application.Json,
            new InstancePut
            {
                Restore = snapshotName,
                Stateful = false
            }
        );
    }

    public async Task<InstanceFileResponse?> GetInstanceFileAsync(string containerName, string containerPath)
    {
        var request = CreateRequestMessage(
            $"/1.0/instances/{containerName}/files?path={Uri.EscapeDataString(containerPath)}"
        );
        using var response = await _httpClient.SendAsync(request);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            _logger.LogDebug("File {ContainerPath} was not found in {ContainerName}", containerPath, containerName);
            return null;
        }
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError(
                "Reading {ContainerPath} from {ContainerName} failed with status {StatusCode}",
                containerPath,
                containerName,
                (int)response.StatusCode
            );
            (await response.Content.ReadFromJsonAsync<ResponseBase>())?.ThrowOnError();
            throw new IncusClientException(
                $"Reading {containerPath} from {containerName} failed with HTTP {(int)response.StatusCode}"
            );
        }

        var type = GetIncusHeader(response, "X-Incus-Type") switch
        {
            "file" => InstanceFileType.File,
            "symlink" => InstanceFileType.Symlink,
            "directory" => InstanceFileType.Directory,
            var other => throw new IncusClientException($"Unknown file type '{other}' for {containerPath}")
        };
        _logger.LogDebug(
            "Reading {FileType} {ContainerPath} from {ContainerName}",
            type,
            containerPath,
            containerName
        );
        var uid = int.Parse(GetIncusHeader(response, "X-Incus-Uid"));
        var gid = int.Parse(GetIncusHeader(response, "X-Incus-Gid"));
        var mode = Convert.ToInt32(GetIncusHeader(response, "X-Incus-Mode"), 8);
        var modified = ParseIncusModified(GetIncusHeader(response, "X-Incus-Modified"));

        if (type == InstanceFileType.Directory)
        {
            var listing = (await response.Content.ReadFromJsonAsync<ResponseBase<string[]>>())!;
            listing.ThrowOnError();
            return new InstanceFileResponse(type, uid, gid, mode, modified, [], listing.Metadata);
        }

        var content = await response.Content.ReadAsByteArrayAsync();
        return new InstanceFileResponse(type, uid, gid, mode, modified, content, []);
    }

    public async Task<string> GetRawTextAsync(string apiPath)
    {
        var request = CreateRequestMessage(apiPath);
        using var response = await _httpClient.SendAsync(request);
        LogUnsuccessfulResponse(request, response);
        if (!response.IsSuccessStatusCode)
            throw new IncusClientException($"Reading {apiPath} failed with HTTP {(int)response.StatusCode}");
        return await response.Content.ReadAsStringAsync();
    }

    private static string GetIncusHeader(HttpResponseMessage response, string name)
    {
        if (!response.Headers.TryGetValues(name, out var values))
            throw new IncusClientException($"Incus response is missing the {name} header");
        return values.First();
    }

    // Incus sends Go's time.String() output, which trims trailing zeros from the fraction.
    private static readonly Regex IncusModifiedRegex = new(
        @"^(\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2})(?:\.(\d{1,9}))? \+0000 UTC$"
    );

    private static DateTime ParseIncusModified(string value)
    {
        var match = IncusModifiedRegex.Match(value);
        if (!match.Success)
            throw new IncusClientException($"Unsupported X-Incus-Modified format '{value}'");

        var seconds = DateTime.ParseExact(
            match.Groups[1].Value,
            "yyyy-MM-dd HH:mm:ss",
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal
        );
        if (!match.Groups[2].Success)
            return seconds;

        // DateTime has 100 ns ticks; digits beyond the seventh are dropped.
        var ticks = long.Parse(match.Groups[2].Value.PadRight(7, '0')[..7], CultureInfo.InvariantCulture);
        return seconds.AddTicks(ticks);
    }

    private Uri CreateUriFromPath(string path)
    {
        return new Uri($"http://ignored{path}");
    }

    public Task<ResponseBase<NetworkAcl[]>> GetNetworkAclsAsync()
    {
        return DoHttpRequest<NetworkAcl[]>("/1.0/network-acls?recursion=1");
    }

    public Task<ResponseBase<NetworkAcl>> GetNetworkAclAsync(string aclName)
    {
        return DoHttpRequest<NetworkAcl>($"/1.0/network-acls/{Uri.EscapeDataString(aclName)}");
    }

    public Task<ResponseBase> CreateNetworkAclAsync(NetworkAclsPost acl)
    {
        return DoHttpRequest("/1.0/network-acls", HttpMethod.Post, MediaTypeNames.Application.Json, acl);
    }

    public Task<ResponseBase> UpdateNetworkAclAsync(string aclName, NetworkAclPut acl)
    {
        return DoHttpRequest(
            $"/1.0/network-acls/{Uri.EscapeDataString(aclName)}",
            HttpMethod.Put,
            MediaTypeNames.Application.Json,
            acl
        );
    }

    public Task<ResponseBase> DeleteNetworkAclAsync(string aclName)
        => DoHttpRequest($"/1.0/network-acls/{Uri.EscapeDataString(aclName)}", HttpMethod.Delete);

    public Task<ResponseBase<Network[]>> GetNetworksAsync()
    {
        return DoHttpRequest<Network[]>("/1.0/networks?recursion=1");
    }

    private HttpRequestMessage CreateRequestMessage(
        string path,
        HttpMethod? method = null,
        string? contentType = null,
        object? body = null
    )
    {
        var request = new HttpRequestMessage
        {
            RequestUri = CreateUriFromPath(path),
            Method = method ?? HttpMethod.Get,
            Version = HttpVersion.Version11
        };
        if (body != null)
            request.Content = JsonContent.Create(
                body!,
                new MediaTypeHeaderValue(contentType ?? MediaTypeNames.Application.Json),
                _jsonSerializerOptions
            );
        _logger.LogTrace("Created {HttpMethod} request for {RequestPath}", request.Method, path);
        return request;
    }

    private void LogUnsuccessfulResponse(HttpRequestMessage request, HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode)
            return;
        _logger.LogWarning(
            "Request {HttpMethod} {RequestPath} returned status {StatusCode}",
            request.Method,
            request.RequestUri?.PathAndQuery,
            (int)response.StatusCode
        );
    }

    private async Task<ResponseBase> DoHttpRequest(
        string path,
        HttpMethod? method = null,
        string? contentType = null,
        object? body = null)
    {
        var request = CreateRequestMessage(path, method, contentType, body);
        var response = await _httpClient.SendAsync(request);
        LogUnsuccessfulResponse(request, response);
        return (await response.Content.ReadFromJsonAsync<ResponseBase>())!;
    }

    private async Task<ResponseBase<TData>> DoHttpRequest<TData>(
        string path,
        HttpMethod? method = null,
        string? contentType = null,
        object? body = null
    )
    {
        var request = CreateRequestMessage(path, method, contentType, body);
        var response = await _httpClient.SendAsync(request);
        LogUnsuccessfulResponse(request, response);
        return (await response.Content.ReadFromJsonAsync<ResponseBase<TData>>())!;
    }
}
