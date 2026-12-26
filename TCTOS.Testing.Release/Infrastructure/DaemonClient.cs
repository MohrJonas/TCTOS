using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using TCTOS.Abstractions.Data;

namespace TCTOS.Testing.Release.Infrastructure;

public sealed record DaemonReply(string Raw, bool TimedOut, SocketResponse? Response)
{
    public bool HasReply => Raw.Length > 0;

    public TData? DataAs<TData>() where TData : class
    {
        if (Response?.Data is not { } data)
        {
            return null;
        }

        if (data.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
        {
            return null;
        }

        try
        {
            return data.Deserialize<TData>(DaemonClient.JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

public sealed class DaemonClient(string socketPath)
{
    public static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public Task<DaemonReply> SendAsync(SocketMessage message, TimeSpan timeout)
        => SendRawAsync(JsonSerializer.Serialize<SocketMessage>(message), timeout);

    public async Task<DaemonReply> SendRawAsync(string payload, TimeSpan timeout)
    {
        var received = new MemoryStream();
        var timedOut = false;

        using var cts = new CancellationTokenSource(timeout);
        try
        {
            using var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            await socket.ConnectAsync(new UnixDomainSocketEndPoint(socketPath), cts.Token);

            var bytes = Encoding.UTF8.GetBytes(payload);
            var sent = 0;
            while (sent < bytes.Length)
            {
                sent += await socket.SendAsync(bytes.AsMemory(sent), SocketFlags.None, cts.Token);
            }

            socket.Shutdown(SocketShutdown.Send);

            var chunk = new byte[4096];
            while (true)
            {
                var read = await socket.ReceiveAsync(chunk.AsMemory(), SocketFlags.None, cts.Token);
                if (read == 0)
                {
                    break;
                }

                received.Write(chunk, 0, read);
            }
        }
        catch (OperationCanceledException)
        {
            timedOut = true;
        }

        var raw = Encoding.UTF8.GetString(received.ToArray());
        ReleaseLog.Write("daemon", $"-> {payload}{Environment.NewLine}<- {(timedOut ? "TIMEOUT" : raw)}");
        return new DaemonReply(raw, timedOut, Parse(raw));
    }

    private static SocketResponse? Parse(string raw)
    {
        if (raw.Length == 0)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<SocketResponse>(raw, JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
