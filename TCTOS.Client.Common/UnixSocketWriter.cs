using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using TCTOS.Abstractions.Data;

namespace TCTOS.Client.Common;

public sealed class UnixSocketWriter(string socketPath)
{
    private async Task<string> WriteInternalAsync(SocketMessage message)
    {
        using var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        await socket.ConnectAsync(new UnixDomainSocketEndPoint(socketPath));
        await socket.SendAsync(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message)));

        // The daemon closes the connection after writing its reply, so read until end of stream.
        using var reply = new MemoryStream();
        var buffer = new byte[8192];
        int bytesRead;
        while ((bytesRead = await socket.ReceiveAsync(buffer)) > 0)
            reply.Write(buffer, 0, bytesRead);

        return Encoding.UTF8.GetString(reply.ToArray());
    }

    public async Task<SocketResponse> WriteAsync(SocketMessage message)
        => JsonSerializer.Deserialize<SocketResponse>(await WriteInternalAsync(message))!;

    public async Task<SocketResponse<TData>> WriteAsync<TData>(SocketMessage message) where TData : class
        => JsonSerializer.Deserialize<SocketResponse>(await WriteInternalAsync(message))!.Into<TData>();
}
