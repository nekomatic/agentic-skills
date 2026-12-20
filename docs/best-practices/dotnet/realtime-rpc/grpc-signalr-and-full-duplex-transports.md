# gRPC, SignalR & Full-Duplex Transports

- **Domain**: `streaming-and-rpc`
- **Target Scope**: `.NET 8.0` / `.NET 9.0` / `.NET 10.0` (Max `.NET 10` cap; older upstream TFMs flagged explicitly)
- **Side**: ASP.NET Core Server + C# Client Pair
- **Justification Rubric**: [5-Pillar Methodology](../../methodology.md)
- **Primary Evidence**: `INV-001/02`, `INV-001/04`, `INV-002/02`, `INV-002/04`, `INV-003/04`, `INV-007/01`

## 1. Context & When to Apply

Apply this guide when choosing, hardening, or reviewing full-duplex or RPC streaming transports between ASP.NET Core services and C# clients (worker, desktop, CLI, or service-to-service). Choose the narrowest transport matching your contract and client reach:

- **gRPC (HTTP/2)**: Typed protobuf contracts, cross-language interoperability, deadline propagation, and bi-directional streams inside service meshes or controlled clients.
- **SignalR (`Hub<TClient>`)**: Browser/mobile/C# real-time messaging with automatic transport fallback, reconnection, groups, and scaleout backplanes.
- **Raw WebSockets / .NET 10 `WebSocketStream`**: Custom framing protocols where SignalR's hub protocol adds unwanted overhead.
- **Raw HTTP/2 Full-Duplex**: Avoid unless building a specialized proxy/tunnel; prefer gRPC or SignalR for framing, flow control, and diagnostics.

## 2. Decision & Justification Matrix (`[+]` vs. `[ ]` vs. `[-]`)

| ID | Status | Pattern / Practice | Correctness | Security | Perf / Memory | Maintainability / AOT | Ops / Licensing |
| --- | --- | --- | --- | --- | --- | --- | --- |
| BP-01 | `[+]` | `AddGrpcClient<T>()` with Call Context & Deadline Propagation | Prevents orphan downstream calls | Limits slow-loris / hang duration | Reuses HTTP/2 sockets via `IHttpClientFactory` | DI-native, clean mocks | Built-in OTel tracing, MIT/Apache-2.0 |
| BP-02 | `[+]` | Bounded `Channel<T>` Backpressure & Keep-Alive on gRPC Bi-Di | Eliminates concurrent `WriteAsync` races | Caps per-connection RAM | Avoids unbounded buffering & LOH spikes | Standard BCL primitive | Predictable pod memory |
| BP-03 | `[+]` | Strongly Typed `Hub<TClient>` + `TypedSignalR.Client` Proxy | Compile-time contract checks | Easy per-method `[Authorize]` review | Same hub framing, no reflection strings | Source-generated client proxy | MIT ecosystem, zero runtime codegen |
| BP-04 | `[+]` | SignalR `AccessTokenProvider`, Auto-Reconnect & MessagePack | Handles token refresh on reconnect | Short-lived JWTs; no stale static headers | Smaller binary frames vs. JSON | Built-in protocol extension | Lower egress bandwidth cost |
| CP-01 | `[ ]` | gRPC Half-Duplex Chunked File Streaming (`32 KB` chunks) | Must validate total bytes & cancellation | Enforces quotas & content checks | Constant O(chunk) memory | Simple `.proto` schema | Prefer object storage pre-signed URLs for large static blobs |
| CP-02 | `[ ]` | Classic WebSockets / .NET 10 `WebSocketStream` Full-Duplex | Requires explicit framing & close handshake | Mandatory `AllowedOrigins` + auth + message cap | Lowest framing overhead | Higher custom protocol cost | Use only when SignalR/gRPC do not fit |
| CP-03 | `[ ]` | gRPC-Web Middleware & `GrpcWebHandler` | Downgrades bi-di to unary/server-stream | Same auth/size caps as gRPC | HTTP/1.1 buffering penalty | Enables browser/proxy traversal | Use only behind non-HTTP/2 L7 proxies |
| AP-01 | `[-]` | Unbounded Bi-Di gRPC Loops Without Deadlines / Auth (`Mailer`/`Racer`) | Hangs forever on disconnect; write races | Unauthenticated CPU/RAM DoS | Unbounded message queues | Fragile demo logic | Alerting blind spots |
| AP-02 | `[-]` | Raw HTTP/2 Full-Duplex Copied from EOL `StreamingSample` (`net5.0`) | Subtle pipe/flush deadlocks | No auth, no size/timeout caps | Manual framing bugs | EOL `net5.0`, **no LICENSE file** | Legal & upgrade risk |
| AP-03 | `[-]` | Unauthenticated SignalR Hubs or Hardcoded Dev JWT Keys (`Ticketer`) | Token replay / spoofed claims | Full anonymous broadcast / RCE-tier exposure | Bot traffic floods backplane | Hard to retrofit policies | Compliance failure |

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### BP-01: `[+]` `AddGrpcClient<T>()` with Call Context & Deadline Propagation

- **Why Best Practice**: `Grpc.Net.ClientFactory` integrates with `IHttpClientFactory` handler pooling and automatically propagates incoming gRPC deadlines and `CancellationToken`s across microservice hops (`INV-001/02` P08, `Aggregator`). This caps tail latency, prevents cascading thread-pool exhaustion, and ensures downstream work stops immediately when a client cancels.
- **Why Not Alternatives**: Manually creating `new GrpcChannel` per request exhausts sockets/TLS handshakes; omitting `EnableCallContextPropagation()` leaves orphaned downstream RPCs running after upstream timeouts.

```csharp
// Server Program.cs -- propagate deadline and cancellation to downstream gRPC hops.
builder.Services.AddGrpc(options =>
{
    options.MaxReceiveMessageSize = 4 * 1024 * 1024;
    options.MaxSendMessageSize = 4 * 1024 * 1024;
});

builder.Services.AddGrpcClient<Inventory.InventoryClient>(o =>
    o.Address = new Uri("https://inventory.internal:5001"))
    .EnableCallContextPropagation(o => o.SuppressContextNotFoundErrors = false)
    .ConfigureChannel(o => o.MaxReceiveMessageSize = 4 * 1024 * 1024);

// Client call with explicit deadline
using var call = client.GetStockAsync(
    new StockRequest { Sku = "SKU-42" },
    deadline: DateTime.UtcNow.AddSeconds(5),
    cancellationToken: ct);
var reply = await call.ResponseAsync;
```

### BP-02: `[+]` Bounded `Channel<T>` Backpressure & Keep-Alive on gRPC Bi-Di

- **Why Best Practice**: gRPC `IServerStreamWriter<T>.WriteAsync` is **not** thread-safe for concurrent callers. Funneling outbound messages through a `BoundedChannelOptions` single-reader channel (`INV-002/02` R06) guarantees serialized writes, bounds memory under slow consumers, and pairs with HTTP/2 `KeepAlivePingDelay` to detect silently dropped TCP peers.
- **Why Not Alternatives**: Direct writes from multiple worker tasks corrupt HTTP/2 frames or throw `InvalidOperationException`; unbounded `ConcurrentQueue<T>` / `Channel.CreateUnbounded<T>()` causes OOM under slow clients.

```csharp
public override async Task Chat(
    IAsyncStreamReader<ChatMessage> requestStream,
    IServerStreamWriter<ChatMessage> responseStream,
    ServerCallContext context)
{
    var outbound = Channel.CreateBounded<ChatMessage>(new BoundedChannelOptions(64)
    {
        FullMode = BoundedChannelFullMode.Wait,
        SingleReader = true,
        SingleWriter = false
    });

    var writerTask = Task.Run(async () =>
    {
        await foreach (var msg in outbound.Reader.ReadAllAsync(context.CancellationToken))
        {
            await responseStream.WriteAsync(msg, context.CancellationToken);
        }
    }, context.CancellationToken);

    try
    {
        await foreach (var incoming in requestStream.ReadAllAsync(context.CancellationToken))
        {
            await outbound.Writer.WriteAsync(incoming, context.CancellationToken);
        }
    }
    finally
    {
        outbound.Writer.TryComplete();
        await writerTask;
    }
}
```

### BP-03: `[+]` Strongly Typed `Hub<TClient>` + `TypedSignalR.Client` Proxy

- **Why Best Practice**: Deriving hubs from `Hub<IChatClient>` (`INV-001/04` P09) replaces magic method-name strings on the server with compile-time signatures, while source-generated `TypedSignalR.Client` (`INV-007/01` P10) delivers the same type safety on C# clients without runtime reflection or IL emit. Combine with `[Authorize]` on the hub class and keyed DI method injection on `.NET 8+` (`INV-001/04` P10).
- **Why Not Alternatives**: Untyped `Clients.All.SendAsync("RecieveMsg", ...)` silently fails on typos and breaks during refactors; hand-written `connection.On<...>(...)` registrations drift from server contracts.

```csharp
public interface INotificationClient
{
    Task ReceiveAlert(AlertDto alert);
}

[Authorize]
public sealed class NotificationHub : Hub<INotificationClient>
{
    public Task JoinTenantAsync(string tenantId)
        => Groups.AddToGroupAsync(Context.ConnectionId, NormalizeTenant(tenantId));

    private static string NormalizeTenant(string id) => $"tenant:{id.Trim()}";
}

// Client registration with source-generated proxy (zero runtime string dispatch).
var hub = connection.CreateHubProxy<INotificationHub>(ct);
```

### BP-04: `[+]` SignalR `AccessTokenProvider`, Auto-Reconnect & MessagePack

- **Why Best Practice**: Supplying a dynamic `AccessTokenProvider` delegate ensures fresh short-lived JWTs are attached on every reconnect attempt (`INV-002/02` R03). Pairing `WithAutomaticReconnect()` with bounded jittered backoff prevents reconnect storms after server restarts, and `AddMessagePackProtocol()` shrinks binary payloads with lower GC pressure than JSON.
- **Why Not Alternatives**: Static `Headers.Add("Authorization", ...)` fails silently after JWT expiry; default unlimited or zero-jitter reconnect loops create thundering-herd outages.

```csharp
var connection = new HubConnectionBuilder()
    .WithUrl("https://api.example.com/hubs/notifications", options =>
    {
        options.AccessTokenProvider = () => tokenService.GetFreshAccessTokenAsync();
    })
    .AddMessagePackProtocol()
    .WithAutomaticReconnect([TimeSpan.Zero, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(30)])
    .Build();
```

### CP-01: `[ ]` gRPC Half-Duplex Chunked File Streaming (`32 KB` chunks)

- **Apply Only When**: Transferring modest dynamically generated payloads or internal binary streams through an existing authenticated gRPC channel where object storage is unavailable.
- **Do NOT Apply When**: Serving large public static assets, CDN-cacheable downloads, or multi-GB resumable uploads (use HTTP Range / pre-signed blob URLs instead).
- **Why Conditional**: `INV-002/02` R07 and `INV-003/04` P10 show clean `32 KB` chunking (`ByteString.UnsafeWrap`), but gRPC lacks native browser resumability, HTTP `Range`, and CDN caching. Always cap total uploaded bytes and pass `context.CancellationToken`.

```csharp
const int ChunkBytes = 32 * 1024;
var buffer = ArrayPool<byte>.Shared.Rent(ChunkBytes);
try
{
    int read;
    while ((read = await source.ReadAsync(buffer.AsMemory(0, ChunkBytes), context.CancellationToken)) > 0)
    {
        await responseStream.WriteAsync(new FileChunk
        {
            Data = UnsafeByteOperations.UnsafeWrap(buffer.AsMemory(0, read))
        }, context.CancellationToken);
    }
}
finally
{
    ArrayPool<byte>.Shared.Return(buffer, clearArray: false);
}
```

### CP-02: `[ ]` Classic WebSockets / .NET 10 `WebSocketStream` Full-Duplex

- **Apply Only When**: Integrating custom binary/text protocols over HTTP/1.1 or HTTP/2 where SignalR's hub framing or gRPC's protobuf requirement cannot be met.
- **Do NOT Apply When**: Standard pub/sub notifications, reconnect management, or typed RPCs suffice (use SignalR or gRPC).
- **Why Conditional**: `.NET 10` `WebSocketStream` (`INV-002/02` R05) simplifies stream adaptation, and classic `WebSocket` (`INV-002/02` R04) offers minimal overhead, but callers must hand-roll origin validation (`AllowedOrigins`), auth, max message size, `KeepAliveInterval`, and graceful close semantics (`INV-001/01` P10 flags demo WebSockets lacking all guards).

```csharp
// .NET 10 WebSocketStream adapter with explicit bounds and cancellation.
app.UseWebSockets(new WebSocketOptions
{
    KeepAliveInterval = TimeSpan.FromSeconds(30),
    AllowedOrigins = { "https://app.example.com" }
});

app.MapGet("/ws", [Authorize] async (HttpContext ctx, CancellationToken ct) =>
{
    if (!ctx.WebSockets.IsWebSocketRequest) return Results.BadRequest();
    using var ws = await ctx.WebSockets.AcceptWebSocketAsync();
    using var stream = WebSocketStream.Create(ws, WebSocketMessageType.Binary, ownsWebSocket: false);
    await ProcessBoundedFramesAsync(stream, maxFrameBytes: 64 * 1024, ct);
    return Results.Empty;
});
```

### CP-03: `[ ]` gRPC-Web Middleware & `GrpcWebHandler`

- **Apply Only When**: Browser clients or legacy HTTP/1.1 proxies/load balancers must consume unary or server-streaming gRPC endpoints without end-to-end HTTP/2.
- **Do NOT Apply When**: Both client and network path support native HTTP/2 or when true bi-directional streaming is required.
- **Why Conditional**: `UseGrpcWeb()` + `GrpcWebHandler` (`INV-001/02` P04) preserves `.proto` contracts across HTTP/1.1 hops, but sacrifices client/bi-directional streaming and adds base64 framing overhead in text mode.

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### AP-01: `[-]` Unbounded Bi-Di gRPC Loops Without Deadlines or Auth (`Mailer` / `Racer`)

- **What It Looks Like**: `INV-001/02` P02 (`MailerService.cs`) and P03 (`RacerService.cs`) run open-ended `ReadAllAsync` / `WriteAsync` loops with no `[Authorize]`, no `CallOptions(deadline: ...)`, no `MaxReceiveMessageSize`, and no bounded channel pacing.
- **Why It Is a Bad Practice**: Violates Security (anonymous connection pinning, unbounded RAM), Correctness (concurrent writes fail or hang), and Ops (no timeout metrics).
- **Replace With**: BP-01 (deadlines + propagation + size limits) + BP-02 (bounded `Channel<T>` single writer) + `[Authorize]`.

### AP-02: `[-]` Raw HTTP/2 Full-Duplex Copied from EOL `StreamingSample` (`net5.0`)

- **What It Looks Like**: Reusing `davidfowl/StreamingSample` (`INV-001/02` P09, `master` @ `0203579`), which targets end-of-life `net5.0`, has **no `LICENSE` file**, and omits authentication, framing bounds, and cancellation handling.
- **Why It Is a Bad Practice**: Legal/licensing violation if copied; EOL runtime; prone to HTTP/2 flush deadlocks and missing backpressure.
- **Replace With**: gRPC bi-di streaming (BP-01 + BP-02) or SignalR (`BP-03` + `BP-04`); if raw HTTP/2 is truly mandated, build from scratch on `.NET 8/10` `PipeReader`/`PipeWriter` (`INV-002/02` R08).

### AP-03: `[-]` Unauthenticated SignalR Hubs or Hardcoded Dev JWT Keys (`Ticketer`)

- **What It Looks Like**: Hubs missing `[Authorize]` (`INV-001/04` P09 sample) or gRPC JWT servers embedding symmetric dev keys in source/config (`INV-001/02` P06, `Ticketer`).
- **Why It Is a Bad Practice**: Enables forged tokens, unauthorized group joins, and cross-tenant data leakage.
- **Replace With**: Externalized OIDC/JWT validation with HTTPS metadata, `[Authorize]` at hub/service class level, and tenant-scoped group authorization checks.

## 5. Production Hardening & Review Checklist

- `[ ]` Enforce `[Authorize]` on every gRPC service, SignalR hub, and WebSocket endpoint (deny by default via fallback policy).
- `[ ]` Set explicit `MaxReceiveMessageSize` and `MaxSendMessageSize` on both gRPC server and client channels.
- `[ ]` Enable `EnableCallContextPropagation()` on intermediate `AddGrpcClient<T>()` services and supply `deadline:` on edge calls.
- `[ ]` Serialize all gRPC stream writes through a single reader (`BoundedChannelOptions` with `FullMode = Wait` or `DropOldest`).
- `[ ]` Pass `context.CancellationToken` / `HttpContext.RequestAborted` to every async read, write, and delay.
- `[ ]` Configure SignalR `AccessTokenProvider`, jittered `WithAutomaticReconnect`, and Redis backplane when running >1 node.
- `[ ]` Restrict `WebSocketOptions.AllowedOrigins` to explicit production origins and validate `maxFrameBytes`.
- `[ ]` Configure HTTP/2 `KeepAlivePingDelay` and `KeepAlivePingTimeout` to reap dead peers promptly.

## 6. Source Citations

- `INV-001/02`: INV-001/02: gRPC & HTTP/2 Streaming
- `INV-001/04`: INV-001/04: Multi-Scheme AuthZ & SignalR
- `INV-002/02`: INV-002/02: Full-Duplex Recipes (.NET 10)
- `INV-002/04`: INV-002/04: Zero-Copy & High-Perf Techniques
- `INV-003/04`: INV-003/04: Data Shapes, Chunks & Streams
- `INV-007/01`: INV-007/01: Framework Enablers Catalog
