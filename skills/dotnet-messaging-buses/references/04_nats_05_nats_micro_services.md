# NATS Micro Services (`NATS.Client.Services`)

## Contents

- [When to Apply](#when-to-apply)
- [1. Hosting a NATS Micro Service with EndpointConcurrency](#1-hosting-a-nats-micro-service-with-endpointconcurrency)
- [2. Route Groups & Structured Error Replies](#2-route-groups--structured-error-replies)
- [3. Caller RequestAsync & Error Header Handling](#3-caller-requestasync--error-header-handling)
- [4. Hardening Diff: Stack Trace Leaks & Unbounded/Stalled Concurrency](#4-hardening-diff-stack-trace-leaks--unboundedstalled-concurrency)
- [Checklist & Source Attribution](#checklist--source-attribution)

## When to Apply

Use **NATS Micro** (`NATS.Client.Services`) to expose discoverable, load-balanced, stats-instrumented request/reply RPC endpoints over NATS without configuring HTTP ingress or sidecars. NATS Micro automatically registers `$SRV.PING`, `$SRV.INFO`, and `$SRV.STATS` monitoring subjects for your service.

## 1. Hosting a NATS Micro Service with EndpointConcurrency

Configure `NatsSvcConfig` (including `EndpointConcurrency`, verified in `nats.net.v2` `main @ 557f845`) inside a `BackgroundService`. Default concurrency is `1` (sequential per endpoint); raise it explicitly for IO-bound handlers that are fully thread-safe.

```csharp
using NATS.Client.Core;
using NATS.Client.Services;

internal sealed class PricingMicroService(
    INatsConnection nats,
    IPricingEngine engine,
    ILogger<PricingMicroService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var svc = new NatsSvcContext(nats);
        var config = new NatsSvcConfig("pricing", "1.0.0")
        {
            Description = "Computes SKU pricing and discounts",
            QueueGroup = "pricing-workers",
            EndpointConcurrency = 8, // must be >= 1; default is 1
        };

        await using var server = await svc.AddServiceAsync(config, stoppingToken);

        await server.AddEndpointAsync<QuoteRequest>(
            name: "quote",
            handler: async msg =>
            {
                if (msg.Exception is not null)
                {
                    await msg.ReplyErrorAsync(400, "Invalid request payload", cancellationToken: stoppingToken);
                    return;
                }

                if (msg.Data is null || msg.Data.Quantity <= 0)
                {
                    throw new NatsSvcEndpointException(422, "Quantity must be positive");
                }

                var total = await engine.CalculateAsync(msg.Data.Sku, msg.Data.Quantity, stoppingToken);
                await msg.ReplyAsync(new QuoteResponse(msg.Data.Sku, total), cancellationToken: stoppingToken);
            },
            cancellationToken: stoppingToken);

        logger.LogInformation("NATS Micro service 'pricing' started with concurrency {C}", config.EndpointConcurrency);
        await Task.Delay(Timeout.Infinite, stoppingToken);
    }
}

public sealed record QuoteRequest(string Sku, int Quantity);
public sealed record QuoteResponse(string Sku, decimal Total);
```

## 2. Route Groups & Structured Error Replies

Use `AddGroupAsync` to nest subjects under versioned prefixes (for example `v2.quote`). Prefer `ReplyErrorAsync(code, description)` + `return;` or throwing `NatsSvcEndpointException(code, description)` over raw unhandled exceptions.

```csharp
var v2 = await server.AddGroupAsync("v2", cancellationToken: stoppingToken);

await v2.AddEndpointAsync<QuoteRequest>(
    name: "quote",
    handler: async msg =>
    {
        if (msg.Exception is not null)
        {
            await msg.ReplyErrorAsync(400, "Malformed payload", cancellationToken: stoppingToken);
            return;
        }

        if (msg.Data is null)
        {
            await msg.ReplyErrorAsync(400, "Missing body", cancellationToken: stoppingToken);
            return;
        }

        var price = await engine.CalculateV2Async(msg.Data.Sku, msg.Data.Quantity, stoppingToken);
        await msg.ReplyAsync(new QuoteResponse(msg.Data.Sku, price), cancellationToken: stoppingToken);
    },
    cancellationToken: stoppingToken);
```

## 3. Caller RequestAsync & Error Header Handling

Callers use standard `INatsConnection.RequestAsync<TReq, TRes>` with explicit timeouts (`NatsSubOpts` / `CancellationToken`) and inspect `Nats-Service-Error-Code` headers on failure.

```csharp
using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, timeout.Token);

var reply = await nats.RequestAsync<QuoteRequest, QuoteResponse>(
    subject: "v2.quote",
    data: new QuoteRequest("SKU-42", 3),
    cancellationToken: linked.Token);

if (reply.Headers?.TryGetValue("Nats-Service-Error-Code", out var code) == true)
{
    var desc = reply.Headers["Nats-Service-Error"].ToString();
    throw new InvalidOperationException($"Pricing service error {code}: {desc}");
}
```

## 4. Hardening Diff: Stack Trace Leaks & Unbounded/Stalled Concurrency

```csharp
// [-] BAD: leaks full exception stack trace to remote callers and forgets return after ReplyErrorAsync
if (m.Exception is { } e)
{
    await m.ReplyErrorAsync(999, e.GetBaseException().Message, Encoding.UTF8.GetBytes(e.ToString()));
    // falls through into handler body!
}

// [+] GOOD: safe error description without stack trace + early return
if (m.Exception is not null)
{
    logger.LogWarning(m.Exception, "Deserialization error on {Subject}", m.Subject);
    await m.ReplyErrorAsync(400, "Invalid request payload", cancellationToken: stoppingToken);
    return;
}
```

## Checklist & Source Attribution

- [+] Always `return;` immediately after `await msg.ReplyErrorAsync(...)` inside an endpoint handler.
- [+] Never send `e.ToString` or internal stack traces in `ReplyErrorAsync` payloads over shared message buses.
- [+] Set `EndpointConcurrency` explicitly (`>= 1`) when handlers perform awaited IO; keep `1` if handler state is non-thread-safe.
- [+] Dispose the `INatsSvcServer` via `await using` so endpoints drain cleanly on host shutdown.
- [+] Version endpoints cleanly with `AddGroupAsync("v1")` / `AddGroupAsync("v2")`.
- **Upstream basis**: `nats-io/nats.net.v2` (`main @ 557f845`, Apache-2.0): `examples/Example.Services/Program.cs`, `src/NATS.Client.Services/NatsSvcConfig.cs`, `NatsSvcContext.cs`, `NatsSvcEndPoint.cs`.
