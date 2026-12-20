# Phase Checklists: Distributed Messaging, YARP & Scaleout Rollout Pipeline

## Contents

- [Phase 1: Discover](#phase-1-discover)
- [Phase 2: Plan](#phase-2-plan)
- [Phase 3: Implement](#phase-3-implement)
- [Phase 4: Verify](#phase-4-verify)
- [Phase 5: Hardening](#phase-5-hardening)
- [Phase 6: Sign-Off & Rollback Verification](#phase-6-sign-off--rollback-verification)

## Phase 1: Discover

- [ ] Target TFM confirmed within `.NET 8.0`, `.NET 9.0`, or `.NET 10.0` (zero post-.NET 10 targets).
- [ ] All DB-write + broker-publish dual-writes inventoried.
- [ ] All consumer `catch` blocks audited for unconditional `BasicAckAsync` or missing DLX/DLQ.
- [ ] Broker message-size ceilings vs. actual payload sizes checked (Claim Check candidates).
- [ ] Static broker/Redis connection strings (`RootManageSharedAccessKey`, plaintext `ssl=false`) and verbose payload logging inventoried.
- [ ] In-memory/static saga or correlation dictionaries cataloged.
- [ ] YARP routes/dynamic forwarders audited for open-proxy / `CONNECT` SSRF and missing `FallbackPolicy`.
- [ ] `ForwardedHeadersOptions` checked for obsolete `KnownNetworks` (`ASPDEPR005`) or empty CIDR allowlists.
- [ ] Multi-node traps audited: ephemeral/unencrypted Data Protection keys, per-request `ConnectionMultiplexer`, single-node `AddRateLimiter`, and unfenced distributed locks.
- [ ] Exact pinned licenses verified for `MassTransit`, `Wolverine`, `nats.net.v2`, `Dapr`, `DistributedLock`, and `Yarp.ReverseProxy`.

## Phase 2: Plan

- [ ] **GATE-1** approved for broker abstraction, NATS core vs. JetStream durability, Dapr sidecar cost/security, or pinned license terms.
- [ ] **GATE-2** approved before changing Data Protection key ring, `SetApplicationName`, Redis ACLs, breaking message schemas, or DLQ replay/purge.
- [ ] Transactional Outbox + Idempotent Inbox tables/indexes and relay polling interval designed.
- [ ] Retry backoff, max attempts, DLX/DLQ routing, and poison-message triage runbook documented.
- [ ] YARP route/cluster config (`PowerOfTwoChoices`, passive/active health checks) and exact `KnownIPNetworks`/`ForwardLimit` documented.
- [ ] `HybridCache` L1/L2 TTLs, Redis HA/TLS/ACL topology, and cluster rate-limit fail-open/fail-closed policy defined.
- [ ] Canary rollout stages, DLQ/5xx/lag abort thresholds, and rollback artifacts recorded.

## Phase 3: Implement

- [ ] Domain writes and `OutboxMessage` inserts commit in the **same** DB transaction; consumers record `MessageId` inside Inbox.
- [ ] Failed messages route via bounded jittered retry then `BasicNackAsync(..., requeue: false)` to DLX/DLQ.
- [ ] Large payloads store in blob storage (Claim Check) with SHA-256 hash and scoped SAS/IAM ACLs.
- [ ] Cloud brokers authenticate via Managed Identity / IAM Task Role / ADC.
- [ ] Producers inject and consumers extract W3C `traceparent`/`tracestate`; logs emit allowlisted metadata only.
- [ ] Sagas persist in Postgres/SQL/Marten/Redis with optimistic concurrency (zero in-memory static state).
- [ ] YARP uses `LoadFromConfig`, `PowerOfTwoChoices`, health checks, and explicit `FallbackPolicy`.
- [ ] Dynamic `IHttpForwarder` / `InMemoryConfigProvider` (if used) strictly allowlists destinations and blocks RFC1918/loopback/`169.254.169.254`.
- [ ] `UseForwardedHeaders` uses `.NET 10` `KnownIPNetworks` (`System.Net.IPNetwork.Parse`) and exact `ForwardLimit`.
- [ ] Data Protection persists to shared store with consistent `SetApplicationName` and KMS/X.509 encryption.
- [ ] `IConnectionMultiplexer` registered as singleton with `Ssl = true`, ACL credentials, and `AbortOnConnectFail = false`.
- [ ] `HybridCache` configured with explicit size/TTL limits and tag invalidation.
- [ ] Multi-node quotas use atomic Redis Lua or WAF/gateway limits.
- [ ] `DistributedLock` links `handle.HandleLostToken` via `CreateLinkedTokenSource` AND enforces DB unique/fencing version on commit.

## Phase 4: Verify

- [ ] Retry counter tracked (max **3** fix cycles before escalating).
- [ ] Dual-write fault test confirms simulated crash between commit and publish still delivers event via Outbox relay.
- [ ] Redelivery test confirms delivering identical `MessageId` twice produces exactly one side effect (Inbox).
- [ ] Poison-message test confirms exhausted retries land in DLX/DLQ without stalling healthy messages.
- [ ] Spoofed `X-Forwarded-For` test from untrusted IP is ignored by `KnownIPNetworks`.
- [ ] Multi-pod test confirms auth cookie issued by Pod A decrypts cleanly on Pod B without sticky sessions.
- [ ] Cluster rate-limit test confirms quota is enforced globally across `>= 2` replicas (not `N x quota`).
- [ ] Lock-loss test confirms work aborts on `HandleLostToken` and fencing rejects stale writer.
- [ ] `traceparent` verified propagating continuously from HTTP ingress through async consumer.

## Phase 5: Hardening

- [ ] **C# hygiene gate**: Zero `null!` / `!.` suppressions (use `Result<T, E>`, `Option<T>`, `required init`, or `[]`); consumers/relays/transforms are `internal sealed` (`public` only for exported message contracts); message envelopes are immutable (`sealed record`, `init`, `IReadOnlyList<T>`/`ImmutableArray<T>`); serialization/framing avoids unnecessary `.ToArray` copies via `ReadOnlyMemory<byte>`/`IBufferWriter<byte>`.
- [ ] Zero raw message bodies, bearer tokens, or `dapr-api-token` values appear in logs.
- [ ] `Dapr` sidecar endpoints (if used) enforce `dapr-api-token` and disable anonymous subscribe routes externally.
- [ ] Core NATS is never used where durable delivery is required (JetStream durable pull consumers verified).
- [ ] Redis TLS + least-privilege ACLs active; zero unencrypted Data Protection key rings.
- [ ] **GATE-3** approved before production YARP/scaleout cutover.

## Phase 6: Sign-Off & Rollback Verification

- [ ] DLQ depth, consumer lag, relay backlog, Redis latency, `HybridCache` hit ratio, and YARP `502`/`504` alerts live.
- [ ] Dual-read message compatibility and YARP config snapshot verified for instant rollback.
- [ ] Pass 2 read-only audit handed off to an independent read-only Pass 2 audit independent read-only Pass 2 audit.
- [ ] Final summary documents topology, pinned package licenses, durability guarantees, and rollback steps.
