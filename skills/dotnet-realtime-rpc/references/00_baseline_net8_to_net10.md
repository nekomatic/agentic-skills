# 00: .NET 8--10 Baseline, Package Matrix & Provenance

## Contents

- [1. Target Framework & API Availability Matrix](#1-target-framework--api-availability-matrix)
- [2. Ecosystem Packages, Native AOT & Licenses](#2-ecosystem-packages-native-aot--licenses)
- [3. Upstream Source Provenance & Licensing Notice](#3-upstream-source-provenance--licensing-notice)
- [4. C# Design Hygiene Baseline](#4-c-design-hygiene-baseline)

## 1. Target Framework & API Availability Matrix

Support strictly `net8.0`, `net9.0`, and `net10.0`. Exclude post-`.NET 10`
preview APIs and never deploy EOL `net5.0` samples.

| Capability / API | `.NET 8` | `.NET 9` | `.NET 10` | Notes |
| --- | :---: | :---: | :---: | --- |
| `AddGrpc`, `AddGrpcClient<T>`, `EnableCallContextPropagation` | `[+]` | `[+]` | `[+]` | Reuse via DI factory; never `new GrpcChannel` per call |
| `IServerStreamWriter<T>`, `IAsyncStreamReader<T>` | `[+]` | `[+]` | `[+]` | Single-reader bounded `Channel<T>` required for concurrent writes |
| `Hub<TClient>`, `[FromKeyedServices]` on hub methods | `[+]` | `[+]` | `[+]` | Combine with `TypedSignalR.Client` for zero-magic-string clients |
| `AcceptWebSocketAsync`, `ValueWebSocketReceiveResult` | `[+]` | `[+]` | `[+]` | Set `AllowedOrigins`, `KeepAliveInterval`, and message caps |
| `WebSocketOptions.KeepAliveTimeout` | `[-]` | `[+]` | `[+]` | Detects silent half-open TCP peers after ping |
| `WebSocketStream.Create(...)` | `[-]` | `[-]` | `[+]` | Wraps `WebSocket` as `Stream` for `StreamReader`/JSON APIs |
| `System.Net.ServerSentEvents.SseParser` | `[-]` | `[+]` | `[+]` | Streaming client parser with `HttpCompletionOption.ResponseHeadersRead` |
| `TypedResults.ServerSentEvents`, `Results.ServerSentEvents`, `SseItem<T>` | `[-]` | `[-]` | `[+]` | Built-in Minimal API SSE framing and `Last-Event-ID` support |
| `X509CertificateLoader.LoadPkcs12FromFile` | `[-]` | `[+]` | `[+]` | Replaces obsolete `new X509Certificate2(path, pwd)` constructors |
| Kestrel `ListenUnixSocket`, `ListenNamedPipe`, `ConnectionHandler` | `[+]` | `[+]` | `[+]` | Set OS ACLs (`0600` socket / `PipeSecurity` ACL) |
| HTTP/3 (QUIC) `HttpProtocols.Http1AndHttp2AndHttp3` | `[+]` | `[+]` | `[+]` | Requires `libmsquic` and UDP 443 ingress |

## 2. Ecosystem Packages, Native AOT & Licenses

| Package Family | License | Native AOT Status | Key Caveats |
| --- | --- | --- | --- |
| `Grpc.AspNetCore`, `Grpc.Net.Client`, `Grpc.Net.ClientFactory` | Apache-2.0 | Good for standard generated Protobuf stubs | Reflection and JSON transcoding require extra care |
| `Grpc.AspNetCore.Web`, `Grpc.Net.Client.Web` | Apache-2.0 | Good | Browser unary and server-stream only (no client/duplex) |
| `Grpc.StatusProto` | Apache-2.0 | Good | Rich `Google.Rpc.Status` / `BadRequest.FieldViolation` |
| `Microsoft.AspNetCore.Grpc.JsonTranscoding` | MIT | Caution | Verify `[Authorize]` and body-size caps apply equally |
| `Microsoft.AspNetCore.SignalR.Client` / `StackExchangeRedis` | MIT | Caution | Pair JSON protocol with `JsonSerializerContext` |
| `TypedSignalR.Client` + `.Attributes` | MIT | Strong for proxy dispatch | Eliminates runtime magic-string reflection proxies |
| `MagicOnion.Server` / `.Client` / `.MemoryPack` | MIT | Client strong with `[MagicOnionClientGeneration]` | Match serializer provider across server and all clients |
| `MagicOnion.Server.JsonTranscoding` | MIT | Caution | Unary HTTP/JSON only; `IStreamingHub` requires gRPC |
| `SuperSocket.Server` / `.ProtoBase` / `.Command` / `.Client` / `.MCP` | Apache-2.0 | Caution | Command reflection needs care; explicit delegates work cleanly |
| `Bedrock.Framework` | MIT | Strong | Reference samples require bounds and TLS hardening |
| `Nerdbank.Streams` | MIT | Strong | Authenticate underlying transport before multiplexing |

## 3. Upstream Source Provenance & Licensing Notice

All code examples in this skill are original `.NET 8--10` MIT-licensed
illustrations distilled from cross-source engineering patterns and the pinned
upstream baselines below (no third-party source is copied verbatim):

| Upstream Source | Pinned Ref | License | Primary Coverage |
| --- | --- | --- | --- |
| `grpc/grpc-dotnet` | `master @ 7c1a477` | Apache-2.0 | gRPC unary, streaming, duplex, interceptors, errors, retries, LB, mTLS, gRPC-Web, transcoding, marshallers, UDS |
| `nenoNaninu/TypedSignalR.Client` | `master @ bb3f74c` | MIT | Strongly typed SignalR contracts, source-gen proxies, `IHubConnectionObserver`, `TSRC000`--`TSRC008` |
| `Cysharp/MagicOnion` | `main @ 37a5515` | MIT | Code-first `IService`, `IStreamingHub`, filters, MemoryPack, JSON transcoding, AOT, metrics |
| `kerryjiang/SuperSocket` | `master @ 58406a9` | Apache-2.0 | Host builder, pipeline filters, `EasyClient`, `LiveChat`, `WebSocketPushServer`, `SuperSocket.MCP` |
| `davidfowl/BedrockFramework` | `main @ 587e46d` | MIT | Kestrel `ConnectionHandler`, `IMessageReader`/`IMessageWriter`, `ClientBuilder`, DNS caching |
| `AArnott/Nerdbank.Streams` | `main @ ad92bde` | MIT | `UsePipe`, `MultiplexingStream`, `PrefixingBufferWriter`, `FullDuplexStream`, `MonitoringStream`, `ReadSlice` |
| `davidfowl/StreamingSample` | `master @ 0203579` | **None (EOL `net5.0`)** | Concept-only contrast for HTTP/2 full-duplex; **zero code copied** |

## 4. C# Design Hygiene Baseline

Apply these defaults consistently across every real-time service, hub, client,
and custom protocol handler:

- **Visibility**: Default concrete types (`*Service`, `*Hub`, `*Interceptor`,
  `*Filter`, `*Handler`) to `internal sealed`. Reserve `public` for exported
  contracts and library API surfaces.
- **Nullability**: Prohibit unflagged `null!`, `default!`, and `!.`
  suppressions. Fail fast on missing config with
  `?? throw new InvalidOperationException("...")`, or return typed status /
  `Option<T>` / empty collections.
- **Immutability**: Model wire DTOs, events, and parsed frames as
  `sealed record`, `readonly record struct`, `required init`, or
  `ImmutableArray<T>`.
- **Zero-Copy Hot Paths**: Prefer `ReadOnlySequence<byte>`, `SequenceReader<byte>`,
  `PipeReader`/`PipeWriter`, `ByteString.Memory`, `ArrayPool<byte>.Shared`
  (returned in `finally`), and `ValueWebSocketReceiveResult` over `.ToArray()`
  and per-message heap allocations.
- **Cancellation & Disposal**: Forward `CancellationToken` /
  `ServerCallContext.CancellationToken` / `HubCallerContext.ConnectionAborted` /
  `ConnectionContext.ConnectionClosed` to every async I/O call. Always dispose
  `Grpc` streaming calls, `HubConnection`, receiver subscriptions,
  `MultiplexingStream`, `ReadSlice`, and `PeriodicTimer` instances.
