# 01. Transactional Outbox & Idempotent Inbox (.NET 8--10)

Eliminate dual-write drift between your primary database and message broker by
committing domain state and outbound integration events in **one atomic
database transaction**, paired with consumer-side **idempotent deduplication**.

## Decision Table

| Pattern | Apply When | Do NOT Apply When | Trade-Off |
| --- | --- | --- | --- |
| Transactional Outbox | Any state write that triggers downstream events/audits | Ephemeral telemetry where occasional loss is acceptable | Slight dispatch latency (async relay) |
| Idempotent Inbox | Every *at-least-once* consumer modifying state or charging | Purely read-only idempotent cache warmers | Extra unique-key `InboxMessages` table |
| Single-Write Direct Publish | Never for business state + event pairs | All production durable event paths | Silent ghost orders on crash |

## Atomic Outbox Commit (Minimal Original `.NET 8/9/10` C#)

```csharp
public sealed record OutboxMessage(
    Guid Id, string EventType, string PayloadJson, DateTimeOffset OccurredAtUtc, DateTimeOffset? ProcessedAtUtc);

public async Task PlaceOrderAsync(
    AppDbContext db, Order order, TimeProvider clock, CancellationToken ct)
{
    var evt = new OrderPlacedEvent(order.Id, order.TotalCents);
    db.Orders.Add(order);
    db.OutboxMessages.Add(new OutboxMessage(
        Id: Guid.NewGuid(),
        EventType: nameof(OrderPlacedEvent),
        PayloadJson: JsonSerializer.Serialize(evt, AppJsonContext.Default.OrderPlacedEvent),
        OccurredAtUtc: clock.GetUtcNow(),
        ProcessedAtUtc: null));

    // Single atomic DB commit -- zero dual-write window!
    await db.SaveChangesAsync(ct);
}
```

## Outbox Relay Polling Rules

1. Batch with a hard upper bound (e.g., `Take(100)`) and row-level locking
 (`FOR UPDATE SKIP LOCKED` on PostgreSQL / `READPAST` on SQL Server) so
 `>=2` relay pods do not double-publish the same row.
2. Propagate W3C `traceparent` / `tracestate` columns stored alongside the
 outbox row so distributed traces stay connected across async hops.
3. Mark `ProcessedAtUtc` only **after** broker confirm/ack returns.
4. Prune processed rows in bounded batches (retention TTL, e.g., 7 days).

## Idempotent Inbox Consumer

```csharp
public async Task<bool> TryProcessOnceAsync(
    AppDbContext db, Guid messageId, Func<CancellationToken, Task> handle, CancellationToken ct)
{
    // Enforce UNIQUE constraint on InboxMessages.MessageId at the DB level!
    bool alreadySeen = await db.InboxMessages
        .AnyAsync(x => x.MessageId == messageId, ct);
    if (alreadySeen) return false;

    await using var tx = await db.Database.BeginTransactionAsync(ct);
    db.InboxMessages.Add(new InboxMessage(messageId, DateTimeOffset.UtcNow));
    await handle(ct);
    await db.SaveChangesAsync(ct); // Duplicate PK race rolls back cleanly!
    await tx.CommitAsync(ct);
    return true;
}
```

## Runtime Traps & Verification Checklist

- **Trap**: Checking `AnyAsync` *outside* the unique DB constraint creates a
 TOCTOU race between concurrent deliveries. Always enforce `PRIMARY KEY` /
 `UNIQUE` on `MessageId` and handle the duplicate-key conflict safely.
- **Trap**: Holding the DB transaction open while calling an external HTTP/gRPC
 service exhausts the connection pool under slow upstream latency.
- [ ] Outbox row stores `traceparent`, `EventType`, `PayloadJson`, and UTC timestamp.
- [ ] Relay uses `SKIP LOCKED` / bounded batch size for multi-pod safety.
- [ ] Inbox enforces a DB unique constraint on `MessageId` and commits with state.
- [ ] Retention cleanup job bounds outbox and inbox table growth.

## Local Orchestration Pointer (`.NET Aspire`)

For wiring local Postgres/RabbitMQ/Redis containers, `WithReference`, and
`.WaitFor(...)` startup ordering around your outbox relay and consumer workers,
see `aspire and modern C# engineering guidance`
(`references/01-aspire-apphost-and-servicedefaults.md`).
