# 11: Transport Architecture Trade-Offs & ADR Template (.NET 8--10)

Select the simplest transport that meets directionality, browser/proxy,
scale-out, and throughput constraints before writing `.proto` files, SignalR
hubs, WebSocket loops, or Kestrel `ConnectionHandler` implementations.

## Hard Intake Gate (6 Questions)

1. **Directionality**: One-way server-to-client (`SSE` / NDJSON),
   browser-friendly bidirectional pub/sub (`SignalR`), strongly typed RPC /
   duplex streams (`gRPC` / `MagicOnion`), or raw custom bytes (`WebSockets` /
   TCP)?
2. **Client & Proxy Path**: Must browsers or legacy HTTP/1.1 proxies traverse
   the endpoint (favoring `SSE`, `SignalR`, or `gRPC-Web` over native HTTP/2
   `gRPC`)?
3. **Payload Size & Caching**: Modest dynamic streams, or large/resumable/CDN
   files (which belong on HTTP `Range` or pre-signed object storage, NOT gRPC)?
4. **Scale-Out Topology**: Will `>= 2` server replicas broadcast group messages
   (requiring a Redis SignalR backplane or Azure SignalR Service)?
5. **Non-HTTP / Hardware Needs**: Legacy TCP/Telnet or RS-232/USB serial
   hardware (requiring a `BackgroundService` bridge, NOT a fake Kestrel
   listener)?
6. **Hard Bounds**: Maximum message/frame size, idle timeout, keep-alive
   interval, per-connection buffer cap, and gRPC call deadline?

## Transport Selector Matrix

| Option | Apply When | Do NOT Apply When | Key Risk | `.NET 8--10` Support |
| --- | --- | --- | --- | --- |
| REST / HTTP JSON | Request/response, cacheable reads, broad compatibility | Low-latency server push or continuous duplex | Polling overhead | Built-in Minimal APIs |
| `SSE` (`TypedResults.ServerSentEvents`) | One-way server-to-client push, HTTP/1.1 friendly, `Last-Event-ID` | Full-duplex client streaming or binary frames | HTTP/1.1 connection limits; proxy buffering | First-class in `.NET 10` |
| `IAsyncEnumerable<T>` NDJSON | Homogeneous typed record exports with O(item) RAM | Huge static assets (`PhysicalFile` / `Range`) | Unbounded client line length | Built-in STJ + AOT |
| `SignalR` (`Hub<TClient>`) | Browser/C# pub/sub, groups, auto-reconnect, dashboards | Custom binary wire format or polyglot `.proto` RPC | Missing auth/origin checks or backplane | Built-in; Redis for `>= 2` pods |
| Native `gRPC` (HTTP/2) | Low-latency S2S typed RPC & duplex streams | Browsers without proxy; multi-GB CDN files | Missing deadlines / unbounded receive cap | Strong AOT/code-first support |
| `gRPC-Web` | Browser or HTTP/1.1 proxies needing unary/server-stream gRPC | Native HTTP/2 available or bi-di streaming required | Extra proxy/translation overhead; no duplex | Package-supported |
| `MagicOnion` | C#-only S2S RPC/StreamingHub without `.proto` files | Polyglot non-.NET clients | Serializer mismatch / missing AOT code-gen | Package-supported |
| Raw `WebSockets` / `WebSocketStream` | Custom binary/text duplex protocol over HTTP | Standard pub/sub or typed RPC suffices | CSWSH, manual framing, ping/pong, reconnect | `WebSocketStream` in `.NET 10` |
| Kestrel `ConnectionHandler` / `SuperSocket` | Legacy ASCII/Telnet or custom binary device protocols | Greenfield services where you control both ends | Negative/overflow frame lengths; TLS bypass | Built-in Kestrel / 2.x pkg |
| `SerialPort.BaseStream` Bridge | RS-232/USB industrial IoT gateways | Treating COM ports as native Kestrel listeners | Blocking I/O and disconnect recovery | Inside `BackgroundService` |

## Anti-Patterns to Reject Explicitly in Every ADR

- `[-]` Streaming multi-GB static files through gRPC instead of pre-signed blob URLs / HTTP `Range`.
- `[-]` Missing gRPC deadlines, unbounded SignalR/WebSocket message sizes, or unauthenticated hubs.
- `[-]` Bridging push `IObservable<T>` via `ToAsyncEnumerable()` (unbounded queue OOM DoS).
- `[-]` Disabling TLS cert validation (`AllowAnyRemoteCertificate`) in custom TCP/Bedrock clients.
- `[-]` Copying EOL `net5.0` unlicensed `StreamingSample` code into production.

## 1-Page MADR ADR + EARS Template

```markdown
# ADR-NNN: Real-Time, Streaming & RPC Transport Selection

- **Status**: Proposed (awaiting sign-off)
- **Target Framework**: `.NET 8` | `.NET 9` | `.NET 10`
- **Transport**: REST | SSE | NDJSON | SignalR | gRPC | gRPC-Web | MagicOnion | WebSockets | Custom TCP

## Context & Decision Drivers

- Directionality (1-way / duplex / RPC): `<fill>`
- Client & proxy topology (browser / HTTP/1.1 proxy / S2S HTTP/2): `<fill>`
- Replica count & backplane plan: `<fill>`
- Max message/frame size, keep-alive, and deadline SLA: `<fill>`

## Considered Options

1. `<Option A>`
2. `<Option B>`
3. `<Option C>`

## Decision & Trade-Offs

- **Chosen Option**: `<option>`
- **Why Not Alternatives**: `<1-2 concise sentences>`
- **Accepted Downsides**: `<trade-off>`

## Requirements (EARS + RFC 2119)

- **REQ-01 (Unwanted Behavior)**: IF an incoming frame or message exceeds `<max_bytes>`, THEN the server MUST close/abort cleanly (`ResourceExhausted` or WS `MessageTooBig`).
- **REQ-02 (Ubiquitous)**: All gRPC client calls MUST specify a bounded deadline and propagate `CancellationToken`.
- **REQ-03 (Where)**: WHERE `SignalR` runs on >= 2 replicas, group broadcasts MUST route through a shared backplane (e.g., Redis with TLS/ACL).
- **REQ-04 (Event-Driven)**: WHEN a consumer falls behind on a stream, the server MUST apply bounded backpressure or disconnect instead of buffering unboundedly.

## Sign-Off Gate

- [ ] Transport, proxy constraints, auth boundary, and hard frame/deadline caps confirmed.
- [ ] Approved to proceed to implementation phase.
```
