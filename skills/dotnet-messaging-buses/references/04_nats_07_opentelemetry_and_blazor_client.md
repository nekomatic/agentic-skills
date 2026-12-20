# NATS .NET OpenTelemetry & Blazor WebAssembly Client

## Contents

- [When to Apply](#when-to-apply)
- [1. OpenTelemetry Tracing & Metrics via NATS.Client.OpenTelemetry](#1-opentelemetry-tracing--metrics-via-natsclientopentelemetry)
- [2. Manual Activity Enrichment in Subscribers](#2-manual-activity-enrichment-in-subscribers)
- [3. Blazor WebAssembly Client over WebSockets & Server Bridge](#3-blazor-webassembly-client-over-websockets--server-bridge)
- [4. Hardening Diff: Unfiltered Baggage & Browser Plaintext/Over-Privileged Keys](#4-hardening-diff-unfiltered-baggage--browser-plaintextover-privileged-keys)
- [Checklist & Source Attribution](#checklist--source-attribution)

## When to Apply

Use this reference when exporting distributed traces and metrics for `nats.net.v2` via OpenTelemetry (`NATS.Client.OpenTelemetry` / `NatsTelemetry.SourceName`), or connecting a Blazor WebAssembly browser client to NATS over WebSockets (`ws://` / `wss://`).

## 1. OpenTelemetry Tracing & Metrics via NATS.Client.OpenTelemetry

`AddNatsClientInstrumentation` registers `NatsTelemetry.SourceName` (`"NATS.Net"`) on both `TracerProviderBuilder` and `MeterProviderBuilder`, and lets you configure `NatsInstrumentationOptions` (`Filter`, `Enrich`, `SpanDestinationNameFormatter`, `PropagateBaggage`, `BaggageKeyFilter`).

```csharp
using NATS.Client.Core;
using NATS.Client.OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

builder.Services.AddOpenTelemetry()
    .WithTracing(tracing => tracing
        .AddAspNetCoreInstrumentation()
        .AddNatsClientInstrumentation(opts =>
        {
            opts.Filter = ctx => !ctx.Subject.StartsWith("_INBOX.", StringComparison.Ordinal);
            opts.SpanDestinationNameFormatter = subject =>
                subject.StartsWith("orders.", StringComparison.Ordinal) ? "orders.*" : subject;
            opts.PropagateBaggage = true;
            opts.BaggageKeyFilter = key => key is "tenant.id" or "correlation.id";
        })
        .AddOtlpExporter())
    .WithMetrics(metrics => metrics
        .AddAspNetCoreInstrumentation()
        .AddNatsClientInstrumentation()
        .AddOtlpExporter());
```

Because `NatsInstrumentationOptions.Default` is process-wide, configure it once at host startup rather than mutating it per request.

## 2. Manual Activity Enrichment in Subscribers

Inside a `SubscribeAsync` loop, call `msg.StartActivity(...)` to link your handler span directly to the propagated W3C `traceparent` header from the publisher.

```csharp
using System.Diagnostics;
using NATS.Client.Core;

await foreach (var msg in nats.SubscribeAsync<string>("greet.>", cancellationToken: ct))
{
    using var activity = msg.StartActivity("HandleGreeting");
    activity?.AddEvent(new ActivityEvent("GreetingReceived", tags: new()
    {
        ["messaging.nats.subject"] = msg.Subject,
    }));

    await msg.ReplyAsync($"Hello {msg.Data}", cancellationToken: ct);
}
```

## 3. Blazor WebAssembly Client over WebSockets & Server Bridge

Register `AddNats` from `NATS.Client.Hosting` in Blazor WebAssembly using a `wss://` WebSocket URL in production (and `ws://` only for local dev). Pair with an AOT/trimming-friendly `NatsJsonContextSerializerRegistry` for smaller WASM downloads.

```csharp
// BlazorWasm Client Program.cs
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using NATS.Client.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
var natsWsUrl = builder.HostEnvironment.IsDevelopment()
    ? "ws://localhost:4280"
    : "wss://nats-ws.example.com";

builder.Services.AddNats(configureOpts: opt => opt with
{
    Url = natsWsUrl,
    Name = "BlazorWasmClient",
    SerializerRegistry = new NatsJsonContextSerializerRegistry(ClientJsonContext.Default),
});

await builder.Build().RunAsync();

// Server-side IHostedService responding to browser requests
internal sealed class WeatherNatsResponder(INatsConnection nats) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var msg in nats.SubscribeAsync<object>("weather", cancellationToken: stoppingToken))
        {
            var payload = new[] { new WeatherDto(DateOnly.FromDateTime(DateTime.UtcNow), 21, "Clear") };
            await msg.ReplyAsync(payload, cancellationToken: stoppingToken);
        }
    }
}

public sealed record WeatherDto(DateOnly Date, int TemperatureC, string Summary);
```

## 4. Hardening Diff: Unfiltered Baggage & Browser Plaintext/Over-Privileged Keys

```csharp
// [-] BAD: propagates all baggage (PII/token leak risk) + unencrypted ws:// + admin creds in browser
opts.PropagateBaggage = true;
builder.Services.AddNats(o => o with
{
    Url = "ws://nats.prod.example.com:4280",
    AuthOpts = new NatsAuthOpts { Token = "SUPER_SECRET_ADMIN_TOKEN" },
});

// [+] GOOD: allowlisted baggage keys + wss:// + short-lived scoped user token fetched after auth
opts.PropagateBaggage = true;
opts.BaggageKeyFilter = key => key is "tenant.id";
builder.Services.AddNats(o => o with
{
    Url = "wss://nats-ws.example.com",
    AuthOpts = new NatsAuthOpts { AuthCredCallback = FetchScopedBrowserJwtAsync },
});
```

## Checklist & Source Attribution

- [+] Call `AddNatsClientInstrumentation` on both tracing and metrics builders (or add `NatsTelemetry.SourceName` directly).
- [+] Format high-cardinality subjects (`SpanDestinationNameFormatter`) so span names stay bounded.
- [+] Always set `BaggageKeyFilter` when enabling `PropagateBaggage = true`.
- [+] Always use `wss://` in Blazor WebAssembly production and restrict browser accounts to narrow subject allowlists.
- [+] Avoid logging raw `msg.Data` inside `ActivityEvent` tags if payloads may contain PII.
- **Upstream basis**: `nats-io/nats.net.v2` (`main @ 557f845`, Apache-2.0): `src/NATS.Client.OpenTelemetry/NatsInstrumentationExtensions.cs`, `src/NATS.Client.Core/NatsTelemetry.cs`, `NatsInstrumentationOptions.cs`, `examples/Example.OpenTelemetry/ServiceApp.cs`, `examples/BlazorWasm/Client/Program.cs`, `examples/BlazorWasm/Server/NatsServices/WeatherForecastService.cs`.
