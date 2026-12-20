# 01. Pub/Sub, CloudEvents, and CEL Routing

## Contents

- [Context and Package Selection](#context-and-package-selection)
- [1. Host Wiring and Publishing with Dapr.Messaging](#1-host-wiring-and-publishing-with-daprmessaging)
- [2. CEL Content-Based Routing and Dead-Letter Topics](#2-cel-content-based-routing-and-dead-letter-topics)
- [3. Bulk Subscribe and Dynamic Streaming Worker](#3-bulk-subscribe-and-dynamic-streaming-worker)
- [4. Classic Controller Topic Routing and CloudEvents](#4-classic-controller-topic-routing-and-cloudevents)
- [5. Bad-to-Good Hardening Diff](#5-bad-to-good-hardening-diff)
- [Checklist](#checklist)
- [Upstream Attribution](#upstream-attribution)

## Context and Package Selection

Use `Dapr.Messaging` for new `.NET 8/9/10` services that want compile-time
handler discovery, bidirectional gRPC streaming subscriptions, CEL routing, and
explicit `TopicResponseAction` semantics. Use `Dapr.AspNetCore` `[Topic]` when
integrating with existing MVC controllers and HTTP push callbacks.

## 1. Host Wiring and Publishing with Dapr.Messaging

```csharp
using System.Text;
using Dapr.Messaging;
using Dapr.Messaging.PublishSubscribe;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddDaprMessaging();

var app = builder.Build();

app.MapPost("/shipments", async (
    ShipmentNotice notice,
    IDaprPublishSubscribeClient pubsub,
    CancellationToken ct) =>
{
    var options = new PublishOptions
    {
        Metadata =
        {
            ["cloudevent.type"] = "shipping.notice.v1",
            ["ttlInSeconds"] = "120"
        }
    };
    await pubsub.PublishEventAsync("pubsub", "shipments", notice, options, ct);
    return Results.Accepted(value: new { notice.ShipmentId });
});

app.MapPost("/shipments/batch", async (
    IReadOnlyList<ShipmentNotice> batch,
    IDaprPublishSubscribeClient pubsub,
    CancellationToken ct) =>
{
    var result = await pubsub.BulkPublishEventAsync("pubsub", "shipments", batch, cancellationToken: ct);
    return Results.Ok(new { FailedCount = result.FailedEntries.Count });
});

app.MapPost("/shipments/raw", async (IDaprPublishSubscribeClient pubsub, CancellationToken ct) =>
{
    var bytes = Encoding.UTF8.GetBytes("ping");
    await pubsub.PublishByteEventAsync("pubsub", "shipments-raw", bytes, dataContentType: "text/plain", cancellationToken: ct);
    return Results.Accepted();
});

app.Run();

internal sealed record ShipmentNotice(string ShipmentId, string Tier, string Country, double WeightKg);
```

## 2. CEL Content-Based Routing and Dead-Letter Topics

Lower `Priority` values evaluate first. Always attach a `DeadLetterTopic` so
dropped or retry-exhausted messages are captured for inspection rather than lost.

```csharp
using Dapr.Messaging;
using Dapr.Messaging.PublishSubscribe;

[DaprTopic("pubsub", "shipments", Match = "event.data.tier == 'express'", Priority = 1, DeadLetterTopic = "shipments-dlq")]
[DaprTopicMetadata("routingType", "express-tier")]
internal sealed class ExpressShipmentHandler(ILogger<ExpressShipmentHandler> logger)
    : ITopicHandler<ShipmentNotice>
{
    public Task<TopicResponseAction> HandleAsync(
        ShipmentNotice message,
        TopicContext context,
        CancellationToken cancellationToken)
    {
        if (message.WeightKg <= 0)
        {
            logger.LogWarning("Dropping invalid shipment {ShipmentId} ({MessageId})", message.ShipmentId, context.MessageId);
            return Task.FromResult(TopicResponseAction.Drop);
        }

        logger.LogInformation("Processing express shipment {ShipmentId}", message.ShipmentId);
        return Task.FromResult(TopicResponseAction.Success);
    }
}

[DaprTopic("pubsub", "shipments-dlq")]
internal sealed class ShipmentDeadLetterHandler(ILogger<ShipmentDeadLetterHandler> logger)
    : ITopicHandler<ShipmentNotice>
{
    public Task<TopicResponseAction> HandleAsync(
        ShipmentNotice message,
        TopicContext context,
        CancellationToken cancellationToken)
    {
        logger.LogError("DLQ shipment {ShipmentId} from {Topic} ({MessageId})", message.ShipmentId, context.TopicName, context.MessageId);
        return Task.FromResult(TopicResponseAction.Success);
    }
}
```

## 3. Bulk Subscribe and Dynamic Streaming Worker

Enable batching via `BulkSubscribe = true` on `[DaprTopic]` for high-throughput
telemetry, or open runtime subscriptions inside a `BackgroundService` with
supervision around `IDaprSubscription.Completion`.

```csharp
using Dapr;
using Dapr.Messaging;
using Dapr.Messaging.PublishSubscribe;

[DaprTopic("pubsub", "device-readings", BulkSubscribe = true, MaxMessagesCount = 50, MaxAwaitDurationMs = 500)]
internal sealed class ReadingHandler : ITopicHandler<DeviceReading>
{
    public Task<TopicResponseAction> HandleAsync(DeviceReading reading, TopicContext context, CancellationToken ct) =>
        Task.FromResult(double.IsFinite(reading.Celsius) ? TopicResponseAction.Success : TopicResponseAction.Drop);
}

internal sealed record DeviceReading(string DeviceId, double Celsius);

internal sealed class TenantStreamWorker(DaprPublishSubscribeClient client, ILogger<TenantStreamWorker> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var policy = new MessageHandlingPolicy(TimeSpan.FromSeconds(10), TopicResponseAction.Retry);
        var options = new DaprSubscriptionOptions(policy)
        {
            DeadLetterTopic = "tenant-events-dlq",
            ErrorHandler = ex => { logger.LogWarning("Stream error: {Message}", ex.Message); return Task.CompletedTask; }
        };

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var sub = await client.SubscribeAsync("pubsub", "tenant-events", options, HandleAsync, stoppingToken);
                await ((IDaprSubscription)sub).Completion.WaitAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (DaprException ex) { logger.LogError(ex, "Subscription faulted; retrying"); }
            await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
        }
    }

    private static Task<TopicResponseAction> HandleAsync(TopicMessage msg, CancellationToken ct) =>
        Task.FromResult(msg.Data.IsEmpty ? TopicResponseAction.Drop : TopicResponseAction.Success);
}
```

## 4. Classic Controller Topic Routing and CloudEvents

```csharp
using Dapr;
using Dapr.AspNetCore;
using Microsoft.AspNetCore.Mvc;

// Startup/Program pipeline:
// builder.Services.AddControllers().AddDapr();
// app.UseCloudEvents(new CloudEventsMiddlewareOptions { ForwardCloudEventPropertiesAsHeaders = false });
// app.MapSubscribeHandler();
// app.MapControllers();

[ApiController]
internal sealed class PaymentsController : ControllerBase
{
    [Topic("pubsub", "payments", "event.type == \"payment.v2\"", 1)]
    [HttpPost("payments-v2")]
    public IActionResult OnPaymentV2(PaymentEvent evt) => evt.Amount > 0 ? Ok() : BadRequest();
}

internal sealed record PaymentEvent(string PaymentId, decimal Amount);
```

## 5. Bad-to-Good Hardening Diff

```csharp
// BAD: retries malformed JSON forever (poison-message loop) and drops no DLQ record.
[DaprTopic("pubsub", "orders")]
public sealed class BadOrderHandler : ITopicHandler<OrderMsg>
{
    public Task<TopicResponseAction> HandleAsync(OrderMsg msg, TopicContext ctx, CancellationToken ct) =>
        string.IsNullOrEmpty(msg.OrderId)
            ? Task.FromResult(TopicResponseAction.Retry)
            : Task.FromResult(TopicResponseAction.Success);
}

// GOOD: binds DeadLetterTopic and returns Drop for non-transient validation failures.
[DaprTopic("pubsub", "orders", DeadLetterTopic = "orders-dlq")]
internal sealed class GoodOrderHandler : ITopicHandler<OrderMsg>
{
    public Task<TopicResponseAction> HandleAsync(OrderMsg msg, TopicContext ctx, CancellationToken ct) =>
        string.IsNullOrEmpty(msg.OrderId)
            ? Task.FromResult(TopicResponseAction.Drop)
            : Task.FromResult(TopicResponseAction.Success);
}

internal sealed record OrderMsg(string OrderId);
```

## Checklist

- [+] Use `Dapr.Messaging` source-generated `[DaprTopic]` handlers for new services.
- [+] Configure `DeadLetterTopic` on every production subscription.
- [+] Check `BulkPublishEventAsync` `FailedEntries` instead of assuming all-or-nothing success.
- [+] Wrap `SubscribeAsync` inside a supervised retry loop awaiting `IDaprSubscription.Completion`.
- [+] Leave `ForwardCloudEventPropertiesAsHeaders` disabled unless a downstream contract explicitly requires it.

## Upstream Attribution

Patterns verified statically against `dapr/dotnet-sdk` (`master @ b1b4e5c`, Apache-2.0):
`examples/Messaging/01-Publishing/Program.cs`,
`examples/Messaging/02-Streaming/Program.cs`,
`examples/Messaging/03-RoutingAndDeadLetter/Handlers.cs`,
`examples/Messaging/04-BulkSubscribe/Handlers.cs`,
`examples/Messaging/07-DynamicStreaming/DynamicSubscriberService.cs`, and
`examples/AspNetCore/ControllerSample/Startup.cs`.
