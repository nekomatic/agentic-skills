# Messaging, Transactional Outbox, Cloud Buses & EIP (.NET 8-10)

Reference distilled from.

## Best Practices (`[+]`)

- **Best Practice -- Transactional Outbox + Idempotent Inbox**: Writes domain rows and `OutboxMessage` rows in one DB transaction; a background relay publishes later. Consumers track processed `MessageId` values inside their DB transaction for effective-once semantics without 2PC.
- **Best Practice -- Dead-Letter Channel (DLX/DLQ) + Bounded Retry**: Separate transient blips (exponential jitter retry) from poison messages by routing exhausted deliveries to a DLX/DLQ (`BasicNackAsync(..., requeue: false)`). Alert on non-zero DLQ depth.
- **Best Practice -- Claim Check (`MessageData<T>` / Blob Pointer)**: Store large payloads in Blob/S3/GCS with scoped ACLs and publish only a reference URI + SHA-256 integrity hash + correlation ID on the broker.
- **Best Practice -- Managed Identity / ADC Auth**: Use `DefaultAzureCredential` / `ManagedIdentityCredential` (Azure Service Bus), IAM Task/IRSA roles (`AWS.Messaging`), or ADC (`Google.Cloud.PubSub`) -- zero static connection strings.
- **Best Practice -- Wire Tap & OTel `traceparent`**: Propagate W3C `traceparent`/`tracestate` headers and observe metadata via `IConsumeMessageObserver<T>` without coupling business logic to logging.

## Conditional Choices (`[ ]`)

| Option | Apply Only When | Do NOT Apply When |
| --- | --- | --- |
| `MassTransit` / `Wolverine` (Trade-Off) | Standardized sagas, outbox, retries across RabbitMQ/Service Bus/SQS | Ultra-minimal AOT binary size, or pinned release license not verified |
| `NATS` Core vs. JetStream (Trade-Off) | Low-latency RPC/telemetry (`nats.net.v2` AOT `INatsSerializerRegistry`) | Assuming core NATS is durable (use JetStream durable pull consumers!) |
| `Dapr` Sidecar Pub/Sub (Trade-Off) | Polyglot K8s teams using CloudEvents + CEL routing | Simple .NET-only services or missing `dapr-api-token` auth |

*License note*: Always verify the exact pinned release license of `MassTransit` before upgrading (snapshot analyzed was Apache-2.0, while newer upstream releases may carry commercial terms).

## Anti-Patterns (`[-]`)

- **Anti-Pattern -- Dual-Write (DB Commit + Direct Publish)**: Crash between commit and publish silently drops events and corrupts downstream projections.
- **Anti-Pattern -- Unconditional `BasicAckAsync` on Exception**: Silently destroys failed messages with zero DLX quarantine or alert.
- **Anti-Pattern -- Raw Payload / Secret Header Logging**: Leaks PII, bearer tokens, and `dapr-api-token` while bloating log ingest costs; allowlist metadata IDs only.
- **Anti-Pattern -- In-Memory Saga / Sequence State**: Lost on pod restart and split across replicas on scale-out; persist sagas with optimistic concurrency.

## Minimal Snippets (.NET 8-10)

```csharp
// RabbitMQ safe consumer ack/nack-to-DLX pattern
try
{
    await using var scope = scopeFactory.CreateAsyncScope();
    await HandleMessageAsync(scope.ServiceProvider, args.Body, ct);
    await channel.BasicAckAsync(args.DeliveryTag, multiple: false, ct);
}
catch (Exception ex)
{
    logger.LogError(ex, "Message {MessageId} failed; routing to DLX.", args.BasicProperties.MessageId);
    await channel.BasicNackAsync(args.DeliveryTag, multiple: false, requeue: false, ct);
}
```
