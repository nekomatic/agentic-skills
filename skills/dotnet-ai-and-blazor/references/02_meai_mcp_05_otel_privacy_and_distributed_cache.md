# 05. OTel Privacy (`EnableSensitiveData = false`) & Tenant-Scoped Cache

## Contents

- [1. Zero-PII OpenTelemetry Configuration](#1-zero-pii-opentelemetry-configuration)
- [2. Multi-Node `UseDistributedCache` & Tenant Isolation](#2-multi-node-usedistributedcache--tenant-isolation)
- [3. Explicit Telemetry Subscriptions (No Wildcards)](#3-explicit-telemetry-subscriptions-no-wildcards)
- [4. Checklist](#4-checklist)

Upstream provenance: `dotnet/ai-samples` (`main @ b4933e6`, MIT) `OpenTelemetry.cs` (L10--L21), `Caching.cs` (L11--L26);,.

## 1. Zero-PII OpenTelemetry Configuration

In `dotnet/ai-samples/OpenTelemetry.cs`, the sample sets **`EnableSensitiveData = true`**, uses a random `Guid.NewGuid` `ActivitySource` name, and never disposes the provider. In production, **never** export raw prompts, user documents, tool args, or completions into trace backends!

```csharp
using Microsoft.Extensions.AI;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

internal static class AiTelemetrySetup
{
    internal const string SourceName = "Contoso.AI.Pipeline";

    internal static void Configure(IServiceCollection services)
    {
        services.AddOpenTelemetry()
            .WithTracing(tracing => tracing
                .AddSource(SourceName) // Fixed constant name -- never Guid.NewGuid() or "*"!
                .AddHttpClientInstrumentation()
                .AddOtlpExporter())
            .WithMetrics(metrics => metrics
                .AddMeter(SourceName)
                .AddOtlpExporter());
    }

    internal static ChatClientBuilder AddSafeTelemetry(this ChatClientBuilder builder) =>
        builder.UseOpenTelemetry(sourceName: SourceName, configure: static o =>
        {
            o.EnableSensitiveData = false;
        });
}
```

## 2. Multi-Node `UseDistributedCache` & Tenant Isolation

`UseDistributedCache` cuts latency and LLM token spend for deterministic prompts (`temperature = 0`). In multi-node deployments:

- Back `IDistributedCache` with TLS+ACL Redis (never process-local memory if expecting shared hits across replicas).
- **Prefix or partition cache keys by `tenantId` + user permission scope** so tenant B can never receive tenant A's cached answer.
- Bypass caching for non-deterministic or time-sensitive tool queries.

## 3. Explicit Telemetry Subscriptions (No Wildcards)

- Subscribe strictly to explicit source/meter names (`SourceName`, `Microsoft.AspNetCore.Hosting`, etc.).
- Avoid `.AddSource("*")` and `.AddMeter("*")`, which explode collector cardinality and FinOps storage bills.

## 4. Checklist

- `[+]` Keep `EnableSensitiveData = false` in production OTel config (even in staging if processing real data).
- `[+]` Use a constant `ActivitySource` / `Meter` name registered through DI-managed `AddOpenTelemetry`.
- `[+]` Isolate distributed AI caches by tenant and authorization scope with explicit TTLs.
- `[-]` Never ship `Guid.NewGuid` source names, `AddSource("*")`, or unredacted prompt logs.
