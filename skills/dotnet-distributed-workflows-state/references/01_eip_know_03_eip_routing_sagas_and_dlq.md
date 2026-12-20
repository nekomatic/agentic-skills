# 03. EIP Routing, Claim Check, DLQ, Wire Tap & Sagas (.NET 8--10)

Apply Enterprise Integration Patterns cleanly with bounded retries, payload
offloading, observability headers, and crash-safe durable saga state.

## Pattern Selector Matrix

| EIP Pattern | Purpose | Key `.NET 8/9/10` Rule | Avoid |
| --- | --- | --- | --- |
| Dead-Letter Channel (DLX/DLQ) | Isolate poison messages after bounded retries | Route to DLQ with error code + correlation ID; alert on depth | Infinite requeue loops or `BasicAckAsync` on throw |
| Claim Check | Keep large blobs (`>256 KB`) off broker | Upload to Blob/S3; send URI + SHA-256 + scoped SAS/IAM TTL | Stuffing multi-MB PDFs/images into broker frames |
| Content-Based Router / CEL | Route messages by schema/attribute | Validate routing keys against closed allowlist | Eval of untrusted dynamic expressions |
| Wire Tap + `traceparent` | Non-intrusive audit/OTel tracing | Propagate W3C `ActivityContext`; redact PII/auth headers | Logging full message body or secret headers |
| Durable Saga / Process Manager | Coordinate multi-service compensating steps | Persist state in DB/EF/Marten with optimistic concurrency | In-memory sequence/dictionary state across restarts |

## Claim Check Envelope (Minimal Original C#)

```csharp
public sealed record ClaimCheckEnvelope(
    Guid MessageId,
    string SchemaVersion,
    Uri BlobUri,          // Scoped short-TTL SAS or IAM-authorized path
    string ContentSha256, // Verify integrity on download!
    long MaxBytes);
```

## Safe Retry + DLQ Routing & W3C Trace Propagation

```csharp
public async Task ConsumeAsync(
    IncomingMsg msg, IMessageHandler handler, IDlqPublisher dlq, CancellationToken ct)
{
    var parentCtx = ActivityContext.TryParse(msg.TraceParent, msg.TraceState, out var ctx)
        ? ctx : default;
    using var activity = AppTelemetry.Source.StartActivity(
        "msg.consume", ActivityKind.Consumer, parentCtx);

    try
    {
        await handler.HandleAsync(msg, ct);
        await msg.AckAsync(ct); // Ack ONLY after handler + DB commit succeed
    }
    catch (TransientException) when (msg.DeliveryCount < 5)
    {
        await msg.NackWithJitterDelayAsync(ct);
    }
    catch (Exception ex)
    {
        activity?.SetTag("error.type", ex.GetType().Name);
        await dlq.SendAsync(msg.Id, msg.EventType, ex.GetType().Name, ct);
        await msg.RejectToDlqAsync(ct);
    }
}
```

## Saga Durability Rules

1. Always persist saga correlation ID, current state, version/rowversion
 (optimistic concurrency), and completed compensation steps in durable
 storage -- never in process RAM.
2. Make every forward step and compensating action **idempotent** because
 broker redelivery can replay any step.
3. Add explicit saga timeouts/expiration handlers so stuck workflows emit
 alerts instead of leaking open reservations indefinitely.

## Verification Checklist

- [ ] Broker payloads exceeding `256 KB` use Claim Check with SHA-256 verification.
- [ ] Every queue binds a DLX/DLQ with depth alerts and replay tooling.
- [ ] Consumer acknowledges **only after** processing and persistence succeed.
- [ ] Saga state survives pod restarts and enforces optimistic concurrency.
- [ ] `traceparent` flows across publish -> outbox -> consume without logging secrets.
