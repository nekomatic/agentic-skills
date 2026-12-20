# 01. OpenTelemetry & FinOps Sampling (.NET 8--10)

## Decision Table

| Option | Apply When | Do NOT Apply When | Trade-Off |
| --- | --- | --- | --- |
| `ParentBasedSampler` + `TraceIdRatioBasedSampler` (Best Practice) | High-QPS production APIs, gRPC services, and workers exporting OTLP | Capturing 100% of error traces without a collector tier (pair with Trade-Off if needed) | Cuts ingest bills 80--95%; stateless per-pod config |
| Collector Tail-Based Sampling (Trade-Off) | Operating an OTel Collector gateway tier wanting 100% errors/slow + 1--5% healthy | Small single-service apps without a collector tier | Optimal diagnostic/cost ratio; requires trace-ID sticky routing |
| `AlwaysOnSampler` (Anti-Pattern) | Local dev / short-lived isolated repro | High-QPS production | Runaway APM bills, exporter queue backpressure, bloated PII surface |
| `DATAS` Dynamic Server GC (Best Practice) | All `.NET 8 / 9 / 10` containerized services (default in `.NET 9/10`) | Benchmarked ultra-low-latency hosts preferring fixed pre-warmed heaps | Reclaims idle heap RAM automatically; lowers cloud container cost |

## Core Setup: Cost-Aware TLS OTLP

- Always export over **HTTPS / mTLS OTLP** (or verified loopback/mTLS mesh sidecar) -- never plaintext `http://collector:4317` over shared networks.
- Drive `OTEL_SAMPLE_RATIO` from environment variables so ops can dial ingest down instantly during traffic spikes without rebuilding.
- Set `RecordException = false` (or redact strictly) so raw connection strings, headers, or tokens never enter span events.
- Own `ActivitySource` and `Meter` instances as DI singletons/static readonly fields; never construct them per request.

```csharp
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

var otlpUri = new Uri(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]
    ?? throw new InvalidOperationException("OTEL_EXPORTER_OTLP_ENDPOINT is required."));
var ratio = Math.Clamp(builder.Configuration.GetValue("OTEL_SAMPLE_RATIO", 0.1), 0.0, 1.0);

builder.Services.AddOpenTelemetry()
    .WithTracing(t => t
        .SetSampler(new ParentBasedSampler(new TraceIdRatioBasedSampler(ratio)))
        .AddAspNetCoreInstrumentation(o => o.RecordException = false)
        .AddHttpClientInstrumentation()
        .AddOtlpExporter(o => o.Endpoint = otlpUri))
    .WithMetrics(m => m
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        .AddOtlpExporter(o => o.Endpoint = otlpUri));
```

## `DATAS` Dynamic GC Tuning

`.NET 9` and `.NET 10` enable `DATAS` (`Dynamic Adaptation to Application Sizes`)
by default for Server GC. On `.NET 8`, opt in explicitly inside `.csproj`:

```xml
<PropertyGroup>
  <TargetFramework>net8.0</TargetFramework>
  <ServerGarbageCollection>true</ServerGarbageCollection>
  <GarbageCollectionAdaptationMode>1</GarbageCollectionAdaptationMode>
</PropertyGroup>
```

## Bad -> Good Diff: Sampler & Exporter Security

```diff
- .SetSampler(new AlwaysOnSampler())
- .AddOtlpExporter(o => o.Endpoint = new Uri("http://otel-collector:4317"))
+ .SetSampler(new ParentBasedSampler(new TraceIdRatioBasedSampler(sampleRatio)))
+ .AddOtlpExporter(o => o.Endpoint = httpsOtlpUri) // TLS/mTLS + scrubbed tags
```

## Runtime Traps & Verification Checklist

- **High-cardinality tag trap**: Never attach raw `userId`, full URL query strings, emails, or request IDs as **Metric** labels (explodes time-series cost); use bounded enum/route-template tags only.
- **Span secret trap**: Never copy `Authorization`, `Cookie`, `X-Api-Key`, or `dapr-api-token` into `Activity.SetTag(...)`.
- [ ] `ParentBasedSampler` ratio reads from env/config (zero hardcoded `AlwaysOnSampler` in prod).
- [ ] OTLP endpoint uses `https://` / mTLS; `RecordException = false` or verified scrubber active.
- [ ] `.NET 8` workloads opt into `DATAS`; `.NET 9/10` retain default-on `DATAS`.
