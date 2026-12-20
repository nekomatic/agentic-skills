# Examples

Curated original `.NET 8--10` (MIT) skeletons showing how the patterns from
`references/` wire together for one focused feature per folder. These folders
are **subsets of C# source files** -- not standalone compilable `.csproj`
projects. Supply the matching host project, `.proto` contracts (for gRPC), and
NuGet packages listed in `references/00_baseline_net8_to_net10.md` before
building.

| Folder | Pairs with reference | Key Patterns Illustrated |
| --- | --- | --- |
| `grpc_streaming_interceptor/` | `references/01_grpc_core_streaming_and_duplex.md`, `references/02_grpc_interceptors_errors_resilience_and_security.md` | Bounded `AddGrpc`/`AddGrpcClient`, HTTP/2 keep-alive, `EnableCallContextPropagation`, correlation interceptor, single-reader bounded `Channel<T>` duplex loop |
| `signalr_typed_backplane/` | `references/04_signalr_typed_hubs_and_source_gen_client.md`, `references/05_signalr_auth_backplane_streaming_and_diffs.md` | Shared `TSRC`-clean contracts, `[Authorize]` `Hub<TReceiver>`, tenant claim guard, keyed DI, Redis backplane, `TypedSignalR.Client`, `JitteredRetryPolicy`, `IHubConnectionObserver`, `JsonSerializerContext` |
| `sse_websocket_backpressure/` | `references/06_websockets_and_websocketstream.md`, `references/07_sse_ndjson_and_http2_streaming.md` | `.NET 10` `TypedResults.ServerSentEvents`, `X-Accel-Buffering: no`, `Last-Event-ID`, `SseParser`, bounded `IObservable<T>` bridge, `WebSocketOptions.AllowedOrigins`, `WebSocketStream`, bounded fragment reassembly, per-session fanout |
| `kestrel_namedpipe_transport/` | `references/08_kestrel_custom_protocols_bedrock_and_ipc.md`, `references/03_grpc_web_transcoding_marshallers_and_uds.md` | Bounded length-prefixed framing (`0 <= len <= max`, `checked`), `PrefixingBufferWriter<byte>`, `ConnectionHandler` TLS 1.2+ floor, Named Pipe & UDS ACL guidance, UDS `ConnectCallback`, hardened DNS-caching factory |

All snippets use `internal sealed` defaults for concrete implementations,
immutable DTOs (`sealed record` / `readonly record struct`), explicit
`CancellationToken` propagation, and zero unflagged `null!`, `default!`, or
`!.` suppressions. Read each folder alongside its paired reference: the
reference explains *why*; the example shows *how the pieces line up*.
