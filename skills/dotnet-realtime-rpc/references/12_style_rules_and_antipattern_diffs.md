# 12: Normative Style Rules & Cross-Transport Hardening Diffs (.NET 8--10)

## Contents

- [1. Normative Rules (RFC 2119)](#1-normative-rules-rfc-2119)
- [2. Positive Replacement Table](#2-positive-replacement-table)
- [3. Cross-Transport High-Signal Hardening Diffs](#3-cross-transport-high-signal-hardening-diffs)
- [4. Quick Verification Checklist](#4-quick-verification-checklist)

## 1. Normative Rules (RFC 2119)

1. Every gRPC service, SignalR hub, WebSocket route, and SSE endpoint **MUST**
   enforce `[Authorize]` or inherit a deny-by-default `FallbackPolicy`.
2. gRPC servers and clients **MUST** configure explicit
   `MaxReceiveMessageSize` and `MaxSendMessageSize`.
3. Intermediate gRPC services **MUST** call `EnableCallContextPropagation` on
   `AddGrpcClient<T>`; edge callers **MUST** supply explicit `deadline:`.
4. Concurrent gRPC bi-di writers and WebSocket broadcasters **MUST** serialize
   `WriteAsync` / `SendAsync` calls through one single-reader bounded
   `Channel<T>` (`BoundedChannelOptions`).
5. SignalR hubs **SHOULD** derive from strongly typed `Hub<TClient>` with
   source-generated `TypedSignalR.Client` proxies and dynamic
   `AccessTokenProvider`.
6. SignalR clients **MUST** configure bounded, jittered
   `WithAutomaticReconnect(...)`; multi-node hubs **MUST** add a Redis or Azure
   backplane.
7. WebSocket endpoints **MUST** restrict `AllowedOrigins`, set finite
   `KeepAliveInterval` / `KeepAliveTimeout`, and cap `maxFrameBytes`.
8. `.NET 10` SSE routes **MUST** use `TypedResults.ServerSentEvents`, set
   `Cache-Control: no-cache` and `X-Accel-Buffering: no`, and consume via
   `SseParser` with `HttpCompletionOption.ResponseHeadersRead` on C# clients.
9. Push-to-pull bridges **MUST NOT** call `IObservable<T>.ToAsyncEnumerable()`;
   they **MUST** use a bounded `Channel<T>` with explicit `FullMode`.
10. Local same-host IPC **SHOULD** use `ListenUnixSocket` (`chmod 0600` inside a
    `0700` dir) or `ListenNamedPipe` (restrictive `PipeSecurity` ACL) instead
    of unauthenticated `localhost` TCP.
11. Custom TCP/binary frames **MUST** verify
    `length >= 0 && length <= maxBytes` (and `checked(HeaderSize + length)`)
    before slicing or allocating.
12. `Results.Stream` handlers **MUST** validate canonical paths and open
    resources **before** committing HTTP `200`.
13. Hubs, RPC services, and stream handlers **MUST** ban `null!`, `default!`,
    `!.`, and gratuitous `return null;`; return typed statuses, `Option<T>`, or
    empty collections.
14. Stream messages and hub DTOs **MUST** be immutable (`sealed record`,
    `readonly record struct`, `ImmutableArray<T>`).
15. Frame handlers **SHOULD** use `ReadOnlySequence<byte>`, `PipeReader`,
    `ArrayPool<byte>.Shared`, `ByteString.Memory`, and `Slice` instead of
    `.ToArray()` copies.
16. Concrete hubs, gRPC services, interceptors, filters, and protocol handlers
    **MUST** default to `internal sealed` (`public` only for exported
    contracts).

## 2. Positive Replacement Table

| Use This (Preferred Idiom) | Instead Of (Risky / Legacy Form) |
| --- | --- |
| Bounded single-reader `Channel<T>` for gRPC/WS writes | Concurrent `WriteAsync` / `SendAsync` from multiple tasks |
| `AddGrpcClient<T>.EnableCallContextPropagation()` | `new GrpcChannel` per call without deadline |
| `Hub<TClient>` + `TypedSignalR.Client` | Untyped `Clients.All.SendAsync("MagicStr")` |
| `AccessTokenProvider` + jittered `IRetryPolicy` | Static `Authorization` header + zero-delay reconnect |
| `TypedResults.ServerSentEvents` (`.NET 10`) | Manual `WriteAsync($"data: {json}\n\n")` |
| Bounded `Channel<T>` bridging `IObservable<T>` | `observable.ToAsyncEnumerable()` (unbounded queue) |
| `ListenUnixSocket` / `ListenNamedPipe` with ACLs | Unauthenticated `localhost:5000` IPC |
| Canonical path check before `TypedResults.Stream` | `$"wwwroot/img/{routeId}"` inside callback |
| `[MagicOnionClientGeneration]` + `ReturnStatusException` | Runtime IL emit + raw `ex.ToString()` details |
| `checked(HeaderSize + bodyLength)` in frame filter | Unchecked `int` length addition / negative slice |

## 3. Cross-Transport High-Signal Hardening Diffs

### Unchecked Frame Header & TLS Bypass

```diff
- if (!reader.TryReadBigEndian(out int length) || reader.Remaining < length)
-     return false;
- tlsOptions.AllowAnyRemoteCertificate();
+ if (!reader.TryReadBigEndian(out int length)) return false;
+ if (length < 0 || length > MaxFrameBytes)
+     throw new InvalidDataException($"Frame length out of bounds: {length}");
+ if (reader.Remaining < length) return false;
+ // Validate real server/client X.509 chains with online revocation.
```

### `Results.Stream` Path Traversal & Committed-200 Error

```diff
- app.MapGet("/img/{name}", (string name) =>
-     TypedResults.Stream(async output =>
-     {
-         await using var fs = File.OpenRead($"wwwroot/img/{name}");
-         await fs.CopyToAsync(output);
-     }));
+ app.MapGet("/img/{id:guid}", [Authorize] async (Guid id, ImageCatalog catalog, CancellationToken ct) =>
+ {
+     var stream = await catalog.TryOpenCanonicalAsync(id, ct);
+     return stream is null ? Results.NotFound() : TypedResults.Stream(stream, "image/png");
+ });
```

### Remote Command Process Kill

```diff
- if (cmd == "quit") { Environment.Exit(0); }
+ if (cmd == "quit") { await session.CloseAsync(CloseReason.LocalClosing); }
```

### Scope Exclusions

- Never copy EOL `net5.0` `StreamingSample` (no `LICENSE`) or unhardened
  `BedrockFramework` demo shortcuts (`AllowAnyRemoteCertificate`, `"testcert"`).

## 4. Quick Verification Checklist

- [ ] `[Authorize]` or `FallbackPolicy` protects all gRPC, SignalR, WebSocket, and SSE endpoints.
- [ ] All message, package, frame, and channel caps are finite and positive.
- [ ] Intermediate `AddGrpcClient<T>` enables call-context propagation; edge calls set `deadline:`.
- [ ] Bi-di gRPC and WebSocket sends serialize through single-reader bounded `Channel<T>`.
- [ ] SignalR uses `Hub<TClient>`, `AccessTokenProvider`, tenant group checks, and jittered backoff.
- [ ] `WebSocketOptions.AllowedOrigins` lists exact HTTPS origins only.
- [ ] Zero `IObservable<T>.ToAsyncEnumerable()` bridges exist on streaming endpoints.
- [ ] Local IPC enforces Unix socket/Named Pipe ACLs; custom TCP checks `0 <= len <= maxBytes`.
- [ ] `Results.Stream` validates canonical paths before returning HTTP `200`.
