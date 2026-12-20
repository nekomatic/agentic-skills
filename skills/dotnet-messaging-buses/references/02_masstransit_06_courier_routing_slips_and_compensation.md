# MassTransit Courier Routing Slips & Compensation

## Contents

- [When to Apply](#when-to-apply)
- [1. Execute & Compensate Activity Implementation](#1-execute--compensate-activity-implementation)
- [2. Activity Registration & RoutingSlipBuilder Execution](#2-activity-registration--routingslipbuilder-execution)
- [3. Observing Completion & Fault Events](#3-observing-completion--fault-events)
- [4. Hardening Diff: Missing Idempotency in Compensate](#4-hardening-diff-missing-idempotency-in-compensate)
- [Checklist & Source Attribution](#checklist--source-attribution)

## When to Apply

Use MassTransit **Courier** (`IActivity<TArguments, TLog>`, `RoutingSlipBuilder`) when executing a dynamic sequence of distributed steps where a later failure must trigger automatic reverse compensation of earlier completed steps without holding a distributed 2PC lock.

## 1. Execute & Compensate Activity Implementation

Keep `TArguments` (inputs) and `TLog` (minimum data required to undo) small and serializable. Return `context.Completed(log)` on success and `context.Compensated` after reversing the side effect.

```csharp
using MassTransit;

public sealed record ReserveStockArgs(Guid OrderId, string Sku, int Quantity);
public sealed record ReserveStockLog(Guid ReservationId, string Sku, int Quantity);

internal sealed class ReserveStockActivity(IInventoryClient inventory)
    : IActivity<ReserveStockArgs, ReserveStockLog>
{
    public async Task<ExecutionResult> Execute(ExecuteContext<ReserveStockArgs> context)
    {
        var args = context.Arguments;
        var reservationId = await inventory.ReserveAsync(
            args.OrderId, args.Sku, args.Quantity, context.CancellationToken);

        return context.Completed(new ReserveStockLog(reservationId, args.Sku, args.Quantity));
    }

    public async Task<CompensationResult> Compensate(CompensateContext<ReserveStockLog> context)
    {
        var log = context.Log;
        await inventory.ReleaseIdempotentAsync(log.ReservationId, context.CancellationToken);
        return context.Compensated();
    }
}

public sealed record ChargeCardArgs(Guid OrderId, string CardToken, decimal Amount);

internal sealed class ChargeCardActivity(IPaymentGateway payments)
    : IExecuteActivity<ChargeCardArgs>
{
    public async Task<ExecutionResult> Execute(ExecuteContext<ChargeCardArgs> context)
    {
        await payments.ChargeAsync(
            context.Arguments.OrderId,
            context.Arguments.CardToken,
            context.Arguments.Amount,
            context.CancellationToken);

        return context.Completed();
    }
}
```

## 2. Activity Registration & RoutingSlipBuilder Execution

Register activities with `AddActivity` / `AddExecuteActivity`, resolve their execute URIs using `IEndpointNameFormatter` (or configuration), build the itinerary with `RoutingSlipBuilder`, and execute it via `IBus.Execute`.

```csharp
using MassTransit;
using MassTransit.Courier.Contracts;

builder.Services.AddMassTransit(x =>
{
    x.SetKebabCaseEndpointNameFormatter();
    x.AddActivity<ReserveStockActivity, ReserveStockArgs, ReserveStockLog>();
    x.AddExecuteActivity<ChargeCardActivity, ChargeCardArgs>();
    x.AddConsumer<OrderSlipCompletedConsumer>();

    x.UsingRabbitMq((context, cfg) => cfg.ConfigureEndpoints(context));
});

// Initiator (HTTP handler or consumer)
public static async Task<Guid> StartCheckoutSlipAsync(
    IBus bus,
    Uri reserveExecuteUri,
    Uri chargeExecuteUri,
    Uri eventsUri,
    Guid orderId,
    string sku,
    int qty,
    string cardToken,
    decimal amount,
    CancellationToken ct)
{
    var trackingNumber = NewId.NextGuid();
    var slip = new RoutingSlipBuilder(trackingNumber);

    slip.AddActivity("ReserveStock", reserveExecuteUri, new ReserveStockArgs(orderId, sku, qty));
    slip.AddActivity("ChargeCard", chargeExecuteUri, new ChargeCardArgs(orderId, cardToken, amount));

    slip.AddVariable("OrderId", orderId);
    slip.AddSubscription(eventsUri, RoutingSlipEvents.All);

    await bus.Execute(slip.Build(), ct);
    return trackingNumber;
}
```

## 3. Observing Completion & Fault Events

Subscribe to `RoutingSlipCompleted` and `RoutingSlipFaulted` (or use `AddSubscription` to target a specific queue) to update read models or notify callers asynchronously.

```csharp
using MassTransit;
using MassTransit.Courier.Contracts;

internal sealed class OrderSlipCompletedConsumer(ILogger<OrderSlipCompletedConsumer> logger)
    : IConsumer<RoutingSlipCompleted>, IConsumer<RoutingSlipFaulted>
{
    public Task Consume(ConsumeContext<RoutingSlipCompleted> context)
    {
        logger.LogInformation("Routing slip {TrackingNumber} completed", context.Message.TrackingNumber);
        return Task.CompletedTask;
    }

    public Task Consume(ConsumeContext<RoutingSlipFaulted> context)
    {
        var firstException = context.Message.ActivityExceptions.FirstOrDefault();
        logger.LogWarning(
            "Routing slip {TrackingNumber} faulted in {Activity}: {Message}",
            context.Message.TrackingNumber,
            firstException?.Name,
            firstException?.ExceptionInfo?.Message);
        return Task.CompletedTask;
    }
}
```

## 4. Hardening Diff: Missing Idempotency in Compensate

```csharp
// [-] BAD: passing raw card PAN in variables + non-idempotent compensation that double-releases stock
slip.AddVariable("RawCardNumber", req.CardNumber);
public async Task<CompensationResult> Compensate(CompensateContext<ReserveStockLog> context)
{
    await inventory.AddStockCountAsync(context.Log.Sku, context.Log.Quantity); // double-adds on retry!
    return context.Compensated();
}

// [+] GOOD: opaque token reference + idempotent compensation keyed by ReservationId
slip.AddActivity("ChargeCard", chargeExecuteUri, new ChargeCardArgs(orderId, req.CardToken, req.Amount));
public async Task<CompensationResult> Compensate(CompensateContext<ReserveStockLog> context)
{
    await inventory.ReleaseIdempotentAsync(context.Log.ReservationId, context.CancellationToken);
    return context.Compensated();
}
```

## Checklist & Source Attribution

- [+] Make every `Execute` and `Compensate` method idempotent -- Courier guarantees at-least-once delivery.
- [+] Never place secrets, raw PANs, or large payloads in `RoutingSlipBuilder` arguments, logs, or variables.
- [+] Keep `TLog` minimal: store only the identifier needed to reverse the action.
- [+] Use `IExecuteActivity<TArgs>` for terminal or non-reversible steps (or steps that cannot be undone automatically).
- [+] Subscribe to `RoutingSlipCompensationFailed` alerts so stuck partial states trigger operator intervention.
- **Upstream basis**: `MassTransit/MassTransit` (`develop @ 42e2867`, Apache-2.0): `tests/MassTransit.Tests/Courier/RanToCompletion_Specs.cs`, `Fault_Specs.cs`, `Builder_Specs.cs`, `ActivityRedelivery_Specs.cs`. Verify exact pinned release license before upgrade.
