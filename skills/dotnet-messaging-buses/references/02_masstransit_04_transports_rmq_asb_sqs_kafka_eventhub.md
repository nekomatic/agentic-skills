# MassTransit Transports & Riders: RMQ, ASB, SQS, Kafka & Event Hubs

## Contents

- [When to Apply](#when-to-apply)
- [Transport & Rider Selection Matrix](#transport--rider-selection-matrix)
- [1. Azure Service Bus with Managed Identity & Amazon SQS](#1-azure-service-bus-with-managed-identity--amazon-sqs)
- [2. Kafka Rider alongside a Primary Bus](#2-kafka-rider-alongside-a-primary-bus)
- [3. Azure Event Hubs Rider](#3-azure-event-hubs-rider)
- [4. Hardening Diff: Connection Strings vs Identity & Quotas](#4-hardening-diff-connection-strings-vs-identity--quotas)
- [Checklist & Source Attribution](#checklist--source-attribution)

## When to Apply

Use this reference when configuring MassTransit's broker transports (`UsingRabbitMq`, `UsingAzureServiceBus`, `UsingAmazonSqs`) or event-streaming riders (`AddRider` with `UsingKafka` or `UsingEventHub`).

## Transport & Rider Selection Matrix

| Option | Extension Method | Role | Best Fit |
| --- | --- | --- | --- |
| RabbitMQ | `UsingRabbitMq` | Primary bus transport | On-prem/K8s AMQP routing, flexible exchanges |
| Azure Service Bus | `UsingAzureServiceBus` | Primary bus transport | Azure enterprise queues/topics, sessions, RBAC |
| Amazon SQS/SNS | `UsingAmazonSqs` | Primary bus transport | AWS serverless/container workloads, IAM roles |
| Apache Kafka | `r.UsingKafka` | Rider (`AddRider`) | High-throughput replayable log/event streaming |
| Azure Event Hubs | `r.UsingEventHub` | Rider (`AddRider`) | Azure high-throughput telemetry/event ingestion |

## 1. Azure Service Bus with Managed Identity & Amazon SQS

Pass the fully qualified namespace (`<ns>.servicebus.windows.net`) to Azure Service Bus so the Azure SDK uses `DefaultAzureCredential` rather than embedded SAS keys. On AWS, rely on IAM task/instance roles rather than hardcoded keys.

```csharp
using Azure.Identity;
using MassTransit;

// Azure Service Bus (primary bus)
builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<OrderShippedConsumer>();

    x.UsingAzureServiceBus((context, cfg) =>
    {
        cfg.Host(builder.Configuration["ServiceBus:FullyQualifiedNamespace"], h =>
        {
            h.TokenCredential = new DefaultAzureCredential();
        });

        cfg.ConfigureEndpoints(context);
    });
});

// Amazon SQS (primary bus -- uses IAM role credential chain)
builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<OrderShippedConsumer>();

    x.UsingAmazonSqs((context, cfg) =>
    {
        cfg.Host(builder.Configuration["Aws:Region"] ?? "us-east-1", _ => { });
        cfg.ConfigureEndpoints(context);
    });
});
```

## 2. Kafka Rider alongside a Primary Bus

Kafka and Event Hubs are **riders** attached via `AddRider`, not replacements for the bus control plane. You register consumers inside `AddRider` and wire `TopicEndpoint<TKey, TValue>` (or `TopicEndpoint<T>`) inside `UsingKafka`.

```csharp
using Confluent.Kafka;
using MassTransit;

public sealed record TelemetryPoint(string DeviceId, double Celsius, DateTimeOffset RecordedAt);

internal sealed class TelemetryConsumer(ILogger<TelemetryConsumer> logger)
    : IConsumer<TelemetryPoint>
{
    public Task Consume(ConsumeContext<TelemetryPoint> context)
    {
        logger.LogDebug("Device {DeviceId}: {Temp}C", context.Message.DeviceId, context.Message.Celsius);
        return Task.CompletedTask;
    }
}

builder.Services.AddMassTransit(x =>
{
    x.UsingInMemory(); // Or RabbitMQ/ASB/SQS/Postgres if the service also needs commands/sagas

    x.AddRider(rider =>
    {
        rider.AddConsumer<TelemetryConsumer>();
        rider.AddProducer<TelemetryPoint>("telemetry-raw");

        rider.UsingKafka((context, k) =>
        {
            k.Host(builder.Configuration["Kafka:BootstrapServers"]);

            k.TopicEndpoint<string, TelemetryPoint>(
                "telemetry-raw",
                "telemetry-ingest-group",
                e =>
                {
                    e.AutoOffsetReset = AutoOffsetReset.Earliest;
                    e.ConfigureConsumer<TelemetryConsumer>(context);
                });
        });
    });
});
```

## 3. Azure Event Hubs Rider

Wire `UsingEventHub` with `ReceiveEndpoint(eventHubName, consumerGroup,...)` and checkpoint storage. Use `DefaultAzureCredential` for both Event Hubs and Blob checkpoint storage in production.

```csharp
using Azure.Identity;
using MassTransit;

builder.Services.AddMassTransit(x =>
{
    x.UsingInMemory();

    x.AddRider(rider =>
    {
        rider.AddConsumer<TelemetryConsumer>();

        rider.UsingEventHub((context, eh) =>
        {
            var credential = new DefaultAzureCredential();
            eh.Host(builder.Configuration["EventHub:FullyQualifiedNamespace"], credential);
            eh.Storage(
    new Uri(builder.Configuration["EventHub:CheckpointBlobUri"]
        ?? throw new InvalidOperationException("Missing config key 'EventHub:CheckpointBlobUri'.")),
    credential);

            eh.ReceiveEndpoint("telemetry-hub", "$Default", e =>
            {
                e.ConfigureConsumer<TelemetryConsumer>(context);
            });
        });
    });
});
```

## 4. Hardening Diff: Connection Strings vs Identity & Quotas

```csharp
// [-] BAD: embeds root SAS key in code/config and forgets RabbitMQ prefetch tuning
cfg.Host("Endpoint=sb://myns.servicebus.windows.net/;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SECRET");

// [+] GOOD: keyless managed identity + bounded concurrency/prefetch on the receive endpoint
cfg.Host("myns.servicebus.windows.net", h =>
{
    h.TokenCredential = new DefaultAzureCredential();
});
cfg.ReceiveEndpoint("orders", e =>
{
    e.PrefetchCount = 32;
    e.MaxConcurrentCalls = 16;
    e.ConfigureConsumer<OrderShippedConsumer>(context);
});
```

## Checklist & Source Attribution

- [+] Prefer `DefaultAzureCredential` (Azure) and IAM roles (AWS) over static keys or root SAS policies.
- [+] Set explicit `groupId` / `consumerGroup` names on Kafka and Event Hubs riders so scaling replicas share partitions instead of duplicating reads.
- [+] Configure `AutoOffsetReset` deliberately (`Earliest` for replay/backfill, `Latest` for real-time tailing).
- [+] Bound `PrefetchCount` and `ConcurrentMessageLimit` to prevent lock-expiration storms on slow consumers.
- [+] Do not attach `UsingInMemory` when you need durable commands or sagas; reserve it for pure rider-only hosts.
- **Upstream basis**: `MassTransit/MassTransit` (`develop @ 42e2867`, Apache-2.0): `src/Transports/MassTransit.RabbitMqTransport/`, `MassTransit.Azure.ServiceBus.Core/`, `MassTransit.AmazonSqsTransport/`, `MassTransit.KafkaIntegration/`, `MassTransit.EventHubIntegration/`. Verify exact pinned release license before upgrade.
