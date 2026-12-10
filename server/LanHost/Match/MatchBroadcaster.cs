using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace PaiSho.LanHost.Match;

/// <summary>Fan-out match snapshots / rejections to connected WebSocket clients.</summary>
public sealed class MatchBroadcaster
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = null,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    private readonly ConcurrentDictionary<Guid, WebSocket> _sockets = new();

    public Guid Add(WebSocket socket)
    {
        var id = Guid.NewGuid();
        _sockets[id] = socket;
        return id;
    }

    public void Remove(Guid id) => _sockets.TryRemove(id, out _);

    public async Task BroadcastAsync(WsEnvelope envelope, CancellationToken ct = default)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(envelope, JsonOptions));
        foreach (var pair in _sockets.ToArray())
        {
            WebSocket socket = pair.Value;
            if (socket.State != WebSocketState.Open)
            {
                _sockets.TryRemove(pair.Key, out _);
                continue;
            }

            try
            {
                await socket.SendAsync(bytes, WebSocketMessageType.Text, true, ct);
            }
            catch
            {
                _sockets.TryRemove(pair.Key, out _);
            }
        }
    }

    public Task SendAsync(WebSocket socket, WsEnvelope envelope, CancellationToken ct = default)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(envelope, JsonOptions));
        return socket.SendAsync(bytes, WebSocketMessageType.Text, true, ct);
    }
}
