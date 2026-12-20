# Distributed Systems, YARP & Messaging Gate Rules (<= .NET 10)

Distilled from cross-source engineering best practices and official documentation.

| Rule ID | Severity | Category | Condition Detected | Remediation |
| --- | --- | --- | --- | --- |
| `DIST001` | `ERROR` | Anti-Pattern | Obsolete `KnownNetworks` (`ASPDEPR005`) | Use `KnownIPNetworks` + `System.Net.IPNetwork.Parse(...)` |
| `DIST002` | `ERROR` | Anti-Pattern | `KnownIPNetworks.Clear` with no `.Add(...)` | Add explicit ingress proxy CIDRs and `ForwardLimit` |
| `DIST003` | `ERROR` | Anti-Pattern | `BasicAckAsync` inside `catch` block | Route failed messages via `BasicNackAsync(..., requeue: false)` to DLX |
| `DIST004` | `WARN` | Anti-Pattern | `PersistKeysToStackExchangeRedis` without nearby `ProtectKeysWith*` | Encrypt Data Protection key ring with KMS / X.509 cert |
| `DIST005` | `WARN` | Best Practice | `ConnectionMultiplexer.Connect(...)` | Register as singleton with TLS and Redis ACLs |
| `DIST006` | `WARN` | Anti-Pattern | `TryAcquireLockAsync(...)` | Link `handle.HandleLostToken` and pair with DB fencing token |
| `DIST007` | `WARN` | Anti-Pattern | `AddRateLimiter` usage | Note per-node scope; enforce cluster quotas at gateway or Redis Lua |

## False-Positive & Suppression Notes

- `DIST004` checks 350 chars after `PersistKeysToStackExchangeRedis`; ignore if `ProtectKeysWith*` is chained on a separate helper.
- `DIST007` is informational for single-instance services.
