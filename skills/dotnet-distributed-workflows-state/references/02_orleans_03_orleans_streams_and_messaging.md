# Orleans Streams and Messaging Patterns

> **Upstream attribution**: Patterns distilled from `dotnet/orleans` (MIT, `main @ 5fed23e`): `samples/Streaming/`, `samples/Messaging/`. Target frameworks capped at `.NET 8/9/10`.

## Contents

- [When to Apply](#when-to-apply)
- [1. Implicit Stream Consumer Grain (`[ImplicitStreamSubscription]`)](#1-implicit-stream-consumer-grain-implicitstreamsubscription)
- [2. Producer Grain & `StreamId.Create`](#2-producer-grain--streamidcreate)
- [3. Silo Stream Provider Wiring & `PubSubStore`](#3-silo-stream-provider-wiring--pubsubstore)
- [4. Bad-to-Good Hardening Diff](#4-bad-to-good-hardening-diff)
- [Checklist](#checklist)

## When to Apply

Use Orleans Streams for decoupled grain-to-grain or client-to-grain eventing with automatic activation of matching consumer grains. Use `AddMemoryStreams` strictly for local development and tests; production workloads require durable queues (Azure Event Hubs, SQS, Kafka, NATS, etc.) and a durable `PubSubStore`.

## 1. Implicit Stream Consumer Grain (`[ImplicitStreamSubscription]`)

Decorating a grain with `[ImplicitStreamSubscription(namespace)]` automatically activates the grain whose key matches the stream key whenever a message arrives on that namespace. Implement `IStreamSubscriptionObserver` to attach your `IAsyncObserver<T>` during `OnSubscribed`.

```csharp
using Microsoft.Extensions.Logging;
using Orleans;
using Orleans.Streams;
using Orleans.Streams.Core;

internal static class StreamConstants
{
    public const string ProviderName = "OrdersStream";
    public const string Namespace = "order-events";
}

[GenerateSerializer]
public sealed record OrderStreamEvent(
    [property: Id(0)] string EventId,
    [property: Id(1)] string Status);

public interface IOrderConsumerGrain : IGrainWithGuidKey;

[ImplicitStreamSubscription(StreamConstants.Namespace)]
internal sealed class OrderConsumerGrain(ILogger<OrderConsumerGrain> logger)
    : Grain, IOrderConsumerGrain, IStreamSubscriptionObserver
{
    private readonly HashSet<string> _seenEventIds = [];

    public Task OnSubscribed(IStreamSubscriptionHandleFactory handleFactory)
    {
        var handle = handleFactory.Create<OrderStreamEvent>();
        return handle.ResumeAsync(new Observer(this, logger));
    }

    private sealed class Observer(OrderConsumerGrain owner, ILogger logger)
        : IAsyncObserver<OrderStreamEvent>
    {
        public Task OnNextAsync(OrderStreamEvent item, StreamSequenceToken? token = null)
        {
            // Deduplicate at-least-once deliveries before applying side effects.
            if (!owner._seenEventIds.Add(item.EventId))
            {
                return Task.CompletedTask;
            }

            logger.LogInformation("Processed {EventId} -> {Status}", item.EventId, item.Status);
            return Task.CompletedTask;
        }

        public Task OnCompletedAsync() => Task.CompletedTask;

        public Task OnErrorAsync(Exception ex)
        {
            logger.LogError(ex, "Stream error on {GrainId}", owner.GetPrimaryKey());
            return Task.CompletedTask;
        }
    }
}
```

## 2. Producer Grain & `StreamId.Create`

Publish events via `this.GetStreamProvider(providerName).GetStream<T>(StreamId.Create(ns, key))`. Keep payloads small and `[GenerateSerializer]`-annotated.

```csharp
using Orleans;
using Orleans.Runtime;
using Orleans.Streams;

public interface IOrderProducerGrain : IGrainWithGuidKey
{
    Task PublishStatusAsync(string eventId, string status);
}

internal sealed class OrderProducerGrain : Grain, IOrderProducerGrain
{
    private IAsyncStream<OrderStreamEvent>? _stream;

    public override Task OnActivateAsync(CancellationToken cancellationToken)
    {
        var streamProvider = this.GetStreamProvider(StreamConstants.ProviderName);
        var streamId = StreamId.Create(StreamConstants.Namespace, this.GetPrimaryKey());
        _stream = streamProvider.GetStream<OrderStreamEvent>(streamId);
        return base.OnActivateAsync(cancellationToken);
    }

    public Task PublishStatusAsync(string eventId, string status) =>
        if (_stream is null)
            throw new InvalidOperationException("Order stream is not initialized.");
        return _stream.OnNextAsync(new OrderStreamEvent(eventId, status));
}
```

## 3. Silo Stream Provider Wiring & `PubSubStore`

Every stream provider expects a `"PubSubStore"` grain storage registration when using explicit subscriptions. In production, back `"PubSubStore"` with durable storage and replace `AddMemoryStreams` with a durable queue provider.

```csharp
using Microsoft.Extensions.Hosting;
using Orleans.Hosting;
using Orleans.Providers;

internal static class StreamHostExtensions
{
    public static void AddDevStreams(this ISiloBuilder siloBuilder)
    {
        siloBuilder
            .AddMemoryStreams<DefaultMemoryMessageBodySerializer>(StreamConstants.ProviderName)
            .AddMemoryGrainStorage("PubSubStore");
    }
}
```

## 4. Bad-to-Good Hardening Diff

```csharp
// BAD: Using memory streams in production + assuming exactly-once delivery without deduplication.
siloBuilder.AddMemoryStreams(StreamConstants.ProviderName); // Volatile: drops messages on silo crash!
public Task OnNextAsync(OrderStreamEvent item, StreamSequenceToken? token = null) =>
    ChargeCardAsync(item.EventId); // Duplicate delivery charges the customer twice!

// GOOD: Durable queue provider + idempotent consumer guard (persisted dedup set in production).
public async Task OnNextAsync(OrderStreamEvent item, StreamSequenceToken? token = null)
{
    if (await HasProcessedAsync(item.EventId))
    {
        return;
    }

    await ChargeCardIdempotentlyAsync(item.EventId);
    await MarkProcessedAsync(item.EventId);
}
```

## Checklist

- [ ] Production silos use durable stream providers and durable `"PubSubStore"`, never `AddMemoryStreams`.
- [ ] Stream consumers are idempotent (deduplicate by stable `EventId` persisted outside transient memory for critical side effects).
- [ ] Explicit subscriptions resume handles inside `OnActivateAsync` and unsubscribe cleanly when retired.
- [ ] Stream payloads carry `[GenerateSerializer]` and explicit `[Id(n)]` tags.
