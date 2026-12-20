# 02. On-Prem & Cloud Messaging Buses (.NET 8--10)

Choose the simplest broker and abstraction matching delivery guarantees,
Native AOT targets, operational footprint, and **pinned package licensing**.

## Broker & Abstraction Selector Matrix

| Technology | Delivery Default | Auth Standard | Native AOT | License Hygiene | Best Fit |
| --- | --- | --- | --- | --- | --- |
| `RabbitMQ` (Direct) | *At-least-once* w/ manual ack + DLX | TLS + scoped user/mTLS | Good | MPL-2.0 (broker) / Apache-2.0 client | On-prem queues, routing keys, DLX topologies |
| `Azure Service Bus` | *At-least-once* (peek-lock + DLQ) | `DefaultAzureCredential` / Managed Identity | Good | MIT SDK | Enterprise Azure queues, sessions, topics |
| `AWS SQS` / `SNS` | *At-least-once* (visibility timeout + DLQ) | IAM Task Role / ADC | Good | Apache-2.0 SDK | Serverless AWS fan-out & durable queues |
| `NATS` Core | ***At-most-once*** (ephemeral!) | NKeys / JWT + TLS | `[+]` `nats.net.v2` | Apache-2.0 | Ultra-low-latency telemetry & live fan-out |
| `NATS` JetStream | *At-least-once* (durable pull consumers) | NKeys / JWT + TLS | `[+]` `INatsSerializerRegistry` | Apache-2.0 | Lean durable RPC/events on Native AOT |
| `MassTransit` / `Wolverine` | Outbox + sagas + retries built in | Underlying broker auth | Check per release | **Verify exact pinned version license!** | Multi-broker `.NET` apps with complex sagas |
| `Dapr` Pub/Sub | CloudEvents over sidecar | Mandatory `dapr-api-token` | Good | Apache-2.0 | Polyglot K8s teams already running Dapr |

## Cloud-Native Auth (Zero Static Connection Strings)

Prefer Managed Identity / IAM / NKeys over hardcoded keys in `appsettings.json`:

```csharp
// Minimal original Azure Service Bus Managed Identity registration (.NET 8/9/10)
using Azure.Identity;
using Azure.Messaging.ServiceBus;

builder.Services.AddSingleton(_ =>
{
    var fqdn = builder.Configuration["ServiceBus:Fqdn"];
    if (string.IsNullOrWhiteSpace(fqdn))
        throw new InvalidOperationException("Missing ServiceBus:Fqdn.");
    return new ServiceBusClient(
        fullyQualifiedNamespace: fqdn,
        credential: new DefaultAzureCredential());
});
```

## Native AOT `NATS` JetStream Serializer Pattern

```csharp
// Always register a source-generated JSON serializer for Native AOT on nats.net.v2
var opts = NatsOpts.Default with
{
    Url = natsUrl,
    SerializerRegistry = new NatsJsonContextSerializerRegistry(AppJsonContext.Default)
};
await using var nats = new NatsConnection(opts);
```

## Runtime Traps

- **Core `NATS` durability trap**: Core NATS drops messages for offline
 subscribers silently. Use **JetStream** durable pull consumers whenever
 message loss is unacceptable.
- **License-drift trap**: Always inspect the exact NuGet version's `LICENSE`
 before upgrading broker abstractions (e.g., `MassTransit` `develop` snapshot
 was `Apache-2.0`, but future commercial license changes can occur across major
 versions).
- **Dapr sidecar trap**: Never expose the sidecar-to-app callback port without
 enforcing `dapr-api-token` and disabling raw header logging.

## Verification Checklist

- [ ] Broker auth uses Managed Identity, IAM role, NKeys, or mTLS (zero static keys in repo).
- [ ] Exact pinned license verified for every broker-abstraction package version.
- [ ] Offline-consumer durability explicitly configured (JetStream / Service Bus / DLX).
- [ ] Consumer prefetch counts and concurrency limits are explicitly bounded.
