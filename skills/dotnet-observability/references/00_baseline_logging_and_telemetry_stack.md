# 00. Baseline Logging and Telemetry Stack (.NET 8--10)

Choose the simplest stack that covers your runtime, library boundary, and
backend constraints. Most `.NET 8--10` applications combine
`Microsoft.Extensions.Logging` (`[LoggerMessage]`) as the call-site API with
either Serilog or OpenTelemetry as the sink/export pipeline.

## Decision Matrix

| Concern | `[LoggerMessage]` (MEL) | Serilog | NLog | OpenTelemetry .NET |
| --- | --- | --- | --- | --- |
| Primary role | Zero-alloc call-site API | Structured log pipeline & sinks | Rule-routed log pipeline & targets | Unified traces, metrics, logs (OTLP) |
| Libraries & SDKs | `[+]` Mandatory default | `[-]` Do not force sink dep | `[-]` Do not force sink dep | `[+]` Built-in `ActivitySource`/`Meter` |
| ASP.NET Core / gRPC | `[+]` Pair with provider | `[+]` Great developer UX + Seq/OTLP | `[+]` Strong XML routing & legacy fit | `[+]` Vendor-neutral K8s/cloud default |
| Zero-alloc disabled path | `[+]` Compile-time guard | `[ ]` Manual `IsEnabled` / MEL bridge | `[ ]` Manual guard / MEL bridge | `[+]` `activity?.IsAllDataRequested` |
| PII redaction story | `[+]` Compliance `Redaction` | `[+]` `IDestructuringPolicy` / transform | `[ ]` Custom layout / filter | `[+]` Compliance `Redaction` + `AddView` |
| Distributed trace lineage | `[ ]` Needs OTel / host activity | `[ ]` Needs enricher / OTel sink | `[ ]` Needs layout renderer | `[+]` Native W3C `traceparent` & baggage |
| Metrics & histograms | `[-]` Logs only | `[-]` Logs only | `[-]` Logs only | `[+]` Native `Meter`, views, buckets |
| Hot config reload | `[+]` `IOptionsMonitor` levels | `[ ]` Partial (`MinimumLevel.ControlledBy`) | `[+]` `autoReload="true"` XML | `[ ]` YAML at startup / env vars |
| External sink ecosystem | `[ ]` Via providers | `[+]` Console, File, Seq, Async, OTLP | `[+]` File, DB, Network, AsyncWrapper | `[+]` Any OTLP collector / Prometheus |

## Recommended Combinations

- **Reusable NuGet library**: Depend ONLY on
  `Microsoft.Extensions.Logging.Abstractions` (with `[LoggerMessage]`) and BCL
  `System.Diagnostics` (`ActivitySource`, `Meter`). Never bind a library to
  Serilog, NLog, or an OTLP exporter.
- **Cloud-native ASP.NET Core / gRPC / Worker (greenfield)**: Use
  `[LoggerMessage]` + `Microsoft.Extensions.Compliance.Redaction` + OpenTelemetry
  SDK (`Traces` + `Metrics` + `Logs` over TLS OTLP).
- **Rich local/Seq structured logging + distributed traces**: Use
  `[LoggerMessage]` at call sites, `Serilog.AspNetCore` for local console/file
  and `Serilog.Sinks.OpenTelemetry` (or parallel OTel SDK for traces/metrics).
- **Existing XML-routed enterprise ops**: Keep `NLog.Extensions.Logging` +
  `nlog.config` with `AsyncWrapper`, and add OpenTelemetry for traces/metrics.

## Supported Target Envelope

| Package Family | Supported TFMs | Notes |
| --- | --- | --- |
| `Microsoft.Extensions.Logging` | `net8.0`, `net9.0`, `net10.0` | Built-in `[LoggerMessage]` generator |
| `Microsoft.Extensions.Compliance.Redaction` | `net8.0`, `net9.0`, `net10.0` | `ErasingRedactor`, `HmacRedactor`, `[LogProperties]` |
| `Serilog.AspNetCore` / `Serilog` | `net8.0`, `net9.0`, `net10.0` | Exclude post-.NET 10 preview targets |
| `NLog.Web.AspNetCore` / `NLog.Extensions.Logging` | `net8.0`, `net9.0`, `net10.0` | Bridge through `ILogger` for new code |
| `OpenTelemetry.Extensions.Hosting` | `net8.0`, `net9.0`, `net10.0` | Pin matching exporter/instrumentation minors |
| `BenchmarkDotNet` | `net8.0`, `net9.0`, `net10.0` | Run strictly in `-c Release` |

## Three Signals Summary

| Signal | Best Used For | Cardinality Rule | Cost Driver |
| --- | --- | --- | --- |
| Logs | Discrete business/error events, audit trail | High-detail allowed after redaction | Byte volume & retention days |
| Traces | Cross-service latency, failure path, retries | Moderate; sampled at head or tail | Spans/sec x avg attributes |
| Metrics | SLO rates, error ratios, latency histograms | **Strictly low-cardinality only** | Unique label-value series count |

## Adoption Notes

- Start libraries with `[LoggerMessage]` and `System.Diagnostics` primitives only.
- Add Central Package Management pins matching your chosen `.NET 8`, `.NET 9`, or
  `.NET 10` runtime minor across all OpenTelemetry exporter and instrumentation
  packages to prevent version-skew startup exceptions.
- Introduce Serilog or NLog at the application composition root only, never as a
  transitive dependency of shared domain assemblies.
- Treat logging, tracing, metrics, and runtime profiling as complementary:
  switch to `BenchmarkDotNet` and `dotnet-counters` when telemetry shows latency
  or GC pressure rather than guessing from logs alone.
