# NATS .NET Anti-Patterns, Durability Traps & Hardening Diffs

## Contents

- [When to Apply](#when-to-apply)
- [1. Top Production Anti-Patterns Matrix](#1-top-production-anti-patterns-matrix)
- [2. Bad-to-Good Hardening Diffs](#2-bad-to-good-hardening-diffs)
- [3. Pre-Production Review Checklist & Source Attribution](#3-pre-production-review-checklist--source-attribution)

## When to Apply

Use this reference during architecture reviews, PR audits, and Native AOT or security readiness checks for `.NET 8/9/10` applications built on `nats-io/nats.net.v2`.

## 1. Top Production Anti-Patterns Matrix

| Anti-Pattern | Failure Mode | Fix |
| --- | --- | --- |
| Assuming Core NATS is durable | Silent message loss during consumer restarts, deploys, or slow consumers | Use JetStream (`NatsJSContext`) with `Storage = StreamConfigStorage.File` and `NumReplicas = 3` |
| Using `AddNatsClient` / `NatsJsonSerializerRegistry.Default` in AOT | Trimming warnings or runtime serialization failures under `PublishAot=true` | Use `AddNats` (`NATS.Client.Hosting`) + `NatsJsonContextSerializerRegistry` |
| Leaking `NatsMemoryOwner<byte>` | Exhausts pooled buffers and spikes Gen2 / native memory | Always wrap `msg.Data` in `using` before continuing loop |
| `TlsMode.Prefer` or `InsecureSkipVerify = true` | Downgrade to plaintext or MITM acceptance of spoofed certs | Use `tls://`/`wss://` + `TlsMode.Require` or `TlsMode.Implicit` with valid CA |
| Acking JetStream messages before work finishes | Permanent data loss if worker crashes mid-processing | Commit side effects first, then `AckAsync`; use `AckProgressAsync` for slow work |
| Blind `KV.PutAsync` across replicas | Lost concurrent updates | Use `TryCreateAsync` / `TryUpdateAsync` with expected `Revision` (CAS) |
| Returning `default` from `AuthCredCallback` | Undefined authentication behavior / hard-to-debug reconnect failure | Always return a valid `NatsAuthCred.From*` value or throw |
| Per-request `new NatsConnection(...)` | Socket exhaustion and reconnect storms | Register one singleton `INatsConnection` via DI |
| Sending `e.ToString` in `ReplyErrorAsync` | Discloses internal stack traces and paths to callers | Return safe error code/message and log full exception locally |
| `Task.Delay(1000)` before publishing to a subscriber | Flaky race conditions in tests and startup code | Call `await nats.PingAsync(ct)` after starting subscription |

## 2. Bad-to-Good Hardening Diffs

### A. Core Pub/Sub Mistaken for Durable Queue

```csharp
// [-] BAD: payment event published on Core NATS -- lost if worker is restarting!
await nats.PublishAsync("payments.captured", new PaymentCaptured(orderId, amount), cancellationToken: ct);

// [+] GOOD: JetStream persistent publish with server PubAck confirmation
var js = new NatsJSContext(nats);
var ack = await js.PublishAsync("payments.captured", new PaymentCaptured(orderId, amount), cancellationToken: ct);
ack.EnsureSuccess();
```

### B. Reflection Serializer & Missing TLS/Auth

```csharp
// [-] BAD: reflection serializer (breaks AOT) + plaintext + anonymous/hardcoded credentials
var bad = new NatsConnection(NatsOpts.Default with
{
    Url = "nats://prod-nats:4222",
    SerializerRegistry = NatsJsonSerializerRegistry.Default,
    AuthOpts = new NatsAuthOpts { Token = "static-dev-token" },
});

// [+] GOOD: source-generated JSON context + enforced TLS + mounted .creds file
var good = new NatsConnection(NatsOpts.Default with
{
    Url = "tls://prod-nats:4222",
    SerializerRegistry = new NatsJsonContextSerializerRegistry(AppJsonContext.Default),
    TlsOpts = new NatsTlsOpts { Mode = TlsMode.Require, CaFile = "/etc/ssl/certs/nats-ca.pem" },
    AuthOpts = new NatsAuthOpts { CredsFile = "/var/run/secrets/nats/service.creds" },
});
```

### C. Unbounded Core Subscribe Memory & Missing Cancellation

```csharp
// [-] BAD: ignores host shutdown token and leaks rented buffer
await foreach (var msg in nats.SubscribeAsync<NatsMemoryOwner<byte>>("audit.>"))
{
    Handle(msg.Data.Memory.Span);
}

// [+] GOOD: respects stoppingToken and returns buffer every iteration
await foreach (var msg in nats.SubscribeAsync<NatsMemoryOwner<byte>>("audit.>", cancellationToken: stoppingToken))
{
    using var owner = msg.Data;
    Handle(owner.Memory.Span);
}
```

## 3. Pre-Production Review Checklist & Source Attribution

- [+] Every durable workflow uses JetStream with `AckPolicy = Explicit`, `MaxDeliver`, and `MaxAckPending`.
- [+] Zero `NatsJsonSerializerRegistry.Default` or `AddNatsClient` in Native AOT / trimmed projects.
- [+] Zero `InsecureSkipVerify = true`, hardcoded seeds/tokens, or `ws://` in production configs.
- [+] Singleton `INatsConnection` shared across services (never instantiated per request).
- [+] `NatsMemoryOwner<byte>` always disposed with `using`; `Stream` args to `NatsObjStore` always `await using`.
- [+] `AddNatsClientInstrumentation` registered with filtered baggage and bounded span destination names.
- **Upstream basis**: `nats-io/nats.net.v2` (`main @ 557f845`, `LICENSE`: Apache-2.0). All examples are original minimal `.NET 8/9/10` illustrations.
