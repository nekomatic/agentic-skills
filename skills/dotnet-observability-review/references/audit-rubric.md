# .NET Observability Audit Rubric (.NET 8--10)

Reference rubric for Pass 1 defect detection and Pass 2 verification across
logging, redaction, OpenTelemetry, FinOps, health probes, and benchmarks.

## Contents

- [1. Logging Pipelines (Serilog, NLog, MEL)](#1-logging-pipelines-serilog-nlog-mel)
- [2. Redaction, Secrets, and Privacy](#2-redaction-secrets-and-privacy)
- [3. OpenTelemetry, FinOps, and Cardinality](#3-opentelemetry-finops-and-cardinality)
- [4. Health Probes, Shutdown, `DATAS`, and `BREACH`](#4-health-probes-shutdown-datas-and-breach)
- [5. Benchmarks and Diagnostic Artifacts](#5-benchmarks-and-diagnostic-artifacts)
- [6. Pass 2 False-Positive Filter Checklist](#6-pass-2-false-positive-filter-checklist)
- [7. Minimal Remediation Diffs](#7-minimal-remediation-diffs)

## 1. Logging Pipelines (Serilog, NLog, MEL)

| Rule | Severity | Trigger Pattern | Verified Fix |
| --- | --- | --- | --- |
| `OBS-LOG-01` | `CONCERNS` | String interpolation `LogInformation($"...")` or concatenation | Structured template or `[LoggerMessage]` partial method |
| `OBS-LOG-02` | `CONCERNS` | Missing `CreateBootstrapLogger()` or missing `CloseAndFlushAsync()` / `LogManager.Shutdown()` | Two-stage bootstrap + `finally` flush |
| `OBS-LOG-03` | `CONCERNS` | Sync `File`/`Database`/`Network` sink without `WriteTo.Async` / `AsyncWrapper` | Wrap I/O sink asynchronously with bounded queue |
| `OBS-LOG-04` | `CONCERNS` | NLog `MappedDiagnosticsContext` (`MDC`) in async flow or uncapped file target | Switch to `MDLC`; set `archiveAboveSize` and `maxArchiveFiles` |
| `OBS-LOG-05` | `CONCERNS` | `UseSerilogRequestLogging` with `IncludeQueryInRequestPath = true` or missing `/healthz` filter | Keep query strings out; downgrade probes to `Verbose` |
| `OBS-LOG-06` | `CONCERNS` | `LogContext.PushProperty` without `.Enrich.FromLogContext()` | Enable `.Enrich.FromLogContext()` |
| `OBS-LOG-07` | `CONCERNS` | High-volume operational path using Serilog `AuditTo` | Reserve `AuditTo` strictly for mandatory compliance records |

## 2. Redaction, Secrets, and Privacy

| Rule | Severity | Trigger Pattern | Verified Fix |
| --- | --- | --- | --- |
| `OBS-SEC-01` | `BLOCK` | Plaintext `http://` OTLP endpoint over untrusted network | Require `https://` TLS/mTLS (or confirm loopback/mesh sidecar) |
| `OBS-SEC-02` | `BLOCK` | Logging/tagging `Authorization`, `Cookie`, `Set-Cookie`, `X-Api-Key`, passwords, tokens, or raw HTTP/broker bodies | Strip or classify as `Sensitive`; tag metadata (`body.size`, `message.id`) only |
| `OBS-SEC-03` | `BLOCK` | Hardcoded `HmacRedactorOptions.Key` or collector bearer token in YAML/JSON | Load from secret store; validate `>= 44` Base64 chars for HMAC |
| `OBS-SEC-04` | `CONCERNS` | Substring redaction (`Contains("<secret>")`) or missing `ErasingRedactor` fallback | Configure `AddRedaction` + `EnableRedaction()` or Serilog `IDestructuringPolicy` |
| `OBS-SEC-05` | `CONCERNS` | Unbounded `{@Entity}` destructuring or `RecordException = true` without scrubbing | Allowlist DTO fields; cap depth/string/collection limits; keep `RecordException = false` |
| `OBS-SEC-06` | `CONCERNS` | `AddExtendedHttpClientLogging` with `LogBody = true` globally in production | Set `LogBody = false` and classify sensitive headers |

## 3. OpenTelemetry, FinOps, and Cardinality

| Rule | Severity | Trigger Pattern | Verified Fix |
| --- | --- | --- | --- |
| `OBS-OTEL-01` | `CONCERNS` | `AlwaysOnSampler` outside `IsDevelopment()` in high-QPS production | `ParentBasedSampler(new TraceIdRatioBasedSampler(ratio))` or collector tail sampling |
| `OBS-OTEL-02` | `CONCERNS` | Unbounded metric tags (`user_id`, `order_id`, `trace_id`, email, full URL) | Restrict via `AddView(..., TagKeys = [...])` to bounded enums/regions |
| `OBS-OTEL-03` | `CONCERNS` | `new ActivitySource(...)` or `new Meter(...)` created per request | Register as `static readonly` or DI singleton implementing `IDisposable` |
| `OBS-OTEL-04` | `CONCERNS` | `SimpleExportProcessor` in production or unbounded OTLP batch queue | `ExportProcessorType.Batch` with explicit `MaxQueueSize` and timeout |
| `OBS-OTEL-05` | `CONCERNS` | `IncludeFormattedMessage = true` on high-volume OTLP-only log pipelines | Set `false` when structured attributes carry all fields |
| `OBS-OTEL-06` | `CONCERNS` | Consumer sets `Baggage.Current` without restoring previous value in `finally` | Save and restore `Baggage.Current` in `finally`; cap extracted header length |
| `OBS-OTEL-07` | `BLOCK` | `MapPrometheusScrapingEndpoint()` exposed anonymously on public edge | Bind internal management port + network policy |

## 4. Health Probes, Shutdown, `DATAS`, and `BREACH`

| Rule | Severity | Trigger Pattern | Verified Fix |
| --- | --- | --- | --- |
| `OBS-OPS-01` | `BLOCK` | Database, Redis, or broker check wired to K8s `livenessProbe` | Split `/healthz/live` (`Predicate = _ => false`) and `/healthz/ready` (`tags.Contains("ready")`) |
| `OBS-OPS-02` | `BLOCK` | Health response leaking connection strings, stack traces, or internal hostnames | Return minimal generic failure status text |
| `OBS-OPS-03` | `CONCERNS` | Readiness `IHealthCheck` missing timeout or ignoring `CancellationToken` | Link CTS with 1--3s timeout and forward token |
| `OBS-OPS-04` | `CONCERNS` | Missing `preStop` sleep or `HostOptions.ShutdownTimeout` mismatch | Ensure `terminationGracePeriodSeconds >= preStop + ShutdownTimeout + 5s` |
| `OBS-OPS-05` | `BLOCK` | Global `ResponseCompressionOptions.EnableForHttps = true` on secret/CSRF pages | Keep `EnableForHttps = false` default against `BREACH`/`CRIME` |
| `OBS-OPS-06` | `INFO` | `.NET 8` container missing `GarbageCollectionAdaptationMode=1` (`DATAS`) | Enable `DATAS` opt-in (default on `.NET 9/10`) |

## 5. Benchmarks and Diagnostic Artifacts

| Rule | Severity | Trigger Pattern | Verified Fix |
| --- | --- | --- | --- |
| `OBS-PERF-01` | `CONCERNS` | Benchmark method discards pure return value (DCE) or uses hardcoded constants | Return result or pass to `Consumer.Consume`; seed inputs in `[GlobalSetup]` |
| `OBS-PERF-02` | `CONCERNS` | Perf claim from Debug `Stopwatch`, `Job.ShortRun`, or overlapping error bars | Run `-c Release`, `SimpleJob`, require disjoint confidence intervals |
| `OBS-PERF-03` | `CONCERNS` | Comparing timing with `[EventPipeProfiler]` enabled vs unprofiled baseline | Separate unprofiled timing runs from allocation-stack captures |
| `OBS-PERF-04` | `CONCERNS` | Unpinned GC mode on `.NET 9/10` benchmarks | Explicitly apply `[GcServer(true)]` or `[GcServer(false)]` |
| `OBS-PERF-05` | `BLOCK` | Committed `.binlog`, `.nettrace`, `.gcdump`, or `.dmp` containing secrets | Remove artifact, scrub secrets, rotate leaked credentials |

## 6. Pass 2 False-Positive Filter Checklist

- `[ ]` Confirm `AlwaysOnSampler` is NOT inside `if (env.IsDevelopment())`.
- `[ ]` Confirm `http://localhost:4317` is NOT a verified in-pod mTLS sidecar.
- `[ ]` Confirm no registered `IDestructuringPolicy` or `AddRedaction` already masks the flagged DTO.
- `[ ]` Confirm K8s `preStop` and `terminationGracePeriodSeconds` are not configured in an external Helm chart before flagging `OBS-OPS-04`.
- `[ ]` Confirm `EnableForHttps = true` actually applies to routes carrying secrets, cookies, CSRF tokens, or reflected input before filing `BLOCK`.

## 7. Minimal Remediation Diffs

```diff
- builder.Services.AddOpenTelemetry().WithTracing(t => t
-     .SetSampler(new AlwaysOnSampler())
-     .AddAspNetCoreInstrumentation(o => o.RecordException = true)
-     .AddOtlpExporter(o => o.Endpoint = new Uri("http://collector:4317")));
+ builder.Services.AddOpenTelemetry().WithTracing(t => t
+     .SetSampler(new ParentBasedSampler(new TraceIdRatioBasedSampler(sampleRatio)))
+     .AddAspNetCoreInstrumentation(o => o.RecordException = false)
+     .AddOtlpExporter(o => o.Endpoint = new Uri(httpsOtlpEndpoint)));
```

```diff
- app.MapHealthChecks("/health");
+ app.MapHealthChecks("/healthz/live", new() { Predicate = _ => false }).AllowAnonymous();
+ app.MapHealthChecks("/healthz/ready", new() { Predicate = c => c.Tags.Contains("ready") }).AllowAnonymous();
```
