// Original .NET 8--10 MIT illustration.
// Hardened WebSocket setup: AllowedOrigins CSWSH defense, KeepAliveTimeout (.NET 9/10),
// bounded fragment reassembly, and single-writer bounded Channel fanout.

using System.Buffers;
using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Threading.Channels;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Example.Realtime.Streaming;

internal static class WebSocketEndpointSetup
{
    public const int MaxMessageBytes = 64 * 1024;
    private static readonly HashSet<string> AllowedSubprotocols =
        new(StringComparer.Ordinal) { "events.v1" };

    public static void ConfigureAndMap(WebApplication app, PushSessionRegistry registry)
    {
        app.UseWebSockets(new WebSocketOptions
        {
            KeepAliveInterval = TimeSpan.FromSeconds(20),
            KeepAliveTimeout = TimeSpan.FromSeconds(10),
            AllowedOrigins = { "https://app.example.com" }
        });

        app.MapGet("/ws/events", async (HttpContext ctx, CancellationToken ct) =>
        {
            if (!ctx.WebSockets.IsWebSocketRequest)
            {
                return Results.BadRequest();
            }

            var protocol = ctx.WebSockets.WebSocketRequestedProtocols
                .FirstOrDefault(AllowedSubprotocols.Contains);
            if (protocol is null)
            {
                return Results.BadRequest();
            }

            using var socket = await ctx.WebSockets.AcceptWebSocketAsync(protocol);
            await using var session = new WebSocketSession(Guid.NewGuid().ToString("N"), socket);
            registry.Register(session);

            var writerTask = session.RunWriterAsync(ct);
            try
            {
                await ReadBoundedLoopAsync(socket, ct);
            }
            finally
            {
                registry.Remove(session.Id);
                session.CompleteOutbound();
                await writerTask;
            }

            return Results.Empty;
        })
        .RequireAuthorization();
    }

    private static async Task ReadBoundedLoopAsync(WebSocket socket, CancellationToken ct)
    {
        var rented = ArrayPool<byte>.Shared.Rent(4096);
        var message = new ArrayBufferWriter<byte>(4096);
        try
        {
            while (socket.State == WebSocketState.Open && !ct.IsCancellationRequested)
            {
                ValueWebSocketReceiveResult result = await socket.ReceiveAsync(rented.AsMemory(), ct);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    await socket.CloseOutputAsync(
                        result.CloseStatus ?? WebSocketCloseStatus.NormalClosure,
                        "Closing",
                        ct);
                    break;
                }

                if (checked(message.WrittenCount + result.Count) > MaxMessageBytes)
                {
                    await socket.CloseAsync(
                        WebSocketCloseStatus.MessageTooBig,
                        "Message exceeds limit.",
                        ct);
                    break;
                }

                message.Write(rented.AsSpan(0, result.Count));
                if (result.EndOfMessage)
                {
                    // Dispatch message.WrittenSpan here without retaining pooled memory.
                    message.Clear();
                }
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }
}

internal sealed class WebSocketSession(string sessionId, WebSocket socket) : IAsyncDisposable
{
    private readonly Channel<string> _outbound = Channel.CreateBounded<string>(
        new BoundedChannelOptions(64)
        {
            SingleReader = true,
            FullMode = BoundedChannelFullMode.DropOldest
        });

    public string Id { get; } = sessionId;

    public bool TryEnqueue(string payload) => _outbound.Writer.TryWrite(payload);
    public void CompleteOutbound() => _outbound.Writer.TryComplete();

    public async Task RunWriterAsync(CancellationToken ct)
    {
        try
        {
            await foreach (var message in _outbound.Reader.ReadAllAsync(ct))
            {
                if (socket.State != WebSocketState.Open)
                {
                    break;
                }

                var bytes = Encoding.UTF8.GetBytes(message);
                await socket.SendAsync(bytes, WebSocketMessageType.Text, endOfMessage: true, ct);
            }
        }
        finally
        {
            _outbound.Writer.TryComplete();
        }
    }

    public async ValueTask DisposeAsync()
    {
        _outbound.Writer.TryComplete();
        if (socket.State == WebSocketState.Open)
        {
            await socket.CloseOutputAsync(
                WebSocketCloseStatus.NormalClosure,
                "Shutdown",
                CancellationToken.None);
        }
    }
}

internal sealed class PushSessionRegistry
{
    private readonly ConcurrentDictionary<string, WebSocketSession> _sessions = new();

    public void Register(WebSocketSession session) => _sessions[session.Id] = session;
    public void Remove(string sessionId) => _sessions.TryRemove(sessionId, out _);

    public void Broadcast(string message)
    {
        foreach (var (_, session) in _sessions)
        {
            session.TryEnqueue(message);
        }
    }
}
