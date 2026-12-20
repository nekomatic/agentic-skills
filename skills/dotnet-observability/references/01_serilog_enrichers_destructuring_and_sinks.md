# 01. Serilog Enrichers, Destructuring, and Sinks

Use enrichers to attach low-risk contextual correlation fields, destructuring
policies to prevent PII from reaching any sink, and async/batched wrappers to
keep I/O latency off request threads.

## Contents

- [1. Scoped Enrichment with `LogContext`](#1-scoped-enrichment-with-logcontext)
- [2. Custom `ILogEventEnricher`](#2-custom-ilogeventenricher)
- [3. PII Redaction via `IDestructuringPolicy`](#3-pii-redaction-via-idestructuringpolicy)
- [4. `Destructure.ByTransforming` and Depth Limits](#4-destructurebytransforming-and-depth-limits)
- [5. Sinks: Async Wrapping, `WriteTo` vs `AuditTo`, and OTLP](#5-sinks-async-wrapping-writeto-vs-auditto-and-otlp)
- [Checklist](#checklist)

## 1. Scoped Enrichment with `LogContext`

`LogContext` uses `AsyncLocal` under the hood, so pushed properties flow across
`await` boundaries inside a logical operation and unwind on `Dispose()`.
Enable `.Enrich.FromLogContext()` in the logger configuration or pushed
properties are silently ignored.

```csharp
using Serilog;
using Serilog.Context;

using (LogContext.PushProperty("CorrelationId", correlationId))
using (LogContext.PushProperty("TenantId", tenantId))
{
    logger.Information("Dispatching invoice batch");
}
```

> Do not push huge collections or mutable objects into `LogContext`. Push only
> small scalar strings/GUIDs needed for correlation.

## 2. Custom `ILogEventEnricher`

Implement `ILogEventEnricher` when you need deterministic, zero-surprise fields
derived from ambient state (for example W3C `Activity.Current` trace/span IDs or
deployment ring). Use `AddPropertyIfAbsent` so explicit event properties win.

```csharp
using System.Diagnostics;
using Serilog.Core;
using Serilog.Events;

internal sealed class TraceCorrelationEnricher : ILogEventEnricher
{
    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        var activity = Activity.Current;
        if (activity is null)
        {
            return;
        }

        logEvent.AddPropertyIfAbsent(
            propertyFactory.CreateProperty("TraceId", activity.TraceId.ToString()));
        logEvent.AddPropertyIfAbsent(
            propertyFactory.CreateProperty("SpanId", activity.SpanId.ToString()));
    }
}
```

## 3. PII Redaction via `IDestructuringPolicy`

When a caller logs `{@Customer}` or `{@Payment}`, Serilog runs registered
`IDestructuringPolicy` implementations before reflection-based property walks.
An allowlist policy guarantees newly added sensitive properties on a record are
**never** emitted accidentally.

```csharp
using System.Diagnostics.CodeAnalysis;
using Serilog.Core;
using Serilog.Events;

internal sealed record CustomerPayload(string CustomerCode, string Email, string TaxId);

internal sealed class CustomerRedactionPolicy : IDestructuringPolicy
{
    public bool TryDestructure(
        object value,
        ILogEventPropertyValueFactory propertyValueFactory,
        [NotNullWhen(true)] out LogEventPropertyValue? result)
    {
        if (value is not CustomerPayload payload)
        {
            result = null;
            return false;
        }

        // Allowlist non-sensitive fields; explicitly mask PII.
        result = new StructureValue(
        [
            new LogEventProperty("CustomerCode", new ScalarValue(payload.CustomerCode)),
            new LogEventProperty("Email", new ScalarValue("[REDACTED]")),
            new LogEventProperty("TaxId", new ScalarValue("[REDACTED]"))
        ]);
        return true;
    }
}
```

Register the policy globally:

```csharp
loggerConfig
    .Destructure.With<CustomerRedactionPolicy>()
    .Destructure.ToMaximumDepth(4)
    .Destructure.ToMaximumStringLength(1024)
    .Destructure.ToMaximumCollectionCount(20);
```

## 4. `Destructure.ByTransforming` and Depth Limits

For simple projections where you do not need recursion or custom `StructureValue`
handling, `Destructure.ByTransforming<T>` offers a concise allowlist:

```csharp
loggerConfig.Destructure.ByTransforming<CustomerPayload>(
    static c => new { c.CustomerCode, Email = "[REDACTED]" });
```

Always cap `ToMaximumDepth`, `ToMaximumStringLength`, and
`ToMaximumCollectionCount`. Unbounded `{@Object}` calls on circular or huge
DTOs can spike CPU, allocate megabytes, or crash sinks.

## 5. Sinks: Async Wrapping, `WriteTo` vs `AuditTo`, and OTLP

| Mechanism | Failure Behavior | Hot-Path Overhead | Use Case |
| --- | --- | --- | --- |
| `WriteTo` | Swallows sink exceptions (reports to `SelfLog`) | Low (especially with `Async`) | Operational telemetry, console, rolling file |
| `WriteTo.Async(...)` | Bounded ring buffer (can drop when full) | Very low (background thread) | File, database, remote HTTP/Seq sinks |
| `AuditTo` | **Propagates exceptions** synchronously to caller | High (blocking) | Mandatory compliance/financial audit records only |
| `WriteTo.OpenTelemetry(...)` | Batched OTLP gRPC/HTTP export | Low | Unified collector pipelines |

- Enable `Serilog.Debugging.SelfLog.Enable(Console.Error.WriteLine)` during
  staging diagnostics so swallowed `WriteTo` errors become visible.
- Set `blockWhenFull: false` on `WriteTo.Async` for high-throughput web APIs so
  a stalled disk or collector never freezes Kestrel threads; monitor dropped
  counts via `Async` sink buffer metrics or `SelfLog`.
- For `WriteTo.OpenTelemetry`, target `https://` / mTLS collector endpoints and
  never attach secrets in `headers` committed to source control.
- For rolling files, always configure `rollingInterval`, `fileSizeLimitBytes`,
  `rollOnFileSizeLimit: true`, and `retainedFileCountLimit` to prevent disk fill.

## Checklist

- [+] Call `.Enrich.FromLogContext()` whenever using `LogContext.PushProperty`.
- [+] Use allowlist `IDestructuringPolicy` or `ByTransforming<T>` for PII types.
- [+] Cap destructuring depth, string length, and collection count.
- [+] Wrap file/database/network sinks with `WriteTo.Async` and bounded file retention.
- [-] Never use `AuditTo` for high-volume operational logs or swallow startup errors.
