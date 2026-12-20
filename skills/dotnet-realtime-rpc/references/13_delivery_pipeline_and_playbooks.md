# 13: Delivery Pipeline, Task Playbooks & Diagnostics (.NET 8--10)

## Contents

- [1. Gated 6-Phase Delivery Pipeline](#1-gated-6-phase-delivery-pipeline)
- [2. Stop-Gates, Retry Caps & Rollback Protocol](#2-stop-gates-retry-caps--rollback-protocol)
- [3. Per-Phase Exit Checklists](#3-per-phase-exit-checklists)
- [4. Common Task Playbooks](#4-common-task-playbooks)
- [5. Diagnostic Quick Reference](#5-diagnostic-quick-reference)

## 1. Gated 6-Phase Delivery Pipeline

`1. Discover -> 2. Plan -> 3. Implement -> 4. Verify -> 5. Hardening -> 6. Sign-Off`

| Phase | Core Activity | Exit Gate |
| --- | --- | --- |
| 1. Discover | Inventory streaming endpoints, `.proto`/hub contracts, auth coverage, caps, deadlines, keep-alives, `ToAsyncEnumerable()`, and raw TCP/EOL usage. | Transport & DoS-risk inventory complete. |
| 2. Plan | Select narrowest transport, bounded `Channel<T>` strategy, backplane scale-out, and rollback plan (see `11_architecture_tradeoffs_and_adr_template.md`). | **GATE-1** approved for contract/protocol changes. |
| 3. Implement | Add `AddGrpcClient` call propagation, single-writer bounded `Channel<T>`, `Hub<TClient>`, `TypedResults.ServerSentEvents`, `X-Accel-Buffering: no`, and checked frame headers. | Clean diff; explicit bounds on every stream. |
| 4. Verify | Test cancellation/disconnects, slow-consumer backpressure, concurrent writes, oversized/negative frame lengths, `401`/`403`, and token refresh on reconnect. | All boundary and fault tests pass. |
| 5. Hardening | Confirm IPC ACLs (`0600` / `PipeSecurity`), `AllowedOrigins`, TLS 1.2+/1.3 floor, `MaxPackageLength`, keep-alives, and Redis backplane config. | **GATE-2** / **GATE-3** approved. |
| 6. Sign-Off | Document stream limits, proxy buffering settings, rollback steps, and hand off for independent read-only review. | All items `[+]` or waived. |

## 2. Stop-Gates, Retry Caps & Rollback Protocol

| Gate | Trigger | Required Before Proceeding |
| --- | --- | --- |
| **GATE-1** (Contract / Protocol) | Breaking `.proto` field numbers, renaming SignalR hub methods, exposing raw TCP/`SuperSocket` or WebSockets publicly, or bridging `SerialPort`. | Client compatibility check, TLS/auth design, and rollback plan approved. |
| **GATE-2** (Scale-Out / Backplane) | Adding/changing Redis backplane, gRPC-Web downgrade, HTTP/3 UDP 443 listeners, or raising `MaxReceiveMessageSize` in production. | Memory budget (`connections * buffer`), proxy HTTP/2/UDP checks, and HA plan approved. |
| **GATE-3** (Prod Rollout) | Cutting over live real-time endpoints, changing IPC ACLs (`0600` / `PipeSecurity`), or retiring polling/HTTP endpoints. | Drain/reconnect jitter verified (no thundering herd) and rollback tag ready. |

- **Fix-Cycle Cap**: Max **3** fix cycles in Phase 4 (`Verify`) for HTTP/2 frame
  races, cancellation hangs, or framing edge-case failures. Escalate with
  thread/channel diagnostics after 3 cycles.
- **No Unbounded Fallback**: Never revert a failing bounded `Channel<T>` to
  `Channel.CreateUnbounded` or `ToAsyncEnumerable()` to unblock a test.
- **Rollback Checks**: Keep `.proto` fields/hub methods backward compatible
  during rolling upgrades, and revert proxy buffering or HTTP/3 toggles
  independently if edge paths drop frames.

## 3. Per-Phase Exit Checklists

### Phase 1: Discover
- [ ] Target TFM confirmed within `net8.0`, `net9.0`, or `net10.0` (zero `net5.0` EOL samples; zero post-`.NET 10` previews).
- [ ] Missing `[Authorize]`, concurrent `WriteAsync`/`SendAsync`, unbounded queues, and missing deadlines cataloged.
- [ ] Custom TCP/frame parsers checked for unchecked lengths, plaintext listeners, or `AllowAnyRemoteCertificate`.

### Phase 2: Plan
- [ ] **GATE-1** / **GATE-2** approved where triggered.
- [ ] Per-connection buffer cap, max concurrent connections, max stream duration, and overflow mode (`Wait` vs `DropOldest`) budgeted.
- [ ] Reverse-proxy compatibility verified (`X-Accel-Buffering: no`, HTTP/2 vs gRPC-Web, idle timeouts).

### Phase 3: Implement
- [ ] gRPC bounds, `EnableCallContextPropagation`, edge `deadline:`, and single-reader bounded `Channel<T>` wired.
- [ ] SignalR `Hub<TClient>`, tenant group checks, dynamic `AccessTokenProvider`, and jittered `IRetryPolicy` wired.
- [ ] `.NET 10` SSE uses `TypedResults.ServerSentEvents` + `X-Accel-Buffering: no`; clients use `SseParser` + `ResponseHeadersRead`.
- [ ] Local IPC uses UDS/Named Pipes with ACLs; binary filters check `0 <= len <= maxBytes` and `checked(HeaderSize + len)`.

### Phase 4: Verify
- [ ] Auth tests confirm `401`/`Unauthenticated` and rejected unauthorized group joins.
- [ ] Backpressure test confirms slow consumers cap RAM within `capacity * maxItemBytes`.
- [ ] Malformed frame tests confirm `-1` and `> maxBytes` fail cleanly with `InvalidDataException` / `ProtocolException`.
- [ ] SignalR reconnect test confirms JWT refresh via `AccessTokenProvider`.
- [ ] Path-traversal test confirms `../` inputs fail before HTTP `200` is committed.

### Phase 5: Hardening
- [ ] Zero `null!`/`default!`/`!.` suppressions; `internal sealed` defaults; immutable DTOs; zero-copy buffers.
- [ ] HTTP/2, SignalR, WebSocket, and SSE keep-alives active.
- [ ] `AllowedOrigins` explicit, Redis backplane enabled for `> 1` pod, IPC ACLs applied.
- [ ] Zero dev JWT keys, `Environment.Exit(0)` remote commands, or `AllowAnyRemoteCertificate`.

### Phase 6: Sign-Off
- [ ] Reconnect-storm, connection-count, and stream-drop alerts configured.
- [ ] Rollback tag verified; summary documents transport, limits, TFM, and rollback steps.

```markdown
### Pipeline Summary: dotnet-realtime-rpc
- Target TFM: net8.0 | net9.0 | net10.0 | Transport: <gRPC|SignalR|SSE|WS|IPC|TCP|MagicOnion|SuperSocket>
- Phase Reached: <1..6> | Status: [+] COMPLETE | [ ] AWAITING GATE-<1|2|3> | [-] ESCALATED
- Fix Cycles Used: <N>/3
- Stop-Gates Cleared: GATE-1 [ ] GATE-2 [ ] GATE-3 [ ]
- Limits: MaxMsg=<bytes> ChannelCap=<N> KeepAlive=<s>
- Rollback Artifact / Toggle: <tag or flag>
```

## 4. Common Task Playbooks

| Task | Load References (in order) | Key Pitfall to Avoid |
| --- | --- | --- |
| New S2S gRPC duplex stream | `01_`, `02_` | Concurrent `IServerStreamWriter.WriteAsync` and missing deadlines |
| Browser gRPC via Blazor WASM | `03_` | Expecting duplex streaming or enabling gRPC-Web globally |
| Multi-pod SignalR live dashboard | `04_`, `05_` | Missing Redis backplane, tenant group check, or query-token scrubbing |
| `.NET 10` AI/event SSE feed | `07_` | Missing `X-Accel-Buffering: no`, newline injection, or `ToAsyncEnumerable()` |
| Custom WebSocket binary protocol | `06_` | Missing `AllowedOrigins` (CSWSH) or unbounded `EndOfMessage` loop |
| Same-host sidecar IPC | `08_`, `03_` | Open `localhost` TCP instead of ACL-protected UDS/Named Pipe |
| C#-to-C# AOT RPC + rooms | `09_` | Missing `[MagicOnionClientGeneration]` or serializer mismatch |
| Legacy binary TCP or MCP host | `10_` | Unchecked `HeaderSize + bodyLength` overflow or `Environment.Exit(0)` |

## 5. Diagnostic Quick Reference

| Code / Symptom | Meaning / Root Cause | Fix |
| --- | --- | --- |
| `TSRC001`--`TSRC008` | `TypedSignalR.Client` invalid hub/receiver interface (properties, `void`, CT on non-stream, `Task<T>` upload) | Keep methods-only interfaces; CT on server-streaming only (`04_`) |
| `IL2026` / `IL3050` | Trimming / AOT warning (missing `JsonSerializerContext` or `[MagicOnionClientGeneration]`) | Add source-gen contexts; never suppress with `[UnconditionalSuppressMessage]` |
| `InvalidOperationException` on gRPC/WS write | Concurrent `WriteAsync` / `SendAsync` on same stream/socket | Funnel through single-reader bounded `Channel<T>` (`01_`, `06_`) |
| `StatusCode.DeadlineExceeded` / hung calls | Missing `EnableCallContextPropagation` or infinite wait on disconnect | Propagate call context + finite edge `deadline:` (`02_`) |
| `ResourceExhausted` / WS `1009` | Payload exceeded `MaxReceiveMessageSize` or `maxMessageBytes` | Keep finite cap; chunk/stream large payloads (`01_`, `06_`) |
| SSE stalls behind NGINX/YARP | Proxy response buffering or idle timeout | Set `X-Accel-Buffering: no`, `Cache-Control: no-cache`, `: keepalive\n\n` (`07_`) |
| `ProtocolException` / negative slice | Invalid binary frame header length or overflow | Check `0 <= len <= MaxBodyBytes` and `checked(HeaderSize + len)` (`08_`, `10_`) |
| SignalR disconnect after JWT expiry | Static `Authorization` header instead of `AccessTokenProvider` | Supply dynamic async `AccessTokenProvider` (`05_`) |
