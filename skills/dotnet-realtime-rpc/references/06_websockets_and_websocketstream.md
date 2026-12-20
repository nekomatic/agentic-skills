# 06: Raw WebSockets, .NET 10 WebSocketStream & Fanout (.NET 8--10)

- **Side**: Server + Client (`S+C`)
- **Upstream Baseline**: `AArnott/Nerdbank.Streams` (`main @ ad92bde`, MIT), `kerryjiang/SuperSocket` (`master @ 58406a9`, Apache-2.0)

## Contents

- [1. Choosing WebSocketStream vs Classic WebSocket vs SignalR](#1-choosing-websocketstream-vs-classic-websocket-vs-signalr)
- [2. Server Accept Lifecycle & .NET 10 WebSocketStream](#2-server-accept-lifecycle--net-10-websocketstream)
- [3. Adapting WebSocket to IDuplexPipe (UsePipe)](#3-adapting-websocket-to-iduplexpipe-usepipe)
- [4. Multi-Session Push Fanout (Single Writer per Socket)](#4-multi-session-push-fanout-single-writer-per-socket)
- [5. ClientWebSocket & Bounded Fragment Reassembly](#5-clientwebsocket--bounded-fragment-reassembly)
- [6. Origin CSWSH, Subprotocols, KeepAlive & Hardening Diffs](#6-origin-cswsh-subprotocols-keepalive--hardening-diffs)

## 1. Choosing WebSocketStream vs Classic WebSocket vs SignalR

| Option | Apply When | Do NOT Apply When | Trade-Off |
| --- | --- | --- | --- |
| `.NET 10` `WebSocketStream` | Custom binary/text stream protocols on `.NET 10` | Pub/sub groups, reconnect, typed RPC | Eliminates manual `ArraySegment` receive loops |
| Classic `WebSocket` (`ReceiveAsync`) | `.NET 8/9` apps or strict message-boundary control | Standard browser notifications | Must handle `EndOfMessage`, close handshake, fragmentation |
| SignalR (`Hub<TClient>`) | Browser/C# pub/sub with groups, reconnect, backplane | Third-party raw binary wire format | Built-in protocol and horizontal scale-out |

## 2. Server Accept Lifecycle & .NET 10 WebSocketStream

WebSockets **bypass CORS** in browsers. Always configure explicit
`WebSocketOptions.AllowedOrigins`, enforce authentication before
`AcceptWebSocketAsync`, set `KeepAliveInterval` and `.NET 9/10`
`KeepAliveTimeout`, and complete the RFC 6455 close handshake via
`CloseOutputAsync`.

```csharp
using System.Net.WebSockets;
using System.Text;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();
app.UseWebSockets(new WebSocketOptions
{
    KeepAliveInterval = TimeSpan.FromSeconds(20),
    KeepAliveTimeout = TimeSpan.FromSeconds(10),
    AllowedOrigins = { "https://app.example.com" }
});

app.MapGet("/ws/echo", async (HttpContext ctx, CancellationToken ct) =>
{
    if (!ctx.WebSockets.IsWebSocketRequest)
        return Results.BadRequest();

    using var socket = await ctx.WebSockets.AcceptWebSocketAsync();
    await using var stream = WebSocketStream.Create(
        socket,
        WebSocketMessageType.Text,
        ownsWebSocket: false);

    using var reader = new StreamReader(stream, Encoding.UTF8);
    await using var writer = new StreamWriter(stream, Encoding.UTF8) { AutoFlush = true };

    string? line;
    while ((line = await reader.ReadLineAsync(ct)) is not null)
    {
        if (line.Length > 16 * 1024)
        {
            await socket.CloseAsync(WebSocketCloseStatus.MessageTooBig, "Line too large.", ct);
            break;
        }
        await writer.WriteLineAsync(line.AsMemory(), ct);
    }

    return Results.Empty;
})
.RequireAuthorization();
```

## 3. Adapting WebSocket to IDuplexPipe (UsePipe)

Use `Nerdbank.Streams` `socket.UsePipe()` so one framing parser works
identically across TCP, Kestrel `ConnectionHandler`, Named Pipes, and
WebSockets. Remember `UsePipe()` is a byte pipe without message boundaries --
add length-prefix or delimiter framing if boundaries matter.

```csharp
using System.Buffers;
using System.IO.Pipelines;
using System.Net.WebSockets;
using Nerdbank.Streams;

public static async Task PumpWebSocketPipeAsync(WebSocket socket, CancellationToken ct)
{
    const long maxBufferedFrame = 64 * 1024;
    IDuplexPipe pipe = socket.UsePipe();

    try
    {
        while (!ct.IsCancellationRequested)
        {
            ReadResult read = await pipe.Input.ReadAsync(ct);
            ReadOnlySequence<byte> buffer = read.Buffer;

            if (buffer.Length > maxBufferedFrame)
            {
                await socket.CloseAsync(WebSocketCloseStatus.MessageTooBig, "Frame limit exceeded.", ct);
                break;
            }

            foreach (var segment in buffer)
            {
                await pipe.Output.WriteAsync(segment, ct);
            }

            pipe.Input.AdvanceTo(buffer.End);
            if (read.IsCompleted) break;
        }
    }
    finally
    {
        await pipe.Input.CompleteAsync();
        await pipe.Output.CompleteAsync();
    }
}
```

## 4. Multi-Session Push Fanout (Single Writer per Socket)

Never call `WebSocket.SendAsync` concurrently from multiple threads or await
direct sends inside a broadcast loop where one slow peer stalls everyone. Give
each session a bounded `Channel<string>` drained by one dedicated writer task.

```csharp
using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Threading.Channels;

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

    public async Task RunWriterAsync(CancellationToken ct)
    {
        try
        {
            await foreach (var message in _outbound.Reader.ReadAllAsync(ct))
            {
                if (socket.State != WebSocketState.Open) break;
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
            await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "Shutdown", CancellationToken.None);
        }
        socket.Dispose();
    }
}

internal sealed class PushHub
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
```

## 5. ClientWebSocket & Bounded Fragment Reassembly

Use `ValueWebSocketReceiveResult`, `ArrayPool<byte>.Shared` (returned in
`finally`), and an `ArrayBufferWriter<byte>` with `checked` cumulative byte
checks until `result.EndOfMessage` is `true`.

```csharp
using System.Buffers;
using System.Net.WebSockets;
using System.Text;

public static async Task RunClientAsync(Uri serverUri, string bearerToken, CancellationToken ct)
{
    const int maxMessageBytes = 64 * 1024;
    using var client = new ClientWebSocket();
    client.Options.KeepAliveInterval = TimeSpan.FromSeconds(20);
    client.Options.KeepAliveTimeout = TimeSpan.FromSeconds(10);
    client.Options.SetRequestHeader("Authorization", $"Bearer {bearerToken}");

    await client.ConnectAsync(serverUri, ct);

    byte[] rented = ArrayPool<byte>.Shared.Rent(4096);
    var message = new ArrayBufferWriter<byte>(4096);
    try
    {
        while (client.State == WebSocketState.Open && !ct.IsCancellationRequested)
        {
            ValueWebSocketReceiveResult result = await client.ReceiveAsync(rented.AsMemory(), ct);
            if (result.MessageType == WebSocketMessageType.Close)
            {
                await client.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "Ack", ct);
                break;
            }

            if (checked(message.WrittenCount + result.Count) > maxMessageBytes)
            {
                await client.CloseAsync(WebSocketCloseStatus.MessageTooBig, "Too large", ct);
                throw new InvalidDataException("WebSocket message exceeded cap.");
            }

            message.Write(rented.AsSpan(0, result.Count));
            if (result.EndOfMessage)
            {
                var text = Encoding.UTF8.GetString(message.WrittenSpan);
                Console.WriteLine(text);
                message.Clear();
            }
        }
    }
    finally
    {
        ArrayPool<byte>.Shared.Return(rented);
    }
}
```

## 6. Origin CSWSH, Subprotocols, KeepAlive & Hardening Diffs

Match requested subprotocols strictly against a server-side allowlist rather
than echoing attacker-chosen protocol strings:

```csharp
var allowedSubprotocols = new HashSet<string>(StringComparer.Ordinal) { "orders.v1" };
var selectedProtocol = ctx.WebSockets.WebSocketRequestedProtocols
    .FirstOrDefault(allowedSubprotocols.Contains);
if (selectedProtocol is null)
{
    ctx.Response.StatusCode = StatusCodes.Status400BadRequest;
    return;
}
using var socket = await ctx.WebSockets.AcceptWebSocketAsync(selectedProtocol);
```

| Risk | Anti-Pattern | Hardened Pattern | Impact |
| --- | --- | --- | --- |
| CSWSH | Cookie auth with default `UseWebSockets()` | Explicit HTTPS `WebSocketOptions.AllowedOrigins` | `[-]` -> `[+]` |
| Memory DoS | Unbounded `MemoryStream` loop on `EndOfMessage` | `checked` cumulative byte cap + `MessageTooBig` (1009) | `[-]` -> `[+]` |
| Race crash | Concurrent `ws.SendAsync` from multiple threads | Single-reader bounded `Channel<T>` writer | `[-]` -> `[+]` |
| Half-open leak | `KeepAliveInterval = InfiniteTimeSpan` | Finite `KeepAliveInterval` + `KeepAliveTimeout` | `[-]` -> `[+]` |
| Subprotocol spoof | Echoing `WebSocketRequestedProtocols.FirstOrDefault()` | Server-side allowlist match | `[-]` -> `[+]` |

```diff
- do {
-     res = await ws.ReceiveAsync(buf, ct);
-     ms.Write(buf, 0, res.Count);
- } while (!res.EndOfMessage); // Unbounded OOM DoS!
+ long total = 0;
+ do {
+     res = await ws.ReceiveAsync(buf, ct);
+     if (res.MessageType == WebSocketMessageType.Close) return;
+     total = checked(total + res.Count);
+     if (total > MaxMessageBytes) {
+         await ws.CloseAsync(WebSocketCloseStatus.MessageTooBig, "Frame too large.", ct);
+         return;
+     }
+     writer.Write(buf.AsSpan(0, res.Count));
+ } while (!res.EndOfMessage);
```

- [ ] `WebSocketOptions.AllowedOrigins` lists exact HTTPS production origins.
- [ ] `[Authorize]` executes before `AcceptWebSocketAsync`; requested subprotocols match an allowlist.
- [ ] `KeepAliveInterval` and `.NET 9/10` `KeepAliveTimeout` are finite; `Close` triggers `CloseOutputAsync`.
- [ ] Fragment assembly checks `checked(total + count) <= MaxMessageBytes` on every frame.
- [ ] Multi-session fanout uses per-session bounded `Channel<T>` with single writer and removes closed sessions in `finally`.
- [ ] `wss://` TLS enforced end to end when transmitting tokens or sensitive data.
