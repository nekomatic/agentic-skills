# MassTransit Bus Configuration, Consumers & Testing

## Contents

- [When to Apply](#when-to-apply)
- [1. Host & DI Registration with Retry and Redelivery](#1-host--di-registration-with-retry-and-redelivery)
- [2. Idempotent Consumer & Request-Response Client](#2-idempotent-consumer--request-response-client)
- [3. In-Memory Test Harness Verification](#3-in-memory-test-harness-verification)
- [4. Hardening Diff: Swallowed Exceptions vs Proper Faulting](#4-hardening-diff-swallowed-exceptions-vs-proper-faulting)
- [Checklist & Source Attribution](#checklist--source-attribution)

## When to Apply

Use this reference when standing up a new `.NET 8/9/10` worker or ASP.NET Core host with `AddMassTransit`, implementing `IConsumer<T>`, wiring `IRequestClient<T>`, or writing fast deterministic consumer tests with `ITestHarness`.

## 1. Host & DI Registration with Retry and Redelivery

Register consumers explicitly (or via `AddConsumers(typeof(Program).Assembly)`), set kebab-case endpoint naming, separate immediate in-memory retries from delayed redelivery, and call `ConfigureEndpoints(context)` last.

```csharp
using MassTransit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddMassTransit(x =>
{
    x.SetKebabCaseEndpointNameFormatter();
    x.AddConsumer<SubmitOrderConsumer, SubmitOrderConsumerDefinition>();
    x.AddRequestClient<CheckInventory>(RequestTimeout.After(s: 10));

    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host(builder.Configuration["RabbitMq:Host"] ?? "localhost", h =>
        {
            h.Username(builder.Configuration["RabbitMq:User"] ?? "guest");
            h.Password(builder.Configuration["RabbitMq:Pass"] ?? "guest");
        });

        cfg.UseDelayedRedelivery(r => r.Intervals(
            TimeSpan.FromMinutes(1),
            TimeSpan.FromMinutes(5),
            TimeSpan.FromMinutes(15)));

        cfg.UseMessageRetry(r =>
        {
            r.Ignore<ArgumentException>();
            r.Interval(3, TimeSpan.FromSeconds(2));
        });

        cfg.ConfigureEndpoints(context);
    });
});

await builder.Build().RunAsync();
```

## 2. Idempotent Consumer & Request-Response Client

Keep message contracts immutable records in a shared contracts project using explicit namespaces. Always forward `context.CancellationToken` and guard concurrency per endpoint via `ConsumerDefinition<T>`.

```csharp
using MassTransit;

namespace Contoso.Orders.Contracts;

public sealed record SubmitOrder(Guid OrderId, string CustomerId, decimal Total);
public sealed record CheckInventory(string Sku, int Quantity);
public sealed record InventoryStatus(string Sku, bool Available);

internal sealed class SubmitOrderConsumer(
    IRequestClient<CheckInventory> inventoryClient,
    ILogger<SubmitOrderConsumer> logger) : IConsumer<SubmitOrder>
{
    public async Task Consume(ConsumeContext<SubmitOrder> context)
    {
        var msg = context.Message;
        var ct = context.CancellationToken;

        var reply = await inventoryClient.GetResponse<InventoryStatus>(
            new CheckInventory("SKU-100", 1), ct);

        if (!reply.Message.Available)
        {
            throw new InvalidOperationException($"Stock unavailable for order {msg.OrderId}");
        }

        await context.Publish(new OrderAccepted(msg.OrderId, DateTimeOffset.UtcNow), ct);
        logger.LogInformation("Accepted order {OrderId} (MessageId {MessageId})", msg.OrderId, context.MessageId);
    }
}

public sealed record OrderAccepted(Guid OrderId, DateTimeOffset AcceptedAt);

internal sealed class SubmitOrderConsumerDefinition : ConsumerDefinition<SubmitOrderConsumer>
{
    public SubmitOrderConsumerDefinition()
    {
        ConcurrentMessageLimit = 16;
    }

    protected override void ConfigureConsumer(
        IReceiveEndpointConfigurator endpointConfigurator,
        IConsumerConfigurator<SubmitOrderConsumer> consumerConfigurator,
        IRegistrationContext context)
    {
        consumerConfigurator.UseMessageRetry(r => r.Exponential(3,
            TimeSpan.FromMilliseconds(200),
            TimeSpan.FromSeconds(2),
            TimeSpan.FromMilliseconds(200)));
    }
}
```

## 3. In-Memory Test Harness Verification

Use `AddMassTransitTestHarness` for unit/integration checks without a broker. Always assert both consumption and absence of faults.

```csharp
using MassTransit;
using MassTransit.Testing;
using Microsoft.Extensions.DependencyInjection;

await using var provider = new ServiceCollection()
    .AddMassTransitTestHarness(x =>
    {
        x.AddConsumer<OrderAcceptedAuditConsumer>();
    })
    .BuildServiceProvider(true);

var harness = provider.GetRequiredService<ITestHarness>();
await harness.Start();

await harness.Bus.Publish(new OrderAccepted(Guid.NewGuid(), DateTimeOffset.UtcNow));

var consumed = await harness.Consumed.Any<OrderAccepted>();
var faulted = await harness.Consumed.Any<Fault<OrderAccepted>>();
if (!consumed || faulted)
{
    throw new InvalidOperationException("Consumer did not process OrderAccepted cleanly.");
}
```

## 4. Hardening Diff: Swallowed Exceptions vs Proper Faulting

```csharp
// [-] BAD: swallows exception, acks message, hides outages from _error queue and OTel
public async Task Consume(ConsumeContext<SubmitOrder> context)
{
    try
    {
        await _processor.ProcessAsync(context.Message, CancellationToken.None);
    }
    catch (Exception ex)
    {
        _logger.LogError(ex, "Order failed");
    }
}

// [+] GOOD: propagates CancellationToken and lets MassTransit retry/move to _error
public async Task Consume(ConsumeContext<SubmitOrder> context)
{
    await _processor.ProcessAsync(context.Message, context.CancellationToken);
}
```

## Checklist & Source Attribution

- [+] Call `ConfigureEndpoints(context)` after bus-level filters, retries, and redelivery.
- [+] Pass `context.CancellationToken` to every async call in `Consume`.
- [+] Exclude deterministic validation exceptions with `r.Ignore<T>`.
- [+] Keep `IRequestClient<T>` timeouts shorter than upstream HTTP gateway timeouts.
- [+] Configure `ConcurrentMessageLimit` explicitly on IO-heavy consumers.
- **Upstream basis**: `MassTransit/MassTransit` (`develop @ 42e2867`, Apache-2.0): `src/Transports/MassTransit.RabbitMqTransport/Configuration/RabbitMqBusFactoryConfiguratorExtensions.cs`, `src/MassTransit/Configuration/MessageRetryConfigurationExtensions.cs`, `src/MassTransit/Configuration/DelayedRedeliveryExtensions.cs`, `tests/MassTransit.Tests/Configuration/`. Verify exact pinned release license before upgrade.
