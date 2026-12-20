# MassTransit State Machine Sagas & Durable Persistence

## Contents

- [When to Apply](#when-to-apply)
- [1. State Machine Definition & Correlation](#1-state-machine-definition--correlation)
- [2. Durable Saga Repository Registrations](#2-durable-saga-repository-registrations)
- [3. Saga Concurrency & Finalization Test](#3-saga-concurrency--finalization-test)
- [4. Hardening Diff: In-Memory Saga vs Durable Optimistic/Pessimistic Lock](#4-hardening-diff-in-memory-saga-vs-durable-optimisticpessimistic-lock)
- [Checklist & Source Attribution](#checklist--source-attribution)

## When to Apply

Use `MassTransitStateMachine<TInstance>` when orchestrating multi-message workflows that correlate events by `CorrelationId` (for example order -> payment -> shipment -> completion) and must survive process restarts and horizontal scaling.

## 1. State Machine Definition & Correlation

Implement `SagaStateMachineInstance` with a `CorrelationId` and `CurrentState` property, declare `State` and `Event<T>` members, correlate every event explicitly, and call `SetCompletedWhenFinalized` so completed saga rows do not grow unboundedly.

```csharp
using MassTransit;

internal sealed class OrderFulfillmentState : SagaStateMachineInstance
{
    // Mutable setters required by MassTransit saga persistence stores.
    public Guid CorrelationId { get; set; }
    public string CurrentState { get; set; } = string.Empty;
    public string CustomerId { get; set; } = string.Empty;
    public DateTimeOffset? PaidAt { get; set; }
    public int Version { get; set; } // for optimistic concurrency stores
}

public sealed record OrderPlaced(Guid OrderId, string CustomerId);
public sealed record PaymentCaptured(Guid OrderId, DateTimeOffset CapturedAt);
public sealed record OrderCancelled(Guid OrderId, string Reason);

internal sealed class OrderFulfillmentStateMachine : MassTransitStateMachine<OrderFulfillmentState>
{
    public State AwaitingPayment { get; private set; } = string.Empty;
    public State Paid { get; private set; } = string.Empty;

    public Event<OrderPlaced> OrderPlaced { get; private set; } = string.Empty;
    public Event<PaymentCaptured> PaymentCaptured { get; private set; } = string.Empty;
    public Event<OrderCancelled> OrderCancelled { get; private set; } = string.Empty;

    public OrderFulfillmentStateMachine()
    {
        InstanceState(x => x.CurrentState);

        Event(() => OrderPlaced, x => x.CorrelateById(m => m.Message.OrderId));
        Event(() => PaymentCaptured, x => x.CorrelateById(m => m.Message.OrderId));
        Event(() => OrderCancelled, x => x.CorrelateById(m => m.Message.OrderId));

        Initially(
            When(OrderPlaced)
                .Then(ctx => ctx.Saga.CustomerId = ctx.Message.CustomerId)
                .TransitionTo(AwaitingPayment));

        During(AwaitingPayment,
            When(PaymentCaptured)
                .Then(ctx => ctx.Saga.PaidAt = ctx.Message.CapturedAt)
                .TransitionTo(Paid)
                .Finalize(),
            When(OrderCancelled)
                .Finalize());

        SetCompletedWhenFinalized();
    }
}
```

## 2. Durable Saga Repository Registrations

MassTransit ships pluggable saga repositories verified in `src/Persistence/`. Pick the repository matching your operational store and concurrency model:

```csharp
using MassTransit;

builder.Services.AddMassTransit(x =>
{
    var saga = x.AddSagaStateMachine<OrderFulfillmentStateMachine, OrderFulfillmentState>();

    // Option A: MongoDB (requires ISagaVersion for optimistic concurrency)
    saga.MongoDbRepository(r =>
    {
        r.Connection = builder.Configuration.GetConnectionString("Mongo");
        r.DatabaseName = "orders";
    });

    // Option B: Redis (optimistic or pessimistic concurrency mode)
    // saga.RedisRepository(builder.Configuration.GetConnectionString("Redis")!, r =>
    // {
    //     r.ConcurrencyMode = ConcurrencyMode.Pessimistic;
    //     r.KeyPrefix = "saga:order:";
    // });

    // Option C: Azure Cosmos DB
    // saga.CosmosRepository(builder.Configuration["Cosmos:AccountEndpoint"], r =>
    // {
    //     r.DatabaseId = "orders";
    //     r.ContainerId = "sagas";
    // });

    // Option D: Marten (PostgreSQL document store)
    // saga.MartenRepository();

    x.UsingRabbitMq((context, cfg) => cfg.ConfigureEndpoints(context));
});
```

## 3. Saga Concurrency & Finalization Test

Verify out-of-order and duplicate events using `ISagaStateMachineTestHarness` via `AddMassTransitTestHarness`.

```csharp
using MassTransit;
using MassTransit.Testing;
using Microsoft.Extensions.DependencyInjection;

await using var provider = new ServiceCollection()
    .AddMassTransitTestHarness(x =>
    {
        x.AddSagaStateMachine<OrderFulfillmentStateMachine, OrderFulfillmentState>();
    })
    .BuildServiceProvider(true);

var harness = provider.GetRequiredService<ITestHarness>();
await harness.Start();

var orderId = Guid.NewGuid();
await harness.Bus.Publish(new OrderPlaced(orderId, "cust-42"));
await harness.Bus.Publish(new PaymentCaptured(orderId, DateTimeOffset.UtcNow));

var sagaHarness = harness.GetSagaStateMachineHarness<OrderFulfillmentStateMachine, OrderFulfillmentState>();
var reachedPaid = await sagaHarness.Exists(orderId, x => x.Paid);
if (!reachedPaid.HasValue)
{
    throw new InvalidOperationException("Saga did not reach Paid state.");
}
```

## 4. Hardening Diff: In-Memory Saga vs Durable Optimistic/Pessimistic Lock

```csharp
// [-] BAD: loses every in-flight workflow on pod restart and breaks across multiple replicas
x.AddSagaStateMachine<OrderFulfillmentStateMachine, OrderFulfillmentState>()
    .InMemoryRepository();

// [+] GOOD: durable repository + concurrency protection + partitioned or retried updates
x.AddSagaStateMachine<OrderFulfillmentStateMachine, OrderFulfillmentState>()
    .MongoDbRepository(r =>
    {
        r.Connection = mongoConnString;
        r.DatabaseName = "orders";
    });
```

## Checklist & Source Attribution

- [+] Never deploy `.InMemoryRepository` outside unit tests or local prototypes.
- [+] Call `SetCompletedWhenFinalized` unless compliance requires retaining terminal rows (in which case archive or TTL them).
- [+] Define handling for out-of-order events (`DuringAny`, `Ignore`, or `UseInMemoryOutbox` / transactional outbox + retry on concurrency conflict).
- [+] Implement `ISagaVersion` when using optimistic concurrency on MongoDB, Redis, or EF Core.
- [+] Keep saga state lean (IDs, timestamps, statuses) -- do not embed large blobs or full payloads in saga documents.
- **Upstream basis**: `MassTransit/MassTransit` (`develop @ 42e2867`, Apache-2.0): `src/Persistence/MassTransit.MongoDbIntegration/Configuration/MongoDbSagaRepositoryRegistrationExtensions.cs`, `MassTransit.RedisIntegration/Configuration/RedisSagaRepositoryRegistrationExtensions.cs`, `MassTransit.Azure.Cosmos/Configuration/CosmosRepositoryConfigurationExtensions.cs`, `MassTransit.MartenIntegration/Configuration/MartenSagaRepositoryRegistrationExtensions.cs`, `tests/MassTransit.Tests/SagaStateMachineTests/`. Verify exact pinned release license before upgrade.
