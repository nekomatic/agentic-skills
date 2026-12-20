# Distributed Systems & Proxy Decision Matrix (.NET <= 10)

Use after gathering answers to Questions 1--7.

## Messaging & Broker Abstraction Options

| Option | Apply When | Do NOT Apply When | Key Risk | .NET <= 10 Impact |
| --- | --- | --- | --- | --- |
| Transactional Outbox + Inbox + DLQ | Any workflow needing atomic DB commit + reliable event publish | Direct dual-write or swallowing exceptions on ack | Ghost orders / silent message loss | Mandatory default for durable events |
| `MassTransit` / `Wolverine` | Standardized request/reply, sagas, outbox across RMQ/ASB/SQS | Ultra-minimal AOT binaries; unverified package version license | License drift on upgrades (`verify exact tag!`) | Verify pinned license before upgrade |
| `NATS` Core | Ephemeral, *at-most-once* ultra-low-latency fan-out | Assuming durability for offline consumers | Dropped messages during restart | `nats.net.v2` supports Native AOT |
| `NATS` JetStream | Durable pull consumers, low infra footprint, Native AOT | Unconfigured TLS/NKeys | Missing auth on broker | `INatsSerializerRegistry` AOT-safe |
| `Dapr` Pub/Sub | Polyglot K8s already running Dapr sidecars + `dapr-api-token` | Simple `.NET`-only services (extra sidecar RAM/latency) | Unauthenticated sidecar ingress | CloudEvents + CEL routing |

## Proxy, Cache & Multi-Node State Options

| Option | Apply When | Do NOT Apply When | Key Risk | .NET <= 10 Impact |
| --- | --- | --- | --- | --- |
| `YARP` `LoadFromConfig` | Static config routes + `PowerOfTwoChoices` + health checks | Open forward/`CONNECT` proxy without allowlist | SSRF / smuggling | Active `dotnet/yarp` (MIT) |
| Direct `IHttpForwarder` | Dynamic multi-tenant routers / SaaS gateways | Target URLs from unvalidated user input | SSRF if host allowlist omitted | Full programmatic control |
| `HybridCache` + Redis (TLS+ACL) | Multi-pod caching with stampede protection & tag invalidation | Redis without TLS/ACLs | Cache poisoning / unencrypted creds | Built-in `.NET 9/10` |
| Distributed Rate Limit + Backplane | `>=2` replicas needing global quotas or cross-pod SignalR | Single-instance apps (local `AddRateLimiter` suffices) | Unclear fail-open vs fail-closed policy | Atomic Redis Lua |
| `DistributedLock` + `HandleLostToken` | Best-effort job/leader coordination | Financial/inventory invariants **without** DB fencing token | Split-brain writes during GC pause | MIT unified API |
| `.NET Aspire` (`AppHost` + `ServiceDefaults`) | `.NET`-first multi-service dev/CI with typed service discovery & OTel dashboard | Polyglot teams standardized on Compose/Helm; prod secret store | Mistaking dev `AppHost` wiring for prod deployment config | Pairs with `aspire and test stack architecture design` |
| `Cysharp/R3` vs `Rx .NET` (In-Process Streams) | `R3` for resilient push streams (`OnErrorResume` + `TimeProvider`) | Queue/backpressure semantics (use `Channel.CreateBounded<T>`) | Silent drop/memory growth without bounded channels | `R3 1.3+` avoids `IScheduler` overhead |

## Anti-Patterns to Reject Explicitly in ADR

- `[-]` Dual-write (DB commit + direct broker publish) or unconditional `BasicAckAsync` on exceptions.
- `[-]` In-memory saga/sequence state or single-node `AddRateLimiter` in multi-replica deployments.
- `[-]` Legacy `KnownNetworks` (`ASPDEPR005` in `.NET 10`) or trusting arbitrary `X-Forwarded-*` headers.
- `[-]` Unencrypted Data Protection keys or Redis connections without TLS/ACL.
- `[-]` Hardcoding `localhost` ports instead of `Aspire` service discovery or dynamic container bindings.
