# Cloud Messaging Anti-Patterns & Header/Payload Logging Diffs

## Context

Most production incidents in cloud and direct-broker messaging come from five
recurring defects: static credentials, raw payload or header logging, blind
Ack/Delete on exception, missing DLQ/visibility tuning, and non-idempotent
consumers. Use the diffs below during code review and PR hardening.

## 1. Static Keys vs. Passwordless Cloud Identity

```csharp
// BAD: Hardcoded SAS connection string or static AWS access key in config/code.
var client = new ServiceBusClient(
    "Endpoint=sb://orders.servicebus.windows.net/;SharedAccessKeyName=...;SharedAccessKey=...");

// GOOD: Managed Identity / Workload Identity / IAM Role via DefaultAzureCredential.
builder.Services.AddAzureClients(clients =>
{
    var ns = builder.Configuration["ServiceBus:FullyQualifiedNamespace"]
        ?? throw new InvalidOperationException("Missing ServiceBus:FullyQualifiedNamespace");

    clients.AddServiceBusClientWithNamespace(ns)
        .WithCredential(new DefaultAzureCredential());
});
```

## 2. Raw Payload & Header Logging Trap (`AWS.Messaging` & `RabbitMQ`)

```csharp
// BAD: Turning on message content logging or attaching full raw JSON to OTel spans
// leaks PII, payment data, bearer tokens, and increases telemetry billing.
builder.Services.AddAWSMessageBus(bus =>
{
    bus.EnableMessageContentLogging(); // PII leak hazard in production!
});
activity?.SetTag("message", rawJsonPayload);
logger.LogWarning(ex, "Error processing {Message}", rawJsonPayload);

// GOOD: Leave EnableMessageContentLogging() disabled (the safe default) and log
// only non-sensitive envelope identifiers and structured error metadata.
logger.LogWarning(ex, "Failed processing {MessageType} {MessageId}",
    messageEnvelope.MessageTypeIdentifier,
    messageEnvelope.Id);
```

## 3. Blind `BasicAckAsync` on Exception vs. DLX Routing

```csharp
// BAD: Seen in naive RabbitMQ demos -- acknowledging inside/after a catch block
// silently deletes failed and poison messages permanently.
try
{
    await ProcessEventAsync(routingKey, body);
}
catch (Exception ex)
{
    logger.LogWarning(ex, "Processing failed");
}
await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false);

// GOOD: Ack ONLY on success; on unrecoverable failure Nack with requeue: false
// so the broker routes the message to a Dead-Letter Exchange (DLX) for inspection.
try
{
    await ProcessEventAsync(routingKey, body);
    await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false, ct);
}
catch (Exception ex)
{
    logger.LogError(ex, "Routing failed message {DeliveryTag} to DLX", eventArgs.DeliveryTag);
    await channel.BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: false, ct);
}
```

## 4. Missing DLQ & SQS Visibility / Service Bus Lock Alignment

```text
Symptom: Healthy handler still processes the same message twice concurrently.
Root cause: SQS VisibilityTimeout (default 30s) or Service Bus LockDuration
            expired before the handler finished.

Hardening formula:
- SQS Worker poller:  VisibilityTimeout >= 3x p99 handler duration + DLQ maxReceiveCount (3--5)
- SQS AWS Lambda:     VisibilityTimeout >= 6x Lambda Timeout + ReportBatchItemFailures = true
- Azure Service Bus:  AutoCompleteMessages = false + MaxAutoLockRenewalDuration >= max job time
- GCP Pub/Sub:        Ack deadline >= p99 handler duration + Dead-letter topic (maxDeliveryAttempts)
```

## 5. Security & Reliability Review Checklist

- `[+]` **No static keys**: Zero `SharedAccessKey`, AWS `AccessKeyId`, or GCP
 service-account JSON files in repo, env defaults, or Docker layers.
- `[+]` **Redacted logs & traces**: `EnableMessageContentLogging` is off;
 HTTP push headers (`Authorization`, `Cookie`) are never dumped to logs.
- `[+]` **DLQ wired & monitored**: Every queue/subscription has a DLQ/DLT with
 an alert firing when depth rises above zero.
- `[+]` **Deduplication tested**: Replaying the exact same `MessageId` twice
 produces zero duplicate database rows or external charges.
- `[+]` **FIFO uniqueness**: `MessageDeduplicationId` is explicitly supplied
 on SQS FIFO sends when distinct events could share identical bodies.
- `[+]` **No dual-writes**: State changes and outbound publishes share a
 transactional outbox or durable workflow boundary.

## Attribution

Distilled from `awslabs/aws-dotnet-messaging` (`main @ a4d8057`, Apache-2.0,
`sampleapps/PublisherAPI/Program.cs`), `dotnet/eShop` (`main @ f75cb1d`, MIT,
`src/EventBusRabbitMQ/RabbitMQEventBus.cs` L161-L180), and
.
