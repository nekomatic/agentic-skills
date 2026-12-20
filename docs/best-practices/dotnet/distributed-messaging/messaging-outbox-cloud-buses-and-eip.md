# Messaging, Transactional Outbox, Cloud Buses & EIP (<= .NET 10)

- **Domain**: `distributed-systems-and-eip`
- **Target Scope**: `.NET 8`, `.NET 9`, `.NET 10` (no `.NET 11`-only APIs or monikers)
- **Side**: Server-side ASP.NET Core C# + Worker/Consumer C#
- **Justification Rubric**: [5-Pillar Methodology](../../methodology.md) (`Correctness/Concurrency`, `Security`, `Performance/Memory`, `Maintainability/AOT`, `Ops/Licensing/Cost`)
- **Primary Evidence**: `INV-004/02`, `INV-006/04`

## 1. Context & When to Apply

Apply these practices whenever an ASP.NET Core API or .NET worker exchanges asynchronous events, commands, or sagas across process boundaries using `RabbitMQ`, `NATS`/`JetStream`, `Azure Service Bus`, `AWS SQS`/`SNS`/`EventBridge`, `Google Cloud Pub/Sub`, `MassTransit`, `Wolverine`, or `Dapr`.

**Core tension:** Brokers deliver *at-least-once* (or *at-most-once* for core NATS pub/sub), while relational databases commit independently of brokers. Reliable distributed messaging requires atomic state+event persistence, idempotent consumers, bounded payload pointers, dead-letter quarantine, and strict licensing/observability hygiene.

## 2. Decision & Justification Matrix (`[+]` vs. `[ ]` vs. `[-]`)

| ID | Class | Pattern / Practice | Correctness | Security | Perf / Mem | Maint / AOT | Ops / License / Cost | Primary Evidence |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| `BP-01` | `[+]` | Transactional Outbox + Idempotent Inbox | Atomic DB+event | No lost audit events | Async batch dispatch | Low glue code | Eliminates ghost orders | `INV-004/02` P01, P02; `INV-006/04` P07 |
| `BP-02` | `[+]` | Dead-Letter Channel (DLX/DLQ) + Retry/Redelivery | Isolates poison msgs | Prevents outage loops | Frees worker threads | Explicit fault queues | Alerts on DLQ depth | `INV-004/02` P03, P04; `INV-006/04` P08 |
| `BP-03` | `[+]` | Claim Check (`MessageData<T>` / Blob Pointer) | Preserves payload ref | Scoped SAS/IAM ACLs | Keeps broker fast | Decouples blob store | Avoids broker-size fees | `INV-006/04` P02 |
| `BP-04` | `[+]` | Cloud-Native Managed Identity / ADC Auth | Token auto-refresh | Zero static keys | Cached tokens | Standard SDK pattern | Satisfies audits | `INV-004/02` P06, P07, P08 |
| `BP-05` | `[+]` | Wire Tap & OTel Context Propagation (`traceparent`) | Correlates async hops | Redacted headers | Zero business coupling | Non-intrusive observers | Cuts MTTR across buses | `INV-004/02` P04; `INV-006/04` P09 |
| `CP-01` | `[ ]` | Broker Abstraction (`MassTransit` Apache-2.0 / `Wolverine`) | Unified saga/outbox | Verify pinned license | Slight envelope cost | Multi-broker portable | Check version license terms | `INV-004/02` P01-P03; `INV-006/04` P06 |
| `CP-02` | `[ ]` | NATS Core vs. JetStream + AOT `INatsSerializerRegistry` | At-most vs at-least | Enforce NKeys/TLS | Ultra-low latency | Full Native AOT option | Minimal infra footprint | `INV-004/02` P05, P10 |
| `CP-03` | `[ ]` | Dapr Sidecar Pub/Sub & CEL Routing | CloudEvents standard | Enforce `dapr-api-token` | Extra sidecar hop | Polyglot K8s friendly | Sidecar memory overhead | `INV-004/02` P09; `INV-006/04` P05 |
| `AP-01` | `[-]` | Dual-Write (DB Commit + Direct Broker Publish) | Silent drift on crash | Missing security events | False low latency | Hard-to-reconcile bugs | Expensive manual repair | `INV-004/02` P01; `INV-006/04` P07 |
| `AP-02` | `[-]` | Unconditional `BasicAckAsync` on Exception (No DLX) | Silent message loss | Hides failed checks | Looks artificially fast | Zero fault visibility | Undetected data corruption | `INV-004/02` P04 (`eShop` L180) |
| `AP-03` | `[-]` | Raw Payload / Secret Header Logging | Leaks PII across sinks | Credential exposure | Bloats log I/O | Violates data policy | High log-ingest FinOps | `INV-004/02` (`AWS.Messaging`, `Dapr`) |
| `AP-04` | `[-]` | In-Memory Sequence / Saga State in Multi-Node App | State lost on restart | Broken idempotency | Cheap until crash | Fails horizontal scale | Duplicate side effects | `INV-006/04` P06 (`HappyMealSaga`) |

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### `BP-01` `[+]` Transactional Outbox + Idempotent Inbox

- **Why Best Practice**: Persists domain state and outbound integration events in the **same** database transaction, then dispatches events asynchronously with retry; consumers record processed `MessageId` keys inside their own transaction (Inbox) for effective-once processing. Excels across all 5 pillars: eliminates dual-write races (`Correctness`), guarantees audit/revocation events are never dropped (`Security`), removes synchronous broker latency from HTTP writes (`Performance`), uses mature EF Core/Marten abstractions (`Maintainability`), and avoids costly distributed 2PC coordinators (`Ops`).
- **Why Not Alternatives**: Direct `SaveChangesAsync()` followed by `PublishAsync()` breaks on process crash or transient broker blips (`AP-01`). XA/DTC 2PC locks database rows across network hops, fails on cloud SQS/Service Bus/Pub/Sub, and collapses throughput.

```csharp
// Minimal original .NET 8-10 transactional outbox + idempotent consumer pattern
public sealed class OutboxMessage
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string Type { get; init; }
    public required string PayloadJson { get; init; }
    public DateTimeOffset OccurredOnUtc { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ProcessedOnUtc { get; set; }
}

public async Task CreateOrderAsync(AppDbContext db, Order order, CancellationToken ct)
{
    db.Orders.Add(order);
    db.OutboxMessages.Add(new OutboxMessage
    {
        Type = nameof(OrderCreated),
        PayloadJson = JsonSerializer.Serialize(new OrderCreated(order.Id, order.Total))
    });
    await db.SaveChangesAsync(ct); // Single atomic commit; background relay publishes later
}
```

### `BP-02` `[+]` Dead-Letter Channel (DLX/DLQ) + Bounded Retry/Redelivery

- **Why Best Practice**: Separates transient blips (bounded exponential retries with jitter) from poison messages (schema mismatch, invalid business state) by routing exhausted deliveries to a dedicated DLX/DLQ or `Fault<T>` queue. Protects worker threads from infinite crash-loops (`Performance`), ensures failed fraud/payment events are preserved for triage (`Correctness`/`Security`), and creates clean alerting on DLQ depth (`Ops`).
- **Why Not Alternatives**: Infinite requeue starves healthy messages under a single bad payload. Unconditional `Ack` on catch (`AP-02`) silently destroys data.

```csharp
// Minimal RabbitMQ / worker Nack-to-DLX discipline (original illustrative snippet)
try
{
    await using var scope = scopeFactory.CreateAsyncScope();
    await HandleMessageAsync(scope.ServiceProvider, args.Body, ct);
    await channel.BasicAckAsync(args.DeliveryTag, multiple: false, ct);
}
catch (Exception ex)
{
    logger.LogError(ex, "Message {MessageId} failed; routing to DLX.", args.BasicProperties.MessageId);
    // requeue: false routes to configured dead-letter exchange instead of looping forever
    await channel.BasicNackAsync(args.DeliveryTag, multiple: false, requeue: false, ct);
}
```

### `BP-03` `[+]` Claim Check (`MessageData<T>` / Blob Pointer)

- **Why Best Practice**: Stores large payloads (documents, exports, images, big batches) in object storage (Azure Blob / S3 / GCS) and publishes only a compact reference URI + SHA-256 integrity hash + correlation ID on the broker. Prevents broker frame-limit rejections (e.g., 256 KB SQS / Service Bus Standard caps), reduces memory spikes during batch consumption (`Performance`), and applies fine-grained blob ACLs/retention policies (`Security`/`Ops`).
- **Why Not Alternatives**: Stuffing multi-MB JSON/blobs inside broker envelopes causes Head-of-Line blocking, high RAM churn, broker OOM, and rejected publishes.

### `BP-04` `[+]` Cloud-Native Managed Identity / ADC Authentication

- **Why Best Practice**: Uses `DefaultAzureCredential` (`Azure Service Bus`), IAM task/pod roles (`AWS.Messaging`), or Application Default Credentials (`Google.Cloud.PubSub`) instead of connection strings or shared secrets. Eliminates secret-rotation outages and accidental repo leaks (`Security`/`Ops`), with thread-safe token caching built into official SDKs (`Correctness`/`Performance`).
- **Why Not Alternatives**: Connection strings with `RootManageSharedAccessKey` grant overly broad permissions and require manual key rotation across every worker instance.

### `BP-05` `[+]` Wire Tap & OpenTelemetry Context Propagation

- **Why Best Practice**: Injects W3C `traceparent`/`tracestate` into message headers at publish and extracts them inside consumer observers (`IConsumeMessageObserver<T>` or `ActivitySource`), keeping telemetry outside business handlers (`Maintainability`). Enables distributed flamegraphs across async boundaries (`Ops`) without copying sensitive payload fields (`Security`).
- **Why Not Alternatives**: Logging raw JSON bodies inside handlers couples business code to observability and leaks PII (`AP-03`).

### `CP-01` `[ ]` Broker Abstraction (`MassTransit` / `Wolverine`) & License Verification

- **Apply Only When**: You run standardized request/reply, sagas, or outbox patterns across RabbitMQ, Azure Service Bus, or AWS SQS and want uniform retry/observability/testing harnesses.
- **Do NOT Apply When**: You need ultra-minimal Native AOT binary size, raw Kafka/NATS JetStream streaming semantics, or have not verified the **exact** pinned package version's license (repo snapshot `MassTransit/MassTransit` `develop` @ `42e2867` carries `Apache-2.0`, per `INV-004/02` L10; always verify release-specific commercial license changes before upgrading!).
- **Why Conditional**: Powerful productivity/correctness wins (`BP-01`/`BP-02` out of the box), traded against framework coupling, envelope format conventions, and upgrade-time license governance.

```csharp
// Minimal conceptual MassTransit EF Outbox registration (verify pinned package license)
builder.Services.AddMassTransit(x =>
{
    x.AddEntityFrameworkOutbox<AppDbContext>(o =>
    {
        o.UsePostgres();
        o.UseBusOutbox(); // Redirects IPublishEndpoint writes into the EF transaction
    });
    x.UsingRabbitMq((ctx, cfg) => cfg.ConfigureEndpoints(ctx));
});
```

### `CP-02` `[ ]` NATS Core vs. JetStream + AOT `INatsSerializerRegistry`

- **Apply Only When**: Low-latency edge/microservice RPC, telemetry fan-out, or Native AOT binaries (`nats.net.v2` `netstandard2.0`/`net8.0`/`net10.0`, Apache-2.0) where broker durability is configured explicitly via JetStream durable pull consumers.
- **Do NOT Apply When**: You assume core NATS pub/sub is durable (core NATS is *at-most-once*; offline consumers miss messages).
- **Why Conditional**: Exceptional latency, Native AOT friendliness (source-generated JSON/Protobuf `INatsSerializerRegistry`), and tiny ops footprint -- conditional on choosing JetStream streams for any non-ephemeral workflow.

### `CP-03` `[ ]` Dapr Sidecar Pub/Sub & CEL Content-Based Routing

- **Apply Only When**: Polyglot Kubernetes teams already operating Dapr sidecars who benefit from CloudEvents standardization, CEL subscription routing, and swappable backing brokers.
- **Do NOT Apply When**: Running simple .NET-only services where sidecar memory/latency overhead and extra operational surface are unjustified, or without securing the sidecar-to-app endpoint via `dapr-api-token`.
- **Why Conditional**: Gains multi-language portability (`Maintainability`), trades off sidecar hop latency, extra RAM per pod (`Ops/Cost`), and sidecar auth configuration (`Security`).

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### `AP-01` `[-]` Dual-Write (DB Commit + Direct Broker Publish)

- **What It Looks Like**: Calling `await db.SaveChangesAsync(ct); await bus.PublishAsync(evt, ct);` with no outbox table or CDC relay.
- **Why It Is a Bad Practice**: Violates **Correctness** and **Security** -- a crash, timeout, or pod eviction between the two calls leaves committed DB state with zero emitted events (missing fulfillment, unrevoked permissions, stale projections).
- **Replace With**: Transactional Outbox + Idempotent Inbox (`BP-01`).

### `AP-02` `[-]` Unconditional `BasicAckAsync` on Consumer Exception

- **What It Looks Like**: Wrapping message handling in `try/catch` that logs the error and unconditionally executes `BasicAckAsync` afterward, as noted in `eShop` `RabbitMQEventBus.cs` L180 (`INV-004/02` P04).
- **Why It Is a Bad Practice**: Violates **Correctness** and **Ops** -- silently destroys failed messages with no DLX quarantine, retry, or operational alert.
- **Replace With**: Bounded retries + `BasicNackAsync(..., requeue: false)` into a DLX/DLQ (`BP-02`).

### `AP-03` `[-]` Logging Raw Message Bodies or Sensitive Headers

- **What It Looks Like**: Enabling verbose payload/header logging in `AWS.Messaging`, `Dapr` middleware, or custom RabbitMQ consumers without allowlisting safe metadata fields (`INV-004/02` L663).
- **Why It Is a Bad Practice**: Violates **Security** (leaks bearer tokens, `dapr-api-token`, PII, and payment details into central log sinks) and **Ops/Cost** (explodes log ingestion bills).
- **Replace With**: Allowlist structured metadata only (`MessageId`, `CorrelationId`, `MessageType`, `Attempt`, `DurationMs`) with redaction (`BP-05`).

### `AP-04` `[-]` In-Memory Sequence / Saga State in Multi-Node Deployments

- **What It Looks Like**: Using in-memory saga repositories or local `static` dictionaries for correlation/order state (see `Wolverine` sample note on `HappyMealSaga.cs` L40, `INV-006/04` P06).
- **Why It Is a Bad Practice**: Violates **Correctness** and **Maintainability** -- state evaporates on pod restart/deploy and splits across replicas during scale-out.
- **Replace With**: Persistent saga storage (Postgres/SQL/Marten/Redis with optimistic concurrency) and idempotent message handlers (`BP-01`).

## 5. Production Hardening & Review Checklist

- [ ] Every DB mutation that publishes an event writes to a transactional Outbox table in the same transaction (`BP-01`).
- [ ] Consumers are idempotent (Inbox `MessageId` dedup or deterministic upsert) against at-least-once redelivery (`BP-01`).
- [ ] Every queue/subscription configures a DLX/DLQ with alerting on non-zero depth and zero unconditional-ack `catch` blocks (`BP-02`).
- [ ] Payloads exceeding broker limits use the Claim Check pattern with blob ACLs and integrity hashes (`BP-03`).
- [ ] Cloud brokers authenticate via Managed Identity / IAM role / ADC, never committed connection strings (`BP-04`).
- [ ] Message logging uses a safe metadata allowlist and propagates W3C `traceparent` headers (`BP-05`).
- [ ] Third-party bus packages (e.g., `MassTransit`) have their exact pinned version license verified before shipping (`CP-01`).
- [ ] Sidecar endpoints (`Dapr`) verify `dapr-api-token` and disable anonymous subscribe routes externally (`CP-03`).

## 6. Source Citations

- `INV-004/02`: INV-004/02: Messaging, Event Buses (On-Prem & Cloud) (`MassTransit/MassTransit @ 42e2867`, `JasperFx/wolverine @ cd50f13`, `nats-io/nats.net.v2 @ 557f845`, `awslabs/aws-dotnet-messaging @ a4d8057`, `dapr/dotnet-sdk @ b1b4e5c`, `dotnet/eShop`)
- `INV-006/04`: INV-006/04: Enterprise Integration Patterns in C# (`Routing Slip`, `Claim Check`, `Saga`/`HappyMealSaga.cs`, `Inbox/Outbox`, `DeadLetterTopic`, `Wire Tap`)
- [5-Pillar Stage 3 Methodology](../../methodology.md)
