# Azure Service Bus, GCP Pub/Sub & Direct RabbitMQ.Client

## Contents

- [Context](#context)
- [1. Azure Service Bus with DefaultAzureCredential & Peek-Lock](#1-azure-service-bus-with-defaultazurecredential--peek-lock)
- [2. Google Cloud Pub/Sub with ADC & Explicit Ack/Nack](#2-google-cloud-pubsub-with-adc--explicit-acknack)
- [3. Direct RabbitMQ.Client: DLX Settlement & Idempotent Consumption](#3-direct-rabbitmqclient-dlx-settlement--idempotent-consumption)
- [4. Claim Check & Idempotency Guard Pattern](#4-claim-check--idempotency-guard-pattern)
- [Production Checklist](#production-checklist)
- [Attribution](#attribution)

## Context

When targeting Azure, GCP, or on-prem RabbitMQ directly without a
broker-agnostic framework like MassTransit, follow passwordless cloud identity,
explicit message settlement, dead-letter isolation, and consumer idempotency.

## 1. Azure Service Bus with `DefaultAzureCredential` & Peek-Lock

```csharp
using Azure.Identity;
using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Azure;

// Program.cs -- zero connection strings or SAS keys.
builder.Services.AddAzureClients(clients =>
{
    var ns = builder.Configuration["ServiceBus:FullyQualifiedNamespace"]
        ?? throw new InvalidOperationException("Missing ServiceBus:FullyQualifiedNamespace");

    clients.AddServiceBusClientWithNamespace(ns)
        .WithCredential(new DefaultAzureCredential());
});
builder.Services.AddHostedService<OrderServiceBusWorker>();

internal sealed class OrderServiceBusWorker(
    ServiceBusClient client,
    ILogger<OrderServiceBusWorker> logger) : BackgroundService
{
    private ServiceBusProcessor? _processor;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _processor = client.CreateProcessor("orders", new ServiceBusProcessorOptions
        {
            AutoCompleteMessages = false,
            MaxConcurrentCalls = 5,
            MaxAutoLockRenewalDuration = TimeSpan.FromMinutes(5)
        });

        _processor.ProcessMessageAsync += HandleMessageAsync;
        _processor.ProcessErrorAsync += args =>
        {
            logger.LogError(args.Exception, "Service Bus error on {EntityPath}", args.EntityPath);
            return Task.CompletedTask;
        };

        await _processor.StartProcessingAsync(stoppingToken);
        await Task.Delay(Timeout.Infinite, stoppingToken)
            .ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
    }

    private async Task HandleMessageAsync(ProcessMessageEventArgs args)
    {
        try
        {
            // Process idempotently using args.Message.MessageId.
            await args.CompleteMessageAsync(args.Message, args.CancellationToken);
        }
        catch (FormatException ex)
        {
            // Permanent payload defect -> isolate immediately in DLQ.
            await args.DeadLetterMessageAsync(args.Message, "InvalidPayload", ex.Message);
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_processor is not null)
        {
            await _processor.StopProcessingAsync(cancellationToken);
            await _processor.DisposeAsync();
        }
        await base.StopAsync(cancellationToken);
    }
}
```

## 2. Google Cloud Pub/Sub with ADC & Explicit Ack/Nack

Use `PublisherClient` / `SubscriberClient` in long-running workers (backed by
ADC / GKE Workload Identity). On scale-to-zero platforms such as Cloud Run,
prefer HTTP push endpoints (verifying the Google-signed OIDC JWT + audience) or
unary `PublisherServiceApiClient` RPCs instead of background gRPC pull loops.

```csharp
using Google.Cloud.PubSub.V1;

internal sealed class OrderPubSubWorker(
    IConfiguration config,
    ILogger<OrderPubSubWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var projectId = config["Gcp:ProjectId"]
            ?? throw new InvalidOperationException("Missing Gcp:ProjectId");
        var subId = config["Gcp:SubscriptionId"]
            ?? throw new InvalidOperationException("Missing Gcp:SubscriptionId");

        var subscription = SubscriptionName.FromProjectSubscription(projectId, subId);
        var subscriber = await SubscriberClient.CreateAsync(subscription);

        using var _ = stoppingToken.Register(() =>
            subscriber.StopAsync(CancellationToken.None));

        await subscriber.StartAsync(async (PubsubMessage message, CancellationToken ct) =>
        {
            try
            {
                // Process idempotently using message.MessageId.
                return SubscriberClient.Reply.Ack;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Pub/Sub failed for {MessageId}", message.MessageId);
                return SubscriberClient.Reply.Nack;
            }
        });
    }
}
```

## 3. Direct `RabbitMQ.Client`: DLX Settlement & Idempotent Consumption

```csharp
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

public async Task OnMessageAsync(
    IChannel channel,
    BasicDeliverEventArgs args,
    IIdempotencyStore store,
    CancellationToken ct)
{
    var messageId = args.BasicProperties.MessageId;
    try
    {
        if (!string.IsNullOrEmpty(messageId) && await store.AlreadyProcessedAsync(messageId, ct))
        {
            await channel.BasicAckAsync(args.DeliveryTag, multiple: false, ct);
            return;
        }

        // Handle domain work inside a DB transaction that also records messageId.
        await channel.BasicAckAsync(args.DeliveryTag, multiple: false, ct);
    }
    catch (Exception)
    {
        // requeue: false routes to configured x-dead-letter-exchange (DLX).
        await channel.BasicNackAsync(args.DeliveryTag, multiple: false, requeue: false, ct);
    }
}
```

## 4. Claim Check & Idempotency Guard Pattern

Store payloads larger than broker limits (e.g., 256 KB SQS/Service Bus standard
tier) in Blob Storage / S3 / GCS and send only an immutable URI, SHA-256 hash,
and schema version on the queue. In consumers, enforce a unique DB constraint
on `(ConsumerName, MessageId)` inside the same transaction as business updates.

## Production Checklist

- `[+]` Disable SAS local auth on Azure Service Bus namespaces; assign RBAC
 roles (`Data Sender` / `Data Receiver`) to Managed Identities.
- `[+]` Never ship GCP service-account JSON key files; verify OIDC JWT bearer
 tokens and audience claims on Pub/Sub HTTP push endpoints.
- `[+]` Configure RabbitMQ queues with `x-dead-letter-exchange` and use a
 channel pool + publisher confirms rather than opening a channel per publish.
- `[+]` Do not block DI with `.GetAwaiter.GetResult` when constructing
 `PublisherClient`; initialize asynchronously in `IHostedService`.

## Attribution

Cross-referenced from
 and `dotnet/eShop` (`main @ f75cb1d`, MIT, cautionary RabbitMQ
reference).
