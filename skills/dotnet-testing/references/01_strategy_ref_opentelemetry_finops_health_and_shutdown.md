# OpenTelemetry, FinOps, Health Probes & Shutdown (.NET 8-10)

Reference distilled from.

## Best Practices (`[+]`)

- **Best Practice -- OpenTelemetry OTLP + `ParentBasedSampler` + TLS**: Vendor-neutral Apache-2.0 telemetry over `https://` / mTLS OTLP. Use `ParentBasedSampler(new TraceIdRatioBasedSampler(ratio))` (e.g., `0.1` configurable via `OTEL_SAMPLE_RATIO`) to cut APM ingest spend 80--95%. Set `RecordException = false` or scrub sensitive fields so secrets/PII never enter span tags.
- **Best Practice -- Separate `/healthz/live` vs. `/healthz/ready`**: Liveness (`Predicate = _ => false`) checks only that the event loop responds -- zero DB/Redis calls. Readiness (`tags.Contains("ready")`) checks critical dependencies with tight timeouts (e.g., 2s) and returns minimal status codes without leaking internal topology.
- **Best Practice -- Graceful Shutdown & Kestrel Draining**: Set `HostOptions.ShutdownTimeout` below Kubernetes `terminationGracePeriodSeconds` minus `preStop` sleep (e.g., `25s` shutdown, `5s` `preStop`, `35s` grace) so load balancers deregister cleanly and active HTTP/gRPC requests finish.
- **Best Practice -- `DATAS` Dynamic GC (`.NET 9/10` Default)**: Dynamically shrinks Server GC heaps back to real demand, cutting container RAM reservations. Default-on in `.NET 9/10`; opt in on `.NET 8` via `<GarbageCollectionAdaptationMode>1</GarbageCollectionAdaptationMode>`.

## Conditional Choices (`[ ]`)

| Option | Apply Only When | Do NOT Apply When |
| --- | --- | --- |
| Selective Compression `br`/`gzip` (Trade-Off) | Large uncompressed JSON/text responses containing zero reflected input + secrets (`CompressionLevel.Fastest`) | Secret/CSRF-bearing HTTPS responses (`BREACH`/`CRIME`), already-compressed blobs, or internal LAN needing kernel `sendfile` |
| Tail-Based Sampling in OTel Collector (Trade-Off) | Operating a collector gateway tier needing 100% error/slow + 1--5% healthy traces | Small single-service apps without a collector tier (head-based Best Practice is simpler) |

## Anti-Patterns (`[-]`)

- **Anti-Pattern -- `AlwaysOnSampler` in High-QPS Production**: Explodes ingest bills, saturates exporter queues, and widens PII exposure.
- **Anti-Pattern -- Plaintext `http://` OTLP or Token Tags**: Exposes traces/secrets in transit and permanently inside telemetry stores.
- **Anti-Pattern -- DB-Coupled Liveness Probe**: A brief DB failover triggers kubelet to restart every web pod simultaneously.
- **Anti-Pattern -- Global `EnableForHttps = true` (`BREACH`)**: Exposes secret lengths on dynamic HTTPS pages reflecting user input.
- **Anti-Pattern -- Hard-Kill Shutdown**: Causes visible `502`/`503` rollout spikes and orphaned background work.

## Minimal Snippets (.NET 8-10)

```csharp
var otlp = new Uri(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]
    ?? throw new InvalidOperationException("OTLP endpoint required."));
var ratio = builder.Configuration.GetValue("OTEL_SAMPLE_RATIO", 0.1);

builder.Services.AddOpenTelemetry()
    .WithTracing(t => t
        .SetSampler(new ParentBasedSampler(new TraceIdRatioBasedSampler(ratio)))
        .AddAspNetCoreInstrumentation(o => o.RecordException = false)
        .AddHttpClientInstrumentation()
        .AddOtlpExporter(o => o.Endpoint = otlp));
builder.Services.Configure<HostOptions>(o => o.ShutdownTimeout = TimeSpan.FromSeconds(25));
```
