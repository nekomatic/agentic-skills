---
name: dotnet-realtime-rpc
description: >-
  Build, configure, harden, and migrate .NET 8, .NET 9, and .NET 10 real-time
  streaming, RPC, IPC, and custom protocol transports. USE FOR: gRPC and gRPC-Web
  (unary, streaming, duplex Channel pacing, interceptors, Google.Rpc.Status, retries,
  mTLS, JSON transcoding, UDS), SignalR hubs and TypedSignalR.Client (TSRC rules,
  AccessTokenProvider, Redis backplane, MessagePack), raw WebSockets and .NET 10
  WebSocketStream (AllowedOrigins CSWSH, UsePipe, fanout), .NET 10 Server-Sent
  Events (TypedResults.ServerSentEvents, SseParser, NDJSON, HTTP/2 duplex), Kestrel
  ConnectionHandler and BedrockFramework/Nerdbank.Streams IPC (Named Pipes, UDS,
  MultiplexingStream), MagicOnion (IService, StreamingHub, MemoryPack), and
  SuperSocket (FixedHeader/Switch filters, EasyClient, MCP transports). DO NOT USE
  FOR: post-.NET 10 previews, standard CRUD REST Minimal APIs, standalone OIDC/JWT
  cryptography, read-only PR reviews, or static CI gate scripts.
license: MIT
compatibility: ".NET 8.0, .NET 9.0, and .NET 10.0 (ASP.NET Core servers and C# clients)"
metadata:
  style: tech
  domain: realtime-rpc
  target-tfm: net8.0-net10.0
---

# Real-Time, Streaming, RPC & Custom Protocols (.NET 8--10)

Collective engineering reference for gRPC, SignalR, WebSockets, Server-Sent
Events (SSE), NDJSON and HTTP/2 streaming, Kestrel custom protocols, OS-native
IPC, MagicOnion, and SuperSocket on `.NET 8`, `.NET 9`, and `.NET 10`.

## Version & API Boundary

- **Target frameworks**: `net8.0`, `net9.0`, and `net10.0` exclusively. Reject
  post-`.NET 10` preview TFMs and APIs, and never deploy EOL `net5.0` samples.
- **Version-gated platform APIs**:
  - `AddGrpc`, `AddGrpcClient`, `Hub<TClient>`, `[FromKeyedServices]`,
    `AcceptWebSocketAsync`, `ListenUnixSocket`, `ListenNamedPipe`, Kestrel
    `ConnectionHandler`, and HTTP/3 (QUIC with `libmsquic`): `.NET 8+`.
  - `System.Net.ServerSentEvents.SseParser`, `WebSocketOptions.KeepAliveTimeout`,
    and `X509CertificateLoader.LoadPkcs12FromFile`: `.NET 9+`.
  - `TypedResults.ServerSentEvents`, `Results.ServerSentEvents`, `SseItem<T>`,
    and `WebSocketStream.Create`: `.NET 10+`.
- **Pinned ecosystem packages** (MIT / Apache-2.0):
  - `Grpc.AspNetCore`, `Grpc.Net.Client`, `Grpc.Net.ClientFactory`,
    `Grpc.AspNetCore.Web`, `Grpc.AspNetCore.HealthChecks`,
    `Grpc.AspNetCore.Server.Reflection`, `Grpc.StatusProto`,
    `Microsoft.AspNetCore.Grpc.JsonTranscoding`.
  - `Microsoft.AspNetCore.SignalR.Client`,
    `Microsoft.AspNetCore.SignalR.StackExchangeRedis`,
    `TypedSignalR.Client`, `TypedSignalR.Client.Attributes`.
  - `MagicOnion.Server`, `MagicOnion.Client`,
    `MagicOnion.Serialization.MemoryPack`, `MagicOnion.Server.JsonTranscoding`.
  - `SuperSocket.Server`, `SuperSocket.ProtoBase`, `SuperSocket.Command`,
    `SuperSocket.Client`, `SuperSocket.MCP`.
  - `Bedrock.Framework`, `Nerdbank.Streams`.
- **C# design hygiene**: Default concrete services, hubs, interceptors, filters,
  and handlers to `internal sealed`. Avoid unflagged `null!`, `default!`, and
  `!.` suppressions. Use immutable DTOs (`sealed record`, `readonly record struct`,
  `required init`), explicit `CancellationToken` propagation, and zero-copy
  `ReadOnlySequence<byte>` / `PipeReader` / `ArrayPool<byte>` on hot paths.

Read [00_baseline_net8_to_net10.md](references/00_baseline_net8_to_net10.md)
for the complete version matrix, package license/AOT table, and upstream source
provenance.

## How to Use This Skill

1. Confirm target TFM (`net8.0`, `net9.0`, or `net10.0`), directionality,
   browser/proxy path, scale-out replica count, and Native AOT requirements.
2. Open the **single most specific** reference file from the **Capability
   Index** below. Do not bulk-read every reference into context at once.
3. For end-to-end wiring shapes, inspect the matching folder under
   [examples/README.md](examples/README.md).
4. Before choosing a transport on a new feature, walk the Socratic intake and
   ADR template in
   [11_architecture_tradeoffs_and_adr_template.md](references/11_architecture_tradeoffs_and_adr_template.md).
5. Before declaring work done, verify every item in the **Pre-Flight Checklist**
   at the end of this file.

## Mental Model (7 Invariants)

1. **Choose the narrowest transport that satisfies directionality and proxies.**
   Use SSE or `IAsyncEnumerable<T>` JSON for one-way feeds, SignalR for browser
   pub/sub with reconnect and groups, gRPC for typed S2S RPC and duplex streams,
   WebSockets for custom browser framing, and Kestrel `ConnectionHandler` /
   SuperSocket / IPC only for non-HTTP wire formats or local daemons.
2. **Authenticate every endpoint and authorize every group or channel.** Apply
   `[Authorize]` (or a deny-by-default `FallbackPolicy`) on gRPC services,
   SignalR hubs, WebSocket routes, SSE streams, and admin APIs. Validate tenant
   claims before `Groups.AddToGroupAsync` and allowlist `MultiplexingStream`
   channel names.
3. **Never write concurrently to non-thread-safe streams.** Funnel gRPC
   `IServerStreamWriter<T>.WriteAsync` and `WebSocket.SendAsync` calls through
   one single-reader bounded `Channel<T>` drained by a dedicated writer task,
   completing the writer in `finally`.
4. **Bound every message, queue, duration, and frame header.** Set explicit
   `MaxReceiveMessageSize`, `MaximumReceiveMessageSize`, `StreamBufferCapacity`,
   `MaxPackageLength`, and `maxFrameBytes`. Validate `len >= 0 && len <= max`
   with `checked` arithmetic before slicing, and never bridge push
   `IObservable<T>` producers via unbounded `ToAsyncEnumerable()`.
5. **Propagate deadlines, cancellation, and keep-alives end to end.** Pass edge
   gRPC `deadline:` values, call `EnableCallContextPropagation` on intermediate
   hops, forward `CancellationToken` / `ConnectionAborted` / `ConnectionClosed`
   to all I/O, and enable finite HTTP/2, SignalR, WebSocket, and SSE keep-alives.
6. **Protect upgrade handshakes, proxies, and local IPC boundaries.** Restrict
   `WebSocketOptions.AllowedOrigins` against CSWSH, scope `?access_token=`
   extraction strictly to hub routes (and scrub it from logs), emit
   `X-Accel-Buffering: no` and `Cache-Control: no-cache` on SSE, and enforce
   `chmod 0600` / restrictive `PipeSecurity` ACLs on local sockets and pipes.
7. **Zero-copy framing and compile-time contracts eliminate whole failure
   classes.** Prefer `Hub<TClient>` + `TypedSignalR.Client`,
   `[MagicOnionClientGeneration]`, `JsonSerializerContext`,
   `PayloadAsReadOnlySequence`, `ValueWebSocketReceiveResult`, and
   `PrefixingBufferWriter<byte>` over magic strings, dynamic emit, and buffer
   copies.

## Capability Index

References are grouped by transport prefix (`00_` baseline through `13_`
delivery/playbooks). Start with one file; load a companion only when a task
crosses boundaries.

### Baseline (`00_`)
- [00_baseline_net8_to_net10.md](references/00_baseline_net8_to_net10.md): `.NET 8/9/10` API matrix, package AOT/license table, upstream provenance, and C# hygiene baseline.

### gRPC & gRPC-Web (`01_`--`03_`)
- [01_grpc_core_streaming_and_duplex.md](references/01_grpc_core_streaming_and_duplex.md): Unary + `AddGrpcClient<T>`, server/client streaming, `32 KB` pooled chunks, duplex bounded `Channel<T>`, `IProgress<T>`, and `Racer` note.
- [02_grpc_interceptors_errors_resilience_and_security.md](references/02_grpc_interceptors_errors_resilience_and_security.md): Server/client interceptors, `EnableCallContextPropagation`, `Google.Rpc.Status`, `RetryPolicy`, DNS round-robin LB, JWT Bearer, and mTLS.
- [03_grpc_web_transcoding_marshallers_and_uds.md](references/03_grpc_web_transcoding_marshallers_and_uds.md): gRPC-Web & Blazor CORS, `AddJsonTranscoding`, gated reflection, health checks, gzip, zero-copy `Marshaller<T>`, UDS hosting, and DoS diffs.

### SignalR & TypedSignalR.Client (`04_`--`05_`)
- [04_signalr_typed_hubs_and_source_gen_client.md](references/04_signalr_typed_hubs_and_source_gen_client.md): `Hub<TReceiver>`, shared contracts, `TypedSignalR.Client` proxies, `IHubConnectionObserver`, jittered `IRetryPolicy`, `TSRC000`--`TSRC008`, and AOT JSON.
- [05_signalr_auth_backplane_streaming_and_diffs.md](references/05_signalr_auth_backplane_streaming_and_diffs.md): `[Authorize]`, tenant group checks, `[FromKeyedServices]`, scoped query-token auth, `AccessTokenProvider`, MessagePack, Redis backplane, streaming bounds, and security diffs.

### WebSockets & WebSocketStream (`06_`)
- [06_websockets_and_websocketstream.md](references/06_websockets_and_websocketstream.md): `AcceptWebSocketAsync`, `.NET 10` `WebSocketStream`, `UsePipe` duplex pipes, session fanout, `ClientWebSocket` + `ValueWebSocketReceiveResult`, `AllowedOrigins` CSWSH, subprotocols, keep-alive, and diffs.

### SSE, NDJSON & HTTP/2 Streaming (`07_`)
- [07_sse_ndjson_and_http2_streaming.md](references/07_sse_ndjson_and_http2_streaming.md): `.NET 10` `TypedResults.ServerSentEvents`, `SseItem<T>`, `Last-Event-ID`, `SseParser`, HTTP/2 duplex echo, NDJSON `IAsyncEnumerable<T>`, heartbeats, `X-Accel-Buffering: no`, `Results.Stream` path safety, and diffs.

### Kestrel Custom Protocols, Bedrock & IPC (`08_`)
- [08_kestrel_custom_protocols_bedrock_and_ipc.md](references/08_kestrel_custom_protocols_bedrock_and_ipc.md): `ConnectionHandler`, HTTP/3 QUIC, TLS 1.2+ floor, bounded `IMessageReader`/`IMessageWriter`, hardened DNS caching, `MultiplexingStream`, IPC ACLs, `PrefixingBufferWriter`, `MonitoringStream`/`ReadSlice`, `SerialPort` bridge, and diffs.

### MagicOnion (`09_`)
- [09_magiconion_rpc_and_streaminghub.md](references/09_magiconion_rpc_and_streaminghub.md): `IService<T>`, `[MagicOnionClientGeneration]`, `IStreamingHub` groups, JWT + `IClientFilter`, server/hub filters, `MemoryPack` bounded provider, JSON transcoding, AOT, OTel meter, `ReturnStatusException`, and diffs.

### SuperSocket & MCP Transports (`10_`)
- [10_supersocket_tcp_clients_and_mcp.md](references/10_supersocket_tcp_clients_and_mcp.md): `AsSuperSocketHostBuilder` co-hosting, `CommandLine`/`Terminator`, `FixedHeaderPipelineFilter` overflow guard, `SwitchPipelineFilter`, `EasyClient<T>`, `LiveChat` `RoomService`, `SuperSocket.MCP`, and diffs.

### Architecture, Style, Pipeline & Playbooks (`11_`--`13_`)
- [11_architecture_tradeoffs_and_adr_template.md](references/11_architecture_tradeoffs_and_adr_template.md): Socratic 6-question intake gate, full transport selector matrix, rejected patterns, and 1-page MADR ADR + EARS template.
- [12_style_rules_and_antipattern_diffs.md](references/12_style_rules_and_antipattern_diffs.md): 16 normative RFC 2119 rules, positive replacement table, and cross-transport Bad-to-Good hardening diffs.
- [13_delivery_pipeline_and_playbooks.md](references/13_delivery_pipeline_and_playbooks.md): Gated 6-phase pipeline (`GATE-1`--`GATE-3`, 3-cycle cap, rollback), task playbooks, and diagnostic quick reference.

## Bundled Examples

- [examples/README.md](examples/README.md): Index of four original `.NET 8--10` MIT feature skeletons (not standalone compilable projects):
  - `grpc_streaming_interceptor/` -- Bounded `AddGrpc`/`AddGrpcClient`, call-context propagation, correlation interceptor, single-writer duplex `Channel<T>`.
  - `signalr_typed_backplane/` -- `Hub<TReceiver>`, tenant claim check, keyed DI, Redis backplane, `TypedSignalR.Client`, `JitteredRetryPolicy`, `IHubConnectionObserver`, `JsonSerializerContext`.
  - `sse_websocket_backpressure/` -- `.NET 10` `TypedResults.ServerSentEvents`, `SseParser`, bounded `IObservable` bridge, `WebSocketStream` + classic bounded loop, per-session fanout.
  - `kestrel_namedpipe_transport/` -- Bounded length-prefixed framing, `ConnectionHandler` with TLS 1.2+ floor, UDS `ConnectCallback`, hardened DNS caching factory.

## Pre-Flight Checklist

- [ ] Target TFM is strictly `net8.0`, `net9.0`, or `net10.0` (zero post-`.NET 10` previews, zero EOL `net5.0` sample code).
- [ ] `[Authorize]` (or deny-by-default `FallbackPolicy`) covers every gRPC service, SignalR hub, WebSocket route, SSE endpoint, and admin API.
- [ ] Explicit finite caps are set: `MaxReceiveMessageSize`, `MaxSendMessageSize`, `MaximumReceiveMessageSize`, `StreamBufferCapacity`, `MaxPackageLength`, and `maxFrameBytes`.
- [ ] Edge gRPC calls supply `deadline:`; intermediate hops call `EnableCallContextPropagation`; `RetryPolicy` targets idempotent methods only.
- [ ] Non-thread-safe `IServerStreamWriter.WriteAsync` and `WebSocket.SendAsync` serialize through one single-reader bounded `Channel<T>` completed in `finally`.
- [ ] SignalR clients use `Hub<TClient>`, `TypedSignalR.Client`, dynamic `AccessTokenProvider`, jittered backoff, and Redis/Azure backplane for `>= 2` pods.
- [ ] `?access_token=` extraction is scoped to hub routes only and scrubbed from request/proxy logs.
- [ ] `WebSocketOptions.AllowedOrigins` lists exact HTTPS origins; `KeepAliveInterval`, `KeepAliveTimeout`, and `CloseOutputAsync` are configured.
- [ ] `.NET 10` SSE emits `X-Accel-Buffering: no` and `Cache-Control: no-cache`; C# clients use `ResponseHeadersRead` and `SseParser.Create`.
- [ ] Zero `IObservable<T>.ToAsyncEnumerable()` bridges; zero `AllowAnyRemoteCertificate`, dev JWT keys, or remote `Environment.Exit(0)`.
- [ ] Custom binary headers check `length >= 0 && length <= maxBodyBytes` with `checked(HeaderSize + length)` before slicing; `Results.Stream` checks canonical paths before returning HTTP `200`.
- [ ] Local IPC uses `ListenUnixSocket` (`0700` dir / `0600` socket) or `ListenNamedPipe` (restrictive `PipeSecurity` ACL) instead of open `localhost` TCP.
- [ ] MagicOnion clients declare `[MagicOnionClientGeneration]`, Swagger/gRPC reflection are gated off in Production, and `ReturnStatusException` hides internals.
- [ ] Code uses `internal sealed` defaults, immutable DTOs, explicit `CancellationToken`, and zero unflagged `null!`/`default!`/`!.`.
