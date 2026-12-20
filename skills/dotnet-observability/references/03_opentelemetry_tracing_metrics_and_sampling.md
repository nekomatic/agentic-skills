# 03. OpenTelemetry Tracing, Metrics, and FinOps Sampling

Use OpenTelemetry `.NET` for vendor-neutral distributed traces, metrics, and
correlated logs exported over OTLP. Control ingestion cost and memory usage
through head/tail sampling, strict metric tag allowlists, and bounded batch
export queues.

## Contents

- [1. Singleton `ActivitySource` and `Meter` Holder](#1-singleton-activitysource-and-meter-holder)
- [2. ASP.NET Core and gRPC Registration](#2-aspnet-core-and-grpc-registration)
- [3. FinOps Head Sampling vs Collector Tail Sampling](#3-finops-head-sampling-vs-collector-tail-sampling)
- [4. Metric Views and Tag Cardinality Caps](#4-metric-views-and-tag-cardinality-caps)
- [5. TLS OTLP Exporter with Bounded Batching](#5-tls-otlp-exporter-with-bounded-batching)
- [Checklist](#checklist)

## 1. Singleton `ActivitySource` and `Meter` Holder

Construct `ActivitySource` and `Meter` once as DI singletons (or `static readonly`
fields) and dispose them on host shutdown. Never create them per request.

```csharp
using System.Diagnostics;
using System.Diagnostics.Metrics;

internal sealed class OrderTelemetry : IDisposable
{
    public const string ServiceName = "Orders.Api";
    public const string SourceName = "Orders.Api.Domain";
    public const string MeterName = "Orders.Api.Metrics";

    public ActivitySource ActivitySource { get; } = new(SourceName, "1.0.0");
    public Meter Meter { get; } = new(MeterName, "1.0.0");
    public Counter<long> OrdersCreated { get; }

    public OrderTelemetry()
    {
        OrdersCreated = Meter.CreateCounter<long>(
            name: "orders.created",
            unit: "{order}",
            description: "Total orders persisted.");
    }

    public void Dispose()
    {
        ActivitySource.Dispose();
        Meter.Dispose();
    }
}
```

## 2. ASP.NET Core and gRPC Registration

Exclude health probes from tracing so kubelet polling does not pollute traces
or inflate bills. Keep `RecordException = false` unless exceptions are strictly
scrubbed of connection strings, tokens, and PII.

```csharp
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

builder.Services.AddSingleton<OrderTelemetry>();
builder.Services.AddOpenTelemetry()
    .ConfigureResource(r => r.AddService(OrderTelemetry.ServiceName, serviceVersion: "1.0.0"))
    .WithTracing(tracing => tracing
        .AddSource(OrderTelemetry.SourceName)
        .AddAspNetCoreInstrumentation(o =>
        {
            o.RecordException = false;
            o.Filter = ctx =>
                !ctx.Request.Path.StartsWithSegments("/healthz")
                && !ctx.Request.Path.StartsWithSegments("/grpc.health.v1.Health");
        })
        .AddHttpClientInstrumentation(o => o.RecordException = false)
        .AddGrpcClientInstrumentation())
    .WithMetrics(metrics => metrics
        .AddMeter(OrderTelemetry.MeterName)
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        .AddRuntimeInstrumentation());
```

Guard custom span enrichment so unsampled spans allocate nothing:

```csharp
using var activity = telemetry.ActivitySource.StartActivity("order.create");
if (activity?.IsAllDataRequested is true)
{
    activity.SetTag("app.region", region); // bounded value only
}
```

## 3. FinOps Head Sampling vs Collector Tail Sampling

| Strategy | Apply When | Cost & Signal Profile |
| --- | --- | --- |
| `ParentBasedSampler(TraceIdRatioBasedSampler(ratio))` (Best Practice) | High-QPS production APIs without a collector gateway | Stateless, cuts ingest 80--95%, preserves distributed lineage |
| Collector tail-based sampling (Trade-Off) | Operating an OTel Collector gateway tier | Keeps 100% errors/slow + 1--5% healthy; needs trace-ID sticky routing |
| `AlwaysOnSampler` (Anti-Pattern in prod) | Local development or short-lived repros only | Runaway APM spend, queue backpressure, larger PII exposure |

Read the ratio from configuration (`OTEL_SAMPLE_RATIO`) so operations can dial
down volume during traffic spikes without redeploying:

```csharp
var ratio = Math.Clamp(builder.Configuration.GetValue("OTEL_SAMPLE_RATIO", 0.10), 0.0, 1.0);
tracing.SetSampler(new ParentBasedSampler(new TraceIdRatioBasedSampler(ratio)));
```

## 4. Metric Views and Tag Cardinality Caps

Never emit `user_id`, `order_id`, `trace_id`, emails, or raw URL query strings
as metric tags. Each unique combination creates a separate time series in your
metrics backend. Use `AddView` to allowlist bounded tag keys and align histogram
buckets with your SLOs:

```csharp
metrics
    .AddView(
        instrumentName: "http.server.request.duration",
        new ExplicitBucketHistogramConfiguration
        {
            Boundaries = [0.005, 0.01, 0.025, 0.05, 0.1, 0.25, 0.5, 1.0, 2.5, 5.0]
        })
    .AddView(
        instrumentName: "orders.created",
        new MetricStreamConfiguration
        {
            TagKeys = ["region", "tier"]
        })
    .AddView(
        instrumentName: "experimental.debug.*",
        MetricStreamConfiguration.Drop);
```

## 5. TLS OTLP Exporter with Bounded Batching

Always target `https://` (or verified mTLS/loopback sidecar) and cap queue size
and timeouts so a stalled collector cannot exhaust process memory:

```csharp
using OpenTelemetry;
using OpenTelemetry.Exporter;

var otlpUri = new Uri(
    builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]
    ?? throw new InvalidOperationException("OTEL_EXPORTER_OTLP_ENDPOINT is required."));

tracing.AddOtlpExporter(o =>
{
    o.Endpoint = otlpUri;
    o.Protocol = OtlpExportProtocol.Grpc;
    o.TimeoutMilliseconds = 5_000;
    o.ExportProcessorType = ExportProcessorType.Batch;
    o.BatchExportProcessorOptions = new BatchExportProcessorOptions<Activity>
    {
        MaxQueueSize = 2_048,
        MaxExportBatchSize = 512,
        ScheduledDelayMilliseconds = 5_000,
        ExporterTimeoutMilliseconds = 5_000
    };
});
```

## Checklist

- [+] Register `ActivitySource` and `Meter` as singletons; dispose on shutdown.
- [+] Exclude `/healthz` and `/grpc.health.v1.Health` from request tracing.
- [+] Use `ParentBasedSampler(new TraceIdRatioBasedSampler(ratio))` in production.
- [+] Enforce tag allowlists via `AddView`; zero unbounded IDs on metric labels.
- [+] Use TLS/mTLS OTLP endpoints and bounded `BatchExportProcessorOptions`.
- [-] Never use `SimpleExportProcessor` on production hot paths.
