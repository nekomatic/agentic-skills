# Distributed Systems, Messaging & Proxy Audit Rubric (`.NET 8--10`)

Distilled from cross-source engineering best practices and official documentation.

## Contents

- [1. Messaging, Outbox, Cloud Buses & EIP](#1-messaging-outbox-cloud-buses--eip)
- [2. YARP Proxies, Load Balancing & Multi-Node State](#2-yarp-proxies-load-balancing--multi-node-state)
- [3. Conditional Boundary Checks](#3-conditional-boundary-checks)
- [4. Pass 2 False-Positive Filter Checklist](#4-pass-2-false-positive-filter-checklist)

## 1. Messaging, Outbox, Cloud Buses & EIP

| Category | Severity | Anti-Pattern | Pass 2 Verification | Recommended Fix |
| --- | --- | --- | --- | --- |
| Anti-Pattern | `BLOCK` | Dual-write: `await db.SaveChangesAsync(ct); await bus.PublishAsync(evt, ct);` with no outbox table/CDC | Confirm no outbox interceptor (`AddEntityFrameworkOutbox` or custom table) wraps the save | Transactional Outbox + Idempotent Inbox deduplicated by message ID |
| Anti-Pattern | `BLOCK` | `try { Handle; } catch { Log; } finally { BasicAckAsync; }` with no DLX/DLQ (`eShop` `RabbitMQEventBus.cs` L180) | Check broker dead-letter exchange and retry policy | Reject/nack on failure, retry with jittered backoff, route poison messages to DLX/DLQ |
| Anti-Pattern | `CONCERNS` | Logging raw `Dapr` / `AWS.Messaging` headers/metadata, or exposing Dapr subscribe endpoints without `dapr-api-token` | Inspect logger calls and middleware auth checks | Allowlist correlation IDs only; enforce `dapr-api-token` on sidecar->app endpoints |
| Anti-Pattern | `CONCERNS` | In-memory-only saga state (e.g., `HappyMealSaga` sequence) in multi-replica or crash-recoverable workflow | Confirm whether saga must survive restarts/evictions | Persist saga state in durable DB with optimistic concurrency / idempotency |

## 2. YARP Proxies, Load Balancing & Multi-Node State

| Category | Severity | Anti-Pattern | Pass 2 Verification | Recommended Fix |
| --- | --- | --- | --- | --- |
| Anti-Pattern | `BLOCK` | Open forward or HTTP `CONNECT` proxy allowing arbitrary destinations, private CIDRs (`169.254.169.254`), or forwarding untrusted `X-Forwarded-*` / hop-by-hop headers | Inspect YARP routes, `DestinationPrefix`, and transforms | Explicit destination allowlist, `ConnectCallback` SSRF guard, sanitize forwarded headers |
| Anti-Pattern | `BLOCK` | Deprecated `ForwardedHeadersOptions.KnownNetworks` (`ASPDEPR005`) or clearing `KnownProxies`/`KnownIPNetworks` without re-adding proxy CIDRs | Check `.NET 10` TFM and `ForwardLimit` | Configure `KnownIPNetworks.Add(IPNetwork.Parse(...))` + explicit `ForwardLimit` |
| Anti-Pattern | `BLOCK` | Unencrypted Data Protection keys (no Key Vault/cert wrap), Redis without TLS/ACL, or distributed locks ignoring `HandleLostToken` / fencing tokens | Confirm deployment uses >1 node or persists antiforgery/auth cookies | Encrypt DP keys at rest (`ProtectKeysWith...`), require Redis TLS + ACLs, pass `HandleLostToken` / fencing token |
| Anti-Pattern | `CONCERNS` | Single-node in-memory `AddRateLimiter` or `IMemoryCache` assuming global cluster enforcement across >1 pod | Check replica count / K8s HPA config | Move global rate limits / revocation / DPoP replay caches to Redis / edge gateway |

### Minimal Bad -> Good Diff (Original `.NET 10` Ack + Outbox)

```diff
- await db.SaveChangesAsync(ct);
- await bus.PublishAsync(orderCreated, ct); // Dual-write loss window!
+ db.OutboxMessages.Add(OutboxMessage.Create(orderCreated, clock.GetUtcNow()));
+ await db.SaveChangesAsync(ct); // Single atomic DB commit; relay publishes with idempotency key
```

## 3. Conditional Boundary Checks

- **`MassTransit`**: Flag `CONCERNS` if pinned package version's commercial/Apache-2.0 license has not been verified prior to upgrading.
- **`NATS`**: Flag `BLOCK` if core NATS pub/sub (at-most-once) is used for durable business events instead of **JetStream** durable pull consumers.
- **`Dapr`**: Flag `INFO`/`CONCERNS` on simple single-team `.NET`-only services where sidecar overhead is unjustified or `dapr-api-token` is omitted.

## 4. Pass 2 False-Positive Filter Checklist

- `[ ]` Confirm `RabbitMQ` consumer does NOT use `BasicNack(requeue: false)` with DLX before filing.
- `[ ]` Confirm deployment targets >1 replica before elevating single-node `AddRateLimiter` beyond `INFO`.
- `[ ]` Confirm `MassTransit` license notice cites exact pinned version rather than assuming across major releases.
- `[ ]` Confirm Redis connection string is not terminating TLS via verified private service mesh before filing.
