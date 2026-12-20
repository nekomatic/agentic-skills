# SSE, JSON Streaming & Non-HTTP Custom Protocols

- **Domain**: `streaming-and-rpc`
- **Target Scope**: `.NET 8.0` / `.NET 9.0` / `.NET 10.0` (Max `.NET 10` cap)
- **Side**: ASP.NET Core Server + C# Client Pair
- **Justification Rubric**: [5-Pillar Methodology](../../methodology.md)
- **Primary Evidence**: `INV-001/01`, `INV-002/01`, `INV-002/02`, `INV-003/02`, `INV-003/04`, `INV-004/01`

## 1. Context & When to Apply

Apply this guide for **one-way server-to-client streaming** (AI token feeds, live dashboards, NDJSON exports), **local IPC** (Named Pipes, Unix Domain Sockets), **custom TCP/binary protocols** (`Kestrel` `ConnectionHandler`, `SuperSocket`), and **hardware serial bridges** (`SerialPort.BaseStream`).

- Prefer native HTTP streaming (`TypedResults.ServerSentEvents` in `.NET 10` or `IAsyncEnumerable<T>` JSON/NDJSON) whenever clients only need server-to-client pushes.
- Prefer `ListenNamedPipe` (Windows) or `ListenUnixSocket` (Linux/macOS) over localhost TCP for co-located IPC.
- Drop below HTTP to raw Kestrel `ConnectionHandler` or `SuperSocket` only when interfacing with legacy/IoT wire formats that cannot speak HTTP or gRPC.

## 2. Decision & Justification Matrix (`[+]` vs. `[ ]` vs. `[-]`)

| ID | Status | Pattern / Practice | Correctness | Security | Perf / Memory | Maintainability / AOT | Ops / Licensing |
| --- | --- | --- | --- | --- | --- | --- | --- |
| BP-01 | `[+]` | Native `.NET 10` `TypedResults.ServerSentEvents` + `SseParser` | Standard `text/event-stream` framing + `Last-Event-ID` | Auth + `X-Accel-Buffering: no` + conn limits | Streaming, zero full-buffer buildup | Built-in BCL, AOT-safe | Proxy-friendly over HTTP/1.1 & HTTP/2 |
| BP-02 | `[+]` | Continuous `IAsyncEnumerable<T>` JSON & `ReadFromJsonAsAsyncEnumerable` | Proper cancellation on disconnect | Source-gen `JsonTypeInfo<T>` + max duration | Constant O(item) memory | Idiomatic Minimal API + `HttpClient` | Standard HTTP status & OTel |
| BP-03 | `[+]` | OS-Native IPC (`ListenNamedPipe` / `ListenUnixSocket`) | Reliable local framing | OS ACLs / `chmod 0600` (no open TCP port) | Lower loopback latency | Built-in Kestrel + `SocketsHttpHandler` | Zero TLS cert churn for same-host IPC |
| BP-04 | `[+]` | Kestrel `ConnectionMiddleware` & HTTP/3 (QUIC) Endpoints | Inspects TLS cipher before dispatch | Enforces TLS 1.3 / ALPN / connection limits | Native Kestrel `PipeReader`/`PipeWriter` | No third-party lock-in | First-class metrics & shutdown |
| CP-01 | `[ ]` | `SuperSocket` `TerminatorPipelineFilter` / `FixedHeaderPipelineFilter` | Clean packet-boundary state machine | Must add TLS, auth & `MaxPackageLength` | High throughput pooled parsing | Active Apache-2.0 library | Ideal for legacy Telnet/IoT TCP |
| CP-02 | `[ ]` | `SerialPort.BaseStream` Gateway Bridge via `BackgroundService` | Handles reconnects & timeouts | Exclusive port lock + strict allowlist + network TLS | Decoupled via bounded `Channel<T>` | Not a native Kestrel transport | Windows/Linux USB/COM edge gateways |
| AP-01 | `[-]` | `BedrockFramework` Unchecked Frame Length & `AllowAnyRemoteCertificate` | Negative length crashes `Slice` | MitM TLS bypass + huge-frame OOM DoS | Unbounded buffers | Reference-only repo | Never copy into production |
| AP-02 | `[-]` | Plaintext Telnet / `SuperSocket` Without Bounds or Auth | Remote `"quit"` exits host (`ConsoleEchoServer`) | Cleartext creds + memory exhaustion | Uncapped connections | Ad-hoc commands | Audit/compliance failure |
| AP-03 | `[-]` | `IObservable<T>.ToAsyncEnumerable()` Unbounded Queue Bridge | Looks idiomatic for SSE | Slow client triggers OOM DoS | Unbounded `ConcurrentQueue<T>` | Hides backpressure loss | Pod crash loops |
| AP-04 | `[-]` | Unvalidated `Results.Stream` Path Interpolation & Committed 200 Errors | Post-header errors truncate body | Route-to-path traversal (`wwwroot/img/{id}`) | Opens files per uncached request | Hard to test safely | Security defect |

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### BP-01: `[+]` Native `.NET 10` `TypedResults.ServerSentEvents` + `SseParser`

- **Why Best Practice**: `.NET 10` provides first-class `TypedResults.ServerSentEvents(IAsyncEnumerable<SseItem<T>>)` on the server and `SseParser.Create(stream, ...)` on C# clients (`INV-001/01` P09, `INV-002/01` P04, `INV-002/02` R09). It eliminates hand-concatenated `"data: ...\n\n"` bugs, supports `event:` / `id:` / `retry:` fields cleanly, and handles proxy-friendly HTTP/1.1+2 delivery.
- **Why Not Alternatives**: Manual `Response.WriteAsync($"data: {json}\n\n")` risks missing flush/encoding/newline escaping (`\n` injection breaks SSE frame boundaries).

```csharp
// Server (.NET 10 Minimal API)
app.MapGet("/events", [Authorize] (
    HttpContext ctx,
    EventFeed feed,
    CancellationToken ct) =>
{
    ctx.Response.Headers["X-Accel-Buffering"] = "no"; // disable reverse-proxy buffering
    var lastId = ctx.Request.Headers["Last-Event-ID"].ToString();
    return TypedResults.ServerSentEvents(feed.StreamAsync(lastId, ct), eventType: "alert");
});

// Client (.NET 9/10 System.Net.ServerSentEvents)
using var resp = await http.GetAsync("/events", HttpCompletionOption.ResponseHeadersRead, ct);
resp.EnsureSuccessStatusCode();
await using var stream = await resp.Content.ReadAsStreamAsync(ct);
await foreach (var item in SseParser.Create(stream).EnumerateAsync(ct))
{
    HandleEvent(item.EventType, item.Data);
}
```

### BP-02: `[+]` Continuous `IAsyncEnumerable<T>` JSON & `ReadFromJsonAsAsyncEnumerable`

- **Why Best Practice**: Returning `IAsyncEnumerable<T>` from Minimal APIs streams JSON arrays incrementally using `System.Text.Json`, keeping server memory flat (`INV-002/02` R10, `INV-003/04` P08). On C# clients, `HttpCompletionOption.ResponseHeadersRead` paired with `ReadFromJsonAsAsyncEnumerable<T>` consumes items as they arrive. Always pass `[EnumeratorCancellation] CancellationToken` and cap maximum stream duration.
- **Why Not Alternatives**: Returning `Task<List<T>>` buffers the entire export in memory (LOH spikes and gateway timeouts).

```csharp
app.MapGet("/export/orders", [Authorize] (OrderRepo repo, CancellationToken ct) =>
    TypedResults.Ok(StreamOrdersAsync(repo, ct)));

static async IAsyncEnumerable<OrderSummaryDto> StreamOrdersAsync(
    OrderRepo repo,
    [EnumeratorCancellation] CancellationToken ct)
{
    await foreach (var row in repo.QuerySummariesAsync(ct))
    {
        yield return row;
    }
}
```

### BP-03: `[+]` OS-Native IPC (`ListenNamedPipe` / `ListenUnixSocket`)

- **Why Best Practice**: For same-host sidecars or CLI-to-daemon gRPC/HTTP communication, Kestrel `ListenNamedPipe` (Windows) and `ListenUnixSocket` (Linux/macOS) (`INV-003/02` P07/P08, `INV-001/02` P05) eliminate open TCP ports, bypass firewall surface, and delegate access control directly to OS ACLs/file permissions.
- **Why Not Alternatives**: Binding `localhost:5000` exposes the endpoint to every local process/user on the machine unless full TLS + auth is duplicated.

```csharp
// Server (Unix Domain Socket on Linux/macOS; set restrictive umask/chmod 0600 on socket file!)
builder.WebHost.ConfigureKestrel(k => k.ListenUnixSocket("/run/myapp/grpc.sock"));

// Client via SocketsHttpHandler.ConnectCallback
var handler = new SocketsHttpHandler
{
    ConnectCallback = async (_, ct) =>
    {
        var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        try
        {
            await socket.ConnectAsync(new UnixDomainSocketEndPoint("/run/myapp/grpc.sock"), ct);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch { socket.Dispose(); throw; }
    }
};
```

### BP-04: `[+]` Kestrel `ConnectionMiddleware` & HTTP/3 (QUIC) Endpoints

- **Why Best Practice**: Kestrel `ListenOptions.Use(...)` lets you inspect TLS cipher/ALPN properties and enforce per-connection rate/concurrency limits before HTTP parsing (`INV-003/02` P02). HTTP/3 (`HttpProtocols.Http1AndHttp2AndHttp3`, `INV-003/02` P10) eliminates TCP head-of-line blocking on lossy mobile/edge links when `libmsquic` and UDP 443 are available.
- **Why Not Alternatives**: Doing protocol-level TLS checks inside MVC filters happens too late -- after headers and potentially malformed payloads are parsed.

```csharp
builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenAnyIP(8443, listen =>
    {
        listen.Protocols = HttpProtocols.Http1AndHttp2AndHttp3;
        listen.UseHttps();
        listen.Use(next => async ctx =>
        {
            var tls = ctx.Features.Get<ITlsHandshakeFeature>();
            if (tls is { Protocol: < SslProtocols.Tls12 }) { ctx.Abort(); return; }
            await next(ctx);
        });
    });
});
```

### CP-01: `[ ]` `SuperSocket` `TerminatorPipelineFilter` / `FixedHeaderPipelineFilter`

- **Apply Only When**: Maintaining or building legacy ASCII/Telnet or custom binary TCP protocols where HTTP/gRPC cannot be used on the device/client.
- **Do NOT Apply When**: You control both ends of a modern greenfield service (use gRPC, SignalR, or HTTP/2+3).
- **Why Conditional**: `SuperSocket` (`INV-003/02` P04-P06) provides clean framing pipelines and co-hosting, but upstream samples bind plaintext `"Any"`, omit authentication, and `FixedHeaderPipelineFilter.GetBodyLengthFromHeader` omits bounds checks (`len >= 0 && len <= MaxBodyLength`).

```csharp
public sealed class BoundedFrameFilter(int maxBodyBytes)
    : FixedHeaderPipelineFilter<BinaryFrame>(headerSize: 4)
{
    protected override int GetBodyLengthFromHeader(ref ReadOnlySequence<byte> buffer)
    {
        Span<byte> hdr = stackalloc byte[4];
        buffer.Slice(0, 4).CopyTo(hdr);
        var len = BinaryPrimitives.ReadInt32BigEndian(hdr);
        if (len < 0 || len > maxBodyBytes)
            throw new InvalidDataException($"Invalid frame length: {len}");
        return len;
    }

    protected override BinaryFrame DecodePackage(ref ReadOnlySequence<byte> buffer)
        => BinaryFrame.Decode(buffer.Slice(4));
}
```

### CP-02: `[ ]` `SerialPort.BaseStream` Gateway Bridge via `BackgroundService`

- **Apply Only When**: Bridging industrial/IoT RS-232/USB serial hardware into an ASP.NET Core host.
- **Do NOT Apply When**: Treating a COM port as a native Kestrel listener (it is **not** a native Kestrel transport, `INV-003/02` P09).
- **Why Conditional**: Requires exclusive OS port ownership, reconnect loops with backoff, bounded `Channel<byte[]>` decoupling from network clients, strict command allowlists (no AT/shell injection), and TLS/auth on the network-facing API/SignalR hub.

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### AP-01: `[-]` `BedrockFramework` Unchecked Frame Length & `AllowAnyRemoteCertificate`

- **What It Looks Like**: `LengthPrefixedProtocol.TryParseMessage` (`INV-003/02` P03) checks `reader.Remaining < length` without checking `length < 0` or `length > MaxFrameBytes`, while `ServerApplication`/`ClientApplication` call `AllowAnyRemoteCertificate()` and hardcode PFX password `"testcert"`.
- **Why It Is a Bad Practice**: Negative lengths crash `Slice`; huge positive lengths exhaust memory; bypassing cert validation allows trivial MitM interception.
- **Replace With**: BP-04 (TLS validation via Kestrel) and CP-01's explicit `if (len < 0 || len > maxBodyBytes) throw` guard on native Kestrel `ConnectionHandler` or `SuperSocket`.

### AP-02: `[-]` Plaintext Telnet / `SuperSocket` Without Bounds or Auth

- **What It Looks Like**: `SuperSocket` `ConsoleEchoServer/Program.cs` L71 executes `Environment.Exit(0)` on client `"quit"` with no TLS, no auth, and no `MaxPackageLength` (`INV-003/02` P04).
- **Why It Is a Bad Practice**: Any anonymous TCP peer can crash the server process, sniff credentials, or trigger OOM.
- **Replace With**: Enforce `ServerOptions.MaxPackageLength`, `MaxConnectionNumber`, idle timeout, TLS, and authenticated command state machines.

### AP-03: `[-]` `IObservable<T>.ToAsyncEnumerable()` Unbounded Queue Bridge

- **What It Looks Like**: Calling `observable.ToAsyncEnumerable()` (`dotnet/reactive`, `INV-004/01` P10) to feed an SSE or `IAsyncEnumerable<T>` HTTP endpoint.
- **Why It Is a Bad Practice**: `ToAsyncEnumerable.Observable.cs` L33 enqueues into an **unbounded** `ConcurrentQueue<TSource>` with no backpressure or drop policy -- slow HTTP clients cause silent OOM DoS.
- **Replace With**: A bounded `Channel<T>` (`FullMode = BoundedChannelFullMode.DropOldest` or `Wait`) bridging `IObservable.Subscribe(...)` into `channel.Reader.ReadAllAsync(ct)`.

### AP-04: `[-]` Unvalidated `Results.Stream` Path Interpolation & Committed 200 Errors

- **What It Looks Like**: `ResultsStreamSample/Program.cs` L21 interpolates `$"wwwroot/img/{strImage}"` directly from route input and opens resources *inside* the streaming callback (`INV-003/04` P07).
- **Why It Is a Bad Practice**: Direct path traversal enables arbitrary file disclosure; exceptions thrown after writing starts cannot change the committed HTTP `200` status code.
- **Replace With**: Allowlist IDs, verify canonical `Path.GetFullPath(path).StartsWith(rootDir, StringComparison.Ordinal)`, and open/validate streams *before* returning `TypedResults.Stream(...)`.

## 5. Production Hardening & Review Checklist

- `[ ]` Set `X-Accel-Buffering: no` (and disable proxy response buffering) on SSE endpoints.
- `[ ]` Guard every SSE, `IAsyncEnumerable<T>`, and custom TCP stream with `CancellationToken`, max duration, and max concurrent connection limits.
- `[ ]` Never bridge push producers (`IObservable<T>`) to async enumerables via `ToAsyncEnumerable()` -- use bounded `Channel<T>`.
- `[ ]` Validate every frame/length header for `len >= 0 && len <= maxFrameBytes` before slicing or allocating.
- `[ ]` Apply OS ACLs / `chmod 0600` to Unix Domain Sockets and restrictive `PipeSecurity` ACLs to Named Pipes.
- `[ ]` Validate routes/IDs and open upstream resources *before* committing HTTP `200` in `Results.Stream`.
- `[ ]` Wrap any non-HTTP TCP/serial gateway in TLS + authentication on all network-exposed interfaces.

## 6. Source Citations

- `INV-001/01`: INV-001/01: REST, Minimal APIs & SSE
- `INV-002/01`: INV-002/01: Official ASP.NET Core .NET 10 APIs
- `INV-002/02`: INV-002/02: Full-Duplex Recipes (.NET 10)
- `INV-003/02`: INV-003/02: Non-HTTP Custom Protocols & Unusual Use Cases
- `INV-003/04`: INV-003/04: Data Shapes, Chunks & Streams
- `INV-004/01`: INV-004/01: Functional C# in ASP.NET Pipelines
