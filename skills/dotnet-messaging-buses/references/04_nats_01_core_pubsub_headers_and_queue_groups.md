# NATS Core Pub/Sub, Headers & Queue Groups

## Contents

- [When to Apply](#when-to-apply)
- [1. DI Registration & Publishing with NatsHeaders](#1-di-registration--publishing-with-natsheaders)
- [2. Load-Balanced Queue Group Subscriber](#2-load-balanced-queue-group-subscriber)
- [3. Zero-Allocation Raw Binary Subscribe with NatsMemoryOwner](#3-zero-allocation-raw-binary-subscribe-with-natsmemoryowner)
- [4. Hardening Diff: Task.Delay Race & Leaked NatsMemoryOwner](#4-hardening-diff-taskdelay-race--leaked-natsmemoryowner)
- [Checklist & Source Attribution](#checklist--source-attribution)

## When to Apply

Use **Core NATS** (`NATS.Client.Core`) for low-latency, ephemeral at-most-once fan-out, request/reply RPC, or load-balanced worker pools where losing a message during a brief disconnect or consumer restart is acceptable. For durable delivery, jump to `references/02-jetstream-durable-pull-consumers.md`.

## 1. DI Registration & Publishing with NatsHeaders

Register a singleton `INatsConnection` via `AddNatsClient` (`NATS.Extensions.Microsoft.DependencyInjection`, non-AOT JSON convenience) or `AddNats` (`NATS.Client.Hosting`, AOT-safe). Attach routing/correlation metadata with `NatsHeaders`.

```csharp
using NATS.Client.Core;
using NATS.Extensions.Microsoft.DependencyInjection;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddNatsClient(nats => nats
    .ConfigureOptions(opts => opts with
    {
        Url = builder.Configuration["Nats:Url"] ?? "nats://localhost:4222",
        Name = "orders-api",
    }));

var app = builder.Build();

app.MapPost("/events/order-viewed", async (OrderViewed evt, INatsConnection nats, CancellationToken ct) =>
{
    var headers = new NatsHeaders
    {
        ["X-Tenant-Id"] = evt.TenantId,
        ["X-Correlation-Id"] = Guid.NewGuid().ToString("N"),
    };

    await nats.PublishAsync(
        subject: $"orders.viewed.{evt.TenantId}",
        data: evt,
        headers: headers,
        cancellationToken: ct);

    return Results.Accepted();
});

app.Run();

public sealed record OrderViewed(string TenantId, string OrderId);
```

## 2. Load-Balanced Queue Group Subscriber

Pass `queueGroup` to `SubscribeAsync<T>` so multiple replicas running the same service share incoming messages instead of each replica processing every copy.

```csharp
using NATS.Client.Core;

internal sealed class OrderViewedWorker(
    INatsConnection nats,
    ILogger<OrderViewedWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var msg in nats.SubscribeAsync<OrderViewed>(
            subject: "orders.viewed.*",
            queueGroup: "order-analytics-workers",
            cancellationToken: stoppingToken))
        {
            var tenant = msg.Headers?["X-Tenant-Id"].ToString();
            logger.LogInformation(
                "Subject={Subject} Tenant={Tenant} Order={OrderId}",
                msg.Subject,
                tenant,
                msg.Data?.OrderId);
        }
    }
}
```

## 3. Zero-Allocation Raw Binary Subscribe with NatsMemoryOwner

Subscribe to `NatsMemoryOwner<byte>` when forwarding opaque frames, Protobuf payloads, or custom binary headers without intermediate `byte[]` copies. Always wrap `msg.Data` in `using` to return rented memory to the pool.

```csharp
using NATS.Client.Core;

public static async Task PumpRawFramesAsync(
    INatsConnection nats,
    Func<ReadOnlyMemory<byte>, CancellationToken, ValueTask> sink,
    CancellationToken ct)
{
    await foreach (var msg in nats.SubscribeAsync<NatsMemoryOwner<byte>>(
        subject: "telemetry.raw.>",
        cancellationToken: ct))
    {
        using var owner = msg.Data;
        if (owner.Length > 0)
        {
            await sink(owner.Memory, ct);
        }
    }
}
```

## 4. Hardening Diff: Task.Delay Race & Leaked NatsMemoryOwner

```csharp
// [-] BAD: flaky sleep waiting for sub + leaks pooled memory buffer + creates connection per call
await using var nats = new NatsConnection();
var sub = nats.SubscribeAsync<NatsMemoryOwner<byte>>("jobs.>");
await Task.Delay(1000);
await nats.PublishAsync("jobs.one", new byte[] { 1, 2, 3 });
await foreach (var msg in sub)
{
    Process(msg.Data.Memory); // never disposed -> memory pool leak!
}

// [+] GOOD: singleton connection, PingAsync flush before publish, deterministic using disposal
await foreach (var msg in nats.SubscribeAsync<NatsMemoryOwner<byte>>("jobs.>", cancellationToken: ct))
{
    using (msg.Data)
    {
        Process(msg.Data.Memory);
    }
}
```

In tests or request-reply setup, call `await nats.PingAsync(ct)` after starting the subscription task to flush the `SUB` command to the server before publishing.

## Checklist & Source Attribution

- [+] Share a singleton `INatsConnection` across the host lifetime.
- [+] Use `queueGroup` whenever horizontally scaling Core subscribers for work-queue semantics.
- [+] Wrap every `NatsMemoryOwner<byte>` in `using` inside the `await foreach` loop body.
- [+] Do not store critical financial or state-mutation events solely on Core NATS; use JetStream.
- [+] Use `await nats.PingAsync(ct)` instead of `Task.Delay` to confirm subscription registration.
- **Upstream basis**: `nats-io/nats.net.v2` (`main @ 557f845`, Apache-2.0): `examples/Example.Core.PublishHeaders/Program.cs`, `examples/Example.Core.SubscribeQueueGroup/Program.cs`, `examples/Example.Core.SubscribeRaw/Program.cs`, `src/NATS.Extensions.Microsoft.DependencyInjection/NatsHostingExtensions.cs`.
