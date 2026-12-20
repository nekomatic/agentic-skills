# Distributed Systems & EIP Style Rules & Examples (.NET 8--10)

## Contents

1. [Transactional Outbox, Inbox & DLX](#1-transactional-outbox-inbox--dlx)
2. [Claim Check, Auth & Telemetry](#2-claim-check-auth--telemetry)
3. [YARP Reverse Proxies & ForwardedHeaders](#3-yarp-reverse-proxies--forwardedheaders)
4. [Multi-Node State: Data Protection, Redis & HybridCache](#4-multi-node-state-data-protection-redis--hybridcache)
5. [Distributed Rate Limits & Fenced Locks](#5-distributed-rate-limits--fenced-locks)
6. [Pass 2 Verification Checklist](#6-pass-2-verification-checklist)

Source provenance: and.

## 1. Transactional Outbox, Inbox & DLX

**Rule `DIST-STYLE-01` (`MUST`)**: Persist domain changes and `OutboxMessage`
rows in one DB transaction. Never dual-write straight to a broker after commit.

```csharp
db.Orders.Add(order);
db.OutboxMessages.Add(new OutboxMessage
{
    Type = nameof(OrderCreated),
    PayloadJson = JsonSerializer.Serialize(new OrderCreated(order.Id, order.Total))
});
await db.SaveChangesAsync(ct);
```

**Rule `DIST-STYLE-02` (`MUST`)**: On unrecoverable handler failure, call
`BasicNackAsync(..., requeue: false)` so poison messages land in DLX/DLQ with
alerting on non-zero depth.

## 2. Claim Check, Auth & Telemetry

**Rule `DIST-STYLE-03` (`MUST`)**: Store oversized payloads in object storage
and send only URI + SHA-256 hash + correlation ID over the broker. Authenticate
cloud brokers with Managed Identity / IAM / ADC.

**Rule `DIST-STYLE-04` (`MUST`)**: Propagate W3C `traceparent` headers. Log
only allowlisted metadata (`MessageId`, `CorrelationId`, `MessageType`,
`Attempt`, `DurationMs`). Secure Dapr sidecar routes with `dapr-api-token`.

## 3. YARP Reverse Proxies & ForwardedHeaders

**Rule `DIST-STYLE-05` (`MUST`)**: Configure YARP `LoadFromConfig` with
`PowerOfTwoChoices`, active/passive health checks, explicit `FallbackPolicy`,
and `.NET 10` `KnownIPNetworks`. Never expose open forward/`CONNECT` proxies.

```csharp
builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build());
```

## 4. Multi-Node State: Data Protection, Redis & HybridCache

**Rule `DIST-STYLE-06` (`MUST`)**: Share Data Protection keys in Redis/Blob
with stable `SetApplicationName(...)` and KMS/X.509 at-rest encryption.

**Rule `DIST-STYLE-07` (`MUST`)**: Register one singleton
`IConnectionMultiplexer` with TLS (`Ssl = true`), ACL credentials, and
`AbortOnConnectFail = false`. Layer L1+L2 caching with `.NET 9/10` `HybridCache`
for built-in stampede protection and tag invalidation.

## 5. Distributed Rate Limits & Fenced Locks

**Rule `DIST-STYLE-08` (`MUST`)**: Enforce cluster quotas via edge/WAF or
atomic Redis Lua scripts (not local `AddRateLimiter`). Link `HandleLostToken`
on `DistributedLock` leases and guard commits with DB unique keys or monotonic
fencing versions.

```csharp
await using var handle = await lockProvider.TryAcquireLockAsync("nightly-rollup", TimeSpan.FromSeconds(5), ct);
if (handle is null) return;
using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, handle.HandleLostToken);
await RunIdempotentRollupAsync(linked.Token);
```

## 6. Pass 2 Verification Checklist

- [ ] Zero dual-writes (all events commit via transactional Outbox).
- [ ] Consumers dedup via Inbox / idempotent upserts; DLX/DLQ wired with alerts.
- [ ] Zero unconditional `BasicAckAsync` inside `catch`.
- [ ] Large payloads use Claim Check; cloud auth uses Managed Identity / IAM / ADC.
- [ ] YARP routes require auth via `FallbackPolicy`; zero open proxy forwarding.
- [ ] `KnownIPNetworks` configured with exact CIDRs (zero `ASPDEPR005`).
- [ ] Data Protection keys persisted and encrypted; Redis uses TLS + ACLs.
- [ ] Lease locks link `HandleLostToken` and pair with DB fencing/uniqueness.
