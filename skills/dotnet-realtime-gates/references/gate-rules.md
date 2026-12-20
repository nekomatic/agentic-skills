# Realtime, Streaming & RPC Static Gate Rules (<= .NET 10)

Distilled from cross-source engineering best practices and official documentation.

| Rule ID | Severity | Category | Condition Detected | Remediation |
| --- | --- | --- | --- | --- |
| `RT001` | `ERROR` | Anti-Pattern | SignalR `MaximumReceiveMessageSize = null` | Set explicit finite limit (e.g., `64 * 1024` bytes) |
| `RT002` | `ERROR` | Anti-Pattern | gRPC `MaxReceiveMessageSize = null` | Set explicit limit (e.g., `4 * 1024 * 1024` bytes) |
| `RT003` | `WARN` | Anti-Pattern | `ToAsyncEnumerable` unbounded Rx bridge | Bridge through bounded `Channel` with drop/wait policy |
| `RT004` | `WARN` | Best Practice | SignalR `Hub` class without nearby `[Authorize]` | Add `[Authorize]` or document anonymous hub contract |
| `RT005` | `WARN` | Best Practice | `AcceptWebSocketAsync` call | Enforce max message bytes, keep-alive, and clean close frame handling |
| `RT006` | `WARN` | Best Practice | `GrpcChannel.ForAddress("http://...")` | Use `https://` TLS outside loopback/mTLS mesh |
| `RT007` | `WARN` | Anti-Pattern | `KeepAliveInterval = Timeout.InfiniteTimeSpan` | Restore finite keep-alive + client timeout |

## False-Positive & Suppression Notes

- `RT004` checks only 120 chars before `class X: Hub`; ignore if fallback policy globally requires auth.
- `RT006` may be acceptable strictly inside isolated `localhost` integration tests.
