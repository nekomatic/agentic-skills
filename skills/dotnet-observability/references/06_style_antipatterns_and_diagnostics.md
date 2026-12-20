# 06. Style Rules, Anti-Patterns, and Diagnostics (RFC 2119)

Enforce these normative rules across all `.NET 8--10` logging, redaction,
OpenTelemetry, health probe, and benchmarking code.

## Contents

- [1. Normative RFC 2119 Rules](#1-normative-rfc-2119-rules)
- [2. Bad-to-Good Remediation Diffs](#2-bad-to-good-remediation-diffs)
- [3. Symptom-to-Fix Diagnostic Table](#3-symptom-to-fix-diagnostic-table)

## 1. Normative RFC 2119 Rules

- **MUST** use structured message templates or `[LoggerMessage]` source-generated
  methods; string interpolation (`$"..."`) inside log calls is forbidden.
- **MUST** redact classified PII and secrets via `IDestructuringPolicy` /
  `ByTransforming` (Serilog) or `Microsoft.Extensions.Compliance.Redaction`
  (`ErasingRedactor` fallback). Substring matching (`Contains("<secret>")`) is
  forbidden.
- **MUST** use TLS/mTLS (`https://`) for OTLP exporters outside verified
  loopback/in-pod mTLS sidecars.
- **MUST** separate `/healthz/live` (zero external I/O) from `/healthz/ready`
  (bounded 1--3s dependency checks with sanitized error text).
- **MUST** keep `ResponseCompressionOptions.EnableForHttps = false` on
  endpoints carrying secrets, cookies, CSRF tokens, or reflected input.
- **MUST** flush and dispose telemetry pipelines on shutdown (`CloseAndFlushAsync`,
  `LogManager.Shutdown`, DI singleton disposal of `ActivitySource`/`Meter`).
- **SHOULD** use `ParentBasedSampler(new TraceIdRatioBasedSampler(ratio))` in
  production (or collector tail-based sampling when a gateway tier exists).
- **SHOULD** allowlist low-cardinality metric tags via `AddView`; `user_id`,
  `order_id`, emails, and query strings MUST NOT appear as metric labels.
- **SHOULD** exclude `/healthz` and gRPC health paths from tracing and override
  noisy framework log categories to `Warning`.
- **MAY** use `AuditTo` (Serilog) strictly for low-volume compliance records
  whose persistence failure must fail the business operation.

## 2. Bad-to-Good Remediation Diffs

### Interpolated Log Call

```diff
- _logger.LogInformation($"Order {orderId} failed for {customerEmail}");
+ OrderLogMessages.OrderFailed(_logger, orderId, redactedEmail); // [LoggerMessage]
```

### Substring Redaction Shortcut

```diff
- var val = item.Value?.ToString();
- if (val != null && val.Contains("<secret>")) return new(item.Key, "redacted");
+ builder.Services.AddRedaction(r => r.SetFallbackRedactor<ErasingRedactor>());
+ builder.Logging.EnableRedaction();
```

### AlwaysOnSampler, Exception Leaks, and Plaintext OTLP

```diff
- .SetSampler(new AlwaysOnSampler())
- .AddAspNetCoreInstrumentation(o => o.RecordException = true)
- .AddOtlpExporter(o => o.Endpoint = new Uri("http://otel-collector:4317"))
+ .SetSampler(new ParentBasedSampler(new TraceIdRatioBasedSampler(sampleRatio)))
+ .AddAspNetCoreInstrumentation(o => o.RecordException = false)
+ .AddOtlpExporter(o => o.Endpoint = new Uri(httpsOtlpEndpoint))
```

### Raw Message Body Tag on Broker Span

```diff
- activity?.SetTag("message", Encoding.UTF8.GetString(args.Body.Span));
+ activity?.SetTag("messaging.message.body.size", args.Body.Length);
+ activity?.SetTag("messaging.message.id", args.BasicProperties.MessageId);
```

### Unbounded Metric Label Cardinality

```diff
- telemetry.OrdersCreated.Add(1, new KeyValuePair<string, object?>("order_id", orderId));
+ telemetry.OrdersCreated.Add(1, new KeyValuePair<string, object?>("region", region));
```

### Coupled Health Probe

```diff
- app.MapHealthChecks("/health"); // wired to both liveness and readiness
+ app.MapHealthChecks("/healthz/live", new() { Predicate = _ => false });
+ app.MapHealthChecks("/healthz/ready", new() { Predicate = c => c.Tags.Contains("ready") });
```

## 3. Symptom-to-Fix Diagnostic Table

| Observed Symptom | Likely Root Cause | Fix |
| --- | --- | --- |
| Logs missing during app crash at startup | No bootstrap logger or missing `CloseAndFlush` | Add `CreateBootstrapLogger()` + `finally { await Log.CloseAndFlushAsync(); }` |
| `LogContext` / `MDLC` fields missing on events | Missing `.Enrich.FromLogContext()` or used legacy `MDC` | Enable `FromLogContext()` or switch `MDC` -> `MDLC` |
| Distributed trace breaks at RabbitMQ | Producer omitted `Inject` or consumer lost `Baggage` | Use `Propagators.DefaultTextMapPropagator` + restore `Baggage.Current` in `finally` |
| APM bill spikes 10x after deploy | `AlwaysOnSampler`, health probe traces, or `IncludeFormattedMessage = true` | Switch to `ParentBasedSampler`, filter `/healthz`, set `IncludeFormattedMessage = false` |
| Metrics backend OOM / series limit hit | `user_id`/`order_id`/URL query used as metric tag | Restrict tag keys via `AddView(..., TagKeys = [...])` |
| All pods restart during brief DB blip | DB ping wired to K8s `livenessProbe` | Move DB check strictly to `/healthz/ready` (`tags: ["ready"]`) |
| Rolling deploy shows `502`/`503` spikes | Hard-kill on `SIGTERM` (no `preStop`/`ShutdownTimeout`) | Set `terminationGracePeriodSeconds >= preStop + ShutdownTimeout + 5s` |
| Benchmark reports `0.00 ns` | Dead-code elimination or constant folding | Return computed value or feed `Consumer`; initialize inputs in `[GlobalSetup]` |
| Pod RAM grows during burst then stabilizes | Normal `.NET 9/10` Server GC `DATAS` adaptation | Compare post-GC steady-state heap across two `.gcdump` captures |
