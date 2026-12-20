# AWS.Messaging: SQS, SNS & EventBridge Publisher and Subscriber

## Contents

- [Context](#context)
- [1. Publisher DI Wiring (Standard, FIFO, SNS, EventBridge)](#1-publisher-di-wiring-standard-fifo-sns-eventbridge)
- [2. Minimal API Endpoint: Generic vs. FIFO-Specific Publishers](#2-minimal-api-endpoint-generic-vs-fifo-specific-publishers)
- [3. Worker Poller, Handler & Cross-Cutting Middleware](#3-worker-poller-handler--cross-cutting-middleware)
- [Production Checklist](#production-checklist)
- [Attribution](#attribution)

## Context

`AWS.Messaging` (Apache-2.0, `awslabs/aws-dotnet-messaging`) provides an
idiomatic .NET abstraction over Amazon SQS (standard and FIFO), SNS fan-out,
and EventBridge. Publishers use `IMessagePublisher` for generic dispatch or
service-specific `ISQSPublisher` / `ISNSPublisher` when FIFO options such as
`MessageGroupId` are required. Subscribers host background SQS pollers via
`AddSQSPoller`, route envelopes to `IMessageHandler<T>` implementations, and
compose cross-cutting logic with `IHandlerMiddleware`.

All snippets target `.NET 8`, `.NET 9`, and `.NET 10` using the standard AWS
SDK credential chain (IAM role, IRSA, instance profile, or SSO in local dev).

## 1. Publisher DI Wiring (Standard, FIFO, SNS, EventBridge)

```csharp
using System.Text.Json;
using AWS.Messaging;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddAWSMessageBus(bus =>
{
    var queueUrl = builder.Configuration["AWS:Resources:OrdersQueueUrl"]
        ?? throw new InvalidOperationException("Missing AWS:Resources:OrdersQueueUrl");
    var fifoUrl = builder.Configuration["AWS:Resources:LedgerFifoUrl"]
        ?? throw new InvalidOperationException("Missing AWS:Resources:LedgerFifoUrl");
    var topicArn = builder.Configuration["AWS:Resources:OrderTopicArn"]
        ?? throw new InvalidOperationException("Missing AWS:Resources:OrderTopicArn");
    var eventBusArn = builder.Configuration["AWS:Resources:DomainEventBusArn"]
        ?? throw new InvalidOperationException("Missing AWS:Resources:DomainEventBusArn");

    bus.AddSQSPublisher<OrderCreated>(queueUrl, "orderCreated");
    bus.AddSQSPublisher<LedgerEntry>(fifoUrl, "ledgerEntry");
    bus.AddSNSPublisher<OrderShipped>(topicArn, "orderShipped");
    bus.AddEventBridgePublisher<CatalogItemUpdated>(eventBusArn, "catalogItemUpdated");

    bus.ConfigureSerializationOptions(options =>
    {
        options.SystemTextJsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };
    });

    // Keep EnableMessageContentLogging() disabled in production to avoid PII leaks.
});
```

## 2. Minimal API Endpoint: Generic vs. FIFO-Specific Publishers

```csharp
using AWS.Messaging;
using AWS.Messaging.Publishers.SNS;
using AWS.Messaging.Publishers.SQS;

app.MapPost("/orders", async (
    OrderCreated message,
    IMessagePublisher publisher,
    CancellationToken ct) =>
{
    await publisher.PublishAsync(message, ct);
    return Results.Accepted();
});

app.MapPost("/ledger", async (
    LedgerEntry entry,
    ISQSPublisher sqsPublisher,
    CancellationToken ct) =>
{
    await sqsPublisher.SendAsync(entry, new SQSOptions
    {
        MessageGroupId = $"account-{entry.AccountId}",
        MessageDeduplicationId = entry.EntryId
    }, ct);

    return Results.Accepted();
});

app.MapPost("/shipments", async (
    OrderShipped shipped,
    ISNSPublisher snsPublisher,
    CancellationToken ct) =>
{
    await snsPublisher.PublishAsync(shipped, new SNSOptions
    {
        MessageGroupId = $"order-{shipped.OrderId}"
    }, ct);

    return Results.Accepted();
});
```

## 3. Worker Poller, Handler & Cross-Cutting Middleware

```csharp
using AWS.Messaging;
using Microsoft.Extensions.Hosting;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddAWSMessageBus(bus =>
{
    var queueUrl = builder.Configuration["AWS:Resources:OrdersQueueUrl"]
        ?? throw new InvalidOperationException("Missing AWS:Resources:OrdersQueueUrl");

    bus.AddHandlerMiddleware<CorrelationMiddleware>();
    bus.AddSQSPoller(queueUrl);
    bus.AddMessageHandler<OrderCreatedHandler, OrderCreated>("orderCreated");
});

await builder.Build().RunAsync();

internal sealed class CorrelationMiddleware(ILogger<CorrelationMiddleware> logger)
    : IHandlerMiddleware
{
    public async Task<MessageProcessStatus> InvokeAsync<T>(
        MessageEnvelope<T> messageEnvelope,
        RequestDelegate next,
        CancellationToken token = default)
    {
        using var scope = logger.BeginScope(new Dictionary<string, object?>
        {
            ["MessageId"] = messageEnvelope.Id,
            ["MessageType"] = messageEnvelope.MessageTypeIdentifier
        });

        return await next();
    }
}

internal sealed class OrderCreatedHandler(ILogger<OrderCreatedHandler> logger)
    : IMessageHandler<OrderCreated>
{
    public Task<MessageProcessStatus> HandleAsync(
        MessageEnvelope<OrderCreated> messageEnvelope,
        CancellationToken token = default)
    {
        if (messageEnvelope?.Message is null)
            return Task.FromResult(MessageProcessStatus.Failed());

        logger.LogInformation("Processing order {OrderId}", messageEnvelope.Message.OrderId);
        // Perform idempotent side effect keyed on messageEnvelope.Id before returning Success.
        return Task.FromResult(MessageProcessStatus.Success());
    }
}
```

## Production Checklist

- `[+]` Fail fast on missing queue URLs or topic ARNs at host startup.
- `[+]` Use `ISQSPublisher` / `ISNSPublisher` for FIFO queues/topics; pass a
 deterministic `MessageDeduplicationId` rather than relying on content hashing
 for non-unique payloads.
- `[+]` Attach an SQS Redrive Policy (DLQ + `maxReceiveCount`) to every polled
 queue so returning `MessageProcessStatus.Failed` isolates poison messages.
- `[+]` Tune queue `VisibilityTimeout` above worst-case handler execution time.
- `[+]` Never log `messageEnvelope.Message` raw JSON in middleware or handlers.

## Attribution

Distilled from `awslabs/aws-dotnet-messaging` (`main @ a4d8057`, Apache-2.0):
`sampleapps/PublisherAPI/Program.cs`,
`sampleapps/PublisherAPI/Controllers/PublisherController.cs`,
`sampleapps/SubscriberService/Program.cs`,
`sampleapps/SubscriberService/MessageHandlers/ChatMessageHandler.cs`, and
`sampleapps/SubscriberService/Middleware/SampleMiddleware.cs`.
