# Real-Time, Streaming & Non-HTTP Audit Rubric (`.NET 8--10`)

## Contents

- [1. gRPC, SignalR & WebSockets](#1-grpc-signalr--websockets)
- [2. SSE, JSON Streaming & Non-HTTP Protocols](#2-sse-json-streaming--non-http-protocols)
- [3. Conditional Boundary Checks](#3-conditional-boundary-checks)
- [4. Pass 2 False-Positive Filter Checklist](#4-pass-2-false-positive-filter-checklist)

## 1. gRPC, SignalR & WebSockets

| Rule ID | Severity | Anti-Pattern | Pass 2 Verification | Recommended Replacement |
| --- | --- | --- | --- | --- |
| Anti-Pattern | `BLOCK` | Bi-di gRPC loop missing `[Authorize]`, `deadline:`, `MaxReceiveMessageSize`, or calling `responseStream.WriteAsync` concurrently from multiple tasks | Check global `FallbackPolicy`, `GrpcServiceOptions`, and single-writer channel | `AddGrpcClient` + `EnableCallContextPropagation`, `BoundedChannelOptions(SingleReader = true)`, `[Authorize]` |
| Anti-Pattern | `BLOCK` | Raw HTTP/2 full-duplex copied from EOL `davidfowl/StreamingSample` (`net5.0`, no `LICENSE`) | Check `.csproj` TFM and custom `PostStreamContent` patterns | Use gRPC or SignalR; if raw HTTP/2 required, implement on `.NET 8/10` `PipeReader`/`PipeWriter` |
| Anti-Pattern | `BLOCK` | Unauthenticated SignalR hubs, untyped magic-string `SendAsync` typos on critical paths, static `Authorization` header (breaks refresh), or dev JWT keys | Check `FallbackPolicy`, `AccessTokenProvider`, and `Group` tenant checks | `[Authorize]` + `Hub<TClient>` + `TypedSignalR.Client` + dynamic `AccessTokenProvider` + jittered reconnect |

## 2. SSE, JSON Streaming & Non-HTTP Protocols

| Rule ID | Severity | Anti-Pattern | Pass 2 Verification | Recommended Replacement |
| --- | --- | --- | --- | --- |
| Anti-Pattern | `BLOCK` | `BedrockFramework` `LengthPrefixedProtocol` missing `length < 0 \|\| length > maxFrameBytes`, or calling `AllowAnyRemoteCertificate` / PFX `"testcert"` | Check exact bounds comparison before `Slice` and TLS options | Explicit `if (len < 0 \|\| len > maxBodyBytes) throw` + real TLS cert validation |
| Anti-Pattern | `BLOCK` | Plaintext Telnet / `SuperSocket` bound to `"Any"` with no TLS, auth, `MaxPackageLength`, or remote `"quit"` calling `Environment.Exit(0)` | Inspect `ServerOptions` and command handlers | Enable TLS, auth state machine, `MaxPackageLength`, `MaxConnectionNumber`, idle timeouts |
| Anti-Pattern | `BLOCK` | Calling `observable.ToAsyncEnumerable` (`dotnet/reactive`) to feed SSE or `IAsyncEnumerable<T>` endpoints (unbounded `ConcurrentQueue<T>`) | Confirm producer is push-based `IObservable<T>` without capacity cap | Bridge via `Channel.CreateBounded<T>` with explicit `FullMode` and `CancellationToken` |
| Anti-Pattern | `BLOCK` | Route-to-path interpolation (`$"wwwroot/img/{name}"`) or opening upstream resources *inside* `Results.Stream` callback (committed HTTP 200) | Check canonical path check (`Path.GetFullPath` + prefix) and pre-stream validation | Allowlist IDs, verify canonical root, open/validate resources *before* returning `TypedResults.Stream` |

### Minimal Bad -> Good Diff (Original `.NET 10` Bounded TCP Header)

```diff
- if (!reader.TryReadBigEndian(out int length) || reader.Remaining < length)
-     return false;
+ if (!reader.TryReadBigEndian(out int length))
+     return false;
+ if (length < 0 || length > MaxFrameBytes)
+     throw new InvalidDataException($"Frame length out of bounds: {length}");
+ if (reader.Remaining < length)
+     return false;
```

## 3. Conditional Boundary Checks

- **gRPC Chunked File Streaming**: Flag `CONCERNS` if serving multi-GB public/CDN-cacheable files (prefer HTTP Range / pre-signed object storage) or missing total byte cap / `CancellationToken`.
- **Classic WebSockets / `.NET 10` `WebSocketStream`**: Flag `BLOCK` if `WebSocketOptions.AllowedOrigins`, auth, `KeepAliveInterval`, or `maxFrameBytes` are missing.
- **gRPC-Web**: Flag `CONCERNS` if enabled on native HTTP/2-capable internal meshes or when bi-di streaming is expected.
- **`SuperSocket` / `SerialPort.BaseStream`**: Flag `CONCERNS` if `SerialPort` is treated as a Kestrel transport instead of a `BackgroundService` bridge with exclusive lock and network TLS.
- **Unix Domain Sockets / Named Pipes**: Flag `CONCERNS` if socket file lacks `0600` / restrictive `PipeSecurity` ACLs.

## 4. Pass 2 False-Positive Filter Checklist

- `[ ]` Confirm `responseStream.WriteAsync` is NOT already serialized behind a lock or `SingleReader = true` channel before filing.
- `[ ]` Confirm `X-Accel-Buffering: no` is noted only as `CONCERNS` on SSE endpoints (not `BLOCK`).
- `[ ]` Verify `TypedResults.ServerSentEvents` is used on `.NET 10` rather than flagging manual framing already replaced.
- `[ ]` Verify `FallbackPolicy` before flagging missing `[Authorize]` on a hub or gRPC service.
