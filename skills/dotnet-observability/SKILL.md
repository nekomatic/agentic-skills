---
name: dotnet-observability
description: >-
  Instrument, redact, tune, and diagnose .NET 8 to .NET 10 services using
  Serilog, NLog, Microsoft.Extensions.Logging source generators, compliance
  redaction, OpenTelemetry tracing and metrics, FinOps sampling, health probes,
  graceful shutdown, and BenchmarkDotNet. USE FOR: structured log templates,
  two-stage Serilog bootstrap, IDestructuringPolicy PII masking, LoggerMessage
  source-gen, ErasingRedactor and HmacRedactor, ActivitySource, Meter, OTLP
  export, ParentBasedSampler, tag cardinality caps, liveness and readiness
  probes, MemoryDiagnoser, dotnet-counters, and static IL allocation checks.
  DO NOT USE FOR: unit or integration test suites, container fixtures, HTTP
  retry policies, Roslyn analyzer authoring, or read-only pull request audits.
license: MIT
metadata:
  style: tech
  domain: observability
  dotnet-max: "10.0"
---

# .NET Observability, Telemetry, and Diagnostics (.NET 8--10)

This collective technology skill carries the implementation patterns needed to
instrument, redact, ship, probe, and profile `.NET 8`, `.NET 9`, and `.NET 10`
applications without leaking secrets, exploding telemetry bills, or shipping
allocation-heavy hot paths.

## Version & Privacy Boundary

- **Target frameworks**: `.NET 8`, `.NET 9`, and `.NET 10` (C# 12--14). All
  post-.NET 10 previews and legacy .NET Framework guidance are excluded.
- **Zero-leak privacy mandate**: Never emit passwords, bearer tokens, cookies,
  API keys, raw HTTP/message bodies, full query strings, connection strings, or
  unclassified PII into logs, span tags, exception events, metric labels, or
  shared diagnostic dumps (`.binlog`, `.nettrace`, `.gcdump`).
- **Structured redaction over string matching**: Replace ad-hoc substring checks
  (for example `Contains("<secret>")`) with `IDestructuringPolicy` allowlists
  in Serilog or `Microsoft.Extensions.Compliance.Redaction` (`ErasingRedactor`
  fallback plus `HmacRedactor` for pseudonymous correlation).
- **Verified public APIs only**: Stick to documented public SDK contracts for
  `Serilog`, `NLog`, `Microsoft.Extensions.*`, `OpenTelemetry.*`, and
  `BenchmarkDotNet`. Do not invent sink options, YAML keys, or metric tags.

## How to Use This Skill

1. Confirm the target TFM (`net8.0`, `net9.0`, or `net10.0`), hosting model
   (ASP.NET Core, gRPC, worker, or library), and collector topology (direct OTLP
   vs gateway collector vs file/Seq).
2. Read the single most specific reference file from the **Capability Index**
   before editing code or configuration. Load a second file only when the task
   crosses boundaries (for example Serilog + OTLP export, or tracing + probes).
3. Open the matching skeleton under `examples/` to see how types, DI wiring,
   and JSON config line up end to end.
4. Walk the **Pre-Flight Checklist** before finishing any observability change.

## Mental Model -- Six Invariants You Must Hold

1. **Structured properties beat formatted strings.** Message templates
   (`"Order {OrderId}"`) and `[LoggerMessage]` preserve typed fields for query
   and indexing without runtime string interpolation. Never use `$""` inside a
   log call.
2. **Traces, logs, and metrics have different cardinality budgets.** Request
   IDs and order IDs belong on logs or sampled trace spans -- never on metric
   labels, where unbounded dimensions multiply time-series storage costs.
3. **Instrumentation objects are long-lived singletons.** `ActivitySource`,
   `Meter`, and Serilog/NLog root loggers are constructed once and disposed on
   shutdown. Creating them per request leaks listeners or drops events.
4. **Sampling and redaction happen before egress.** Wrap root sampling in
   `ParentBasedSampler(new TraceIdRatioBasedSampler(ratio))`, keep
   `RecordException = false` unless scrubbed, cap batch export queues, and
   redact classified data before any sink serializes it.
5. **Health probes reflect blast radius.** `/healthz/live` checks only the
   in-process event loop (zero DB or broker calls). `/healthz/ready` checks
   critical dependencies with bounded 1--3 second timeouts and returns minimal
   status payloads without internal topology.
6. **Measurement requires isolation.** Benchmark in `-c Release` with no
   debugger, feed outputs to `Consumer` or return values to stop dead-code
   elimination, pin `[GcServer]`, and separate unprofiled timing runs from
   `EventPipeProfiler` allocation-stack captures.

## Capability Index

Start with one file below; follow a second only when concerns intersect.

- [00_baseline_logging_and_telemetry_stack.md](references/00_baseline_logging_and_telemetry_stack.md):
  Decision matrix comparing `[LoggerMessage]`, Serilog, NLog, and OpenTelemetry
  across libraries, ASP.NET Core, workers, and legacy apps.
- [01_serilog_templates_bootstrap_and_aspnetcore.md](references/01_serilog_templates_bootstrap_and_aspnetcore.md):
  `CreateBootstrapLogger()`, two-stage DI initialization, `UseSerilogRequestLogging`,
  `{@Obj}` vs `{$Obj}`, `appsettings.json` config, and `CloseAndFlush()`.
- [01_serilog_enrichers_destructuring_and_sinks.md](references/01_serilog_enrichers_destructuring_and_sinks.md):
  `LogContext`, custom `ILogEventEnricher`, `IDestructuringPolicy` PII redaction,
  `Destructure.ByTransforming`, async/batching sinks, `AuditTo` vs `WriteTo`, and
  OTLP sink wiring.
- [02_extensions_logging_and_redaction.md](references/02_extensions_logging_and_redaction.md):
  Zero-alloc `[LoggerMessage]` partial methods, `EventId` ranges, `BeginScope`,
  `[LogProperties]`, `ErasingRedactor`/`HmacRedactor`, and
  `AddExtendedHttpClientLogging`.
- [02_compliance_redaction_framework.md](references/02_compliance_redaction_framework.md):
  Custom `DataClassification` taxonomy, `FakeRedactor` testing, HTTP logging
  allowlists with `IHttpLoggingInterceptor`, `ExceptionSummarization`, and
  dedicated Kubernetes TCP probes.
- [02_nlog_targets_routing_and_async_wrappers.md](references/02_nlog_targets_routing_and_async_wrappers.md):
  NLog `LogManager.Setup()`, `nlog.config` routing, `AsyncWrapper`, archiving
  caps, `MappedDiagnosticsLogicalContext`, and `ILogger` interop.
- [03_opentelemetry_tracing_metrics_and_sampling.md](references/03_opentelemetry_tracing_metrics_and_sampling.md):
  `ActivitySource`, `Meter`, ASP.NET Core/gRPC instrumentation, TLS OTLP export,
  `ParentBasedSampler`/`TraceIdRatioBasedSampler`, `AddView` tag allowlists, and
  FinOps cost control.
- [03_opentelemetry_declarative_config_and_pipelines.md](references/03_opentelemetry_declarative_config_and_pipelines.md):
  `UseDeclarativeConfiguration` YAML with path validation, `OTEL_*` env vars,
  dedicated audit log pipelines, filtering `BaseProcessor` of `LogRecord`, and
  internal-only Prometheus scraping.
- [03_opentelemetry_distributed_messaging_context.md](references/03_opentelemetry_distributed_messaging_context.md):
  W3C `TextMapPropagator` inject/extract over RabbitMQ, `ActivityKind.Producer`
  and `Consumer`, `Baggage.Current` restoration, header caps, and metadata-only
  tagging.
- [04_health_probes_and_graceful_shutdown.md](references/04_health_probes_and_graceful_shutdown.md):
  Split `/healthz/live` vs `/healthz/ready`, timeout-bounded `IHealthCheck`,
  `IHostApplicationLifetime`, `HostOptions.ShutdownTimeout` drain math, `DATAS`
  Server GC, and `BREACH`-safe compression.
- [05_benchmarkdotnet_and_il_diagnostics.md](references/05_benchmarkdotnet_and_il_diagnostics.md):
  `[MemoryDiagnoser]`, `[EventPipeProfiler]`, `Job.ShortRun` caveats, anti-DCE,
  `dotnet-counters`, `dotnet-trace`, `dotnet-gcdump`, static IL inspection via
  `ilspycmd`, and `EnablePackageValidation`.
- [05_msbuild_binlog_and_ci_perf_baselines.md](references/05_msbuild_binlog_and_ci_perf_baselines.md):
  `dotnet build -bl` failure and analyzer latency triage, `SimpleJob` CI
  baselines, overlapping error-bar rules, and artifact redaction.
- [05_span_data_layout_and_zero_alloc.md](references/05_span_data_layout_and_zero_alloc.md):
  Struct field layout, `ReadOnlySpan`, `SearchValues`, `string.Create`,
  `[Params]` sweeps, and eliminating closure/boxing overhead in telemetry paths.
- [06_style_antipatterns_and_diagnostics.md](references/06_style_antipatterns_and_diagnostics.md):
  RFC 2119 rules (`MUST`/`SHOULD`/`MAY`), interpolated logs, unbounded metric
  labels, Bad-to-Good diffs, and symptom-to-fix diagnostic table.
- [06_telemetry_testing_and_verification.md](references/06_telemetry_testing_and_verification.md):
  Verifying logs with `FakeLogger`, spans/sampling with `InMemoryExporter` +
  `ForceFlush()`, probe `200`/`503` separation, and `DATAS` leak checks.

## Examples Index

Partial, license-clean `.NET 8--10` source skeletons (see
[examples/README.md](examples/README.md)):

- `examples/serilog_aspnetcore_hardened/` -- Two-stage bootstrap, custom PII
  `IDestructuringPolicy`, `ILogEventEnricher`, `UseSerilogRequestLogging`,
  rolling file + OTLP sink config.
- `examples/logger_message_source_gen/` -- `[LoggerMessage]` partial class,
  `[LogProperties]` DTO, `ErasingRedactor`/`HmacRedactor`, and
  `AddExtendedHttpClientLogging`.
- `examples/opentelemetry_finops/` -- Singleton `ActivitySource`/`Meter`,
  `ParentBasedSampler`, `AddView` tag allowlist, TLS OTLP, split health probes,
  and `ShutdownTimeout`.
- `examples/benchmarkdotnet_alloc_suite/` -- `[MemoryDiagnoser]` suite with
  `[GcServer(true)]`, `[GlobalSetup]`, `Consumer` anti-DCE, and
  `BenchmarkSwitcher`.

## Pre-Flight Checklist

- [ ] Target framework is `.NET 8`, `.NET 9`, or `.NET 10` only.
- [ ] Zero interpolated strings inside logging calls; structured templates or
  `[LoggerMessage]` used throughout.
- [ ] Zero secrets, tokens, raw bodies, query strings, or unclassified PII in
  logs, spans, metrics, exception events, or diagnostic artifacts.
- [ ] `ActivitySource`, `Meter`, and loggers are registered as singletons and
  flushed/disposed on shutdown (`CloseAndFlush` / `LogManager.Shutdown` / DI).
- [ ] Production sampling uses `ParentBasedSampler(TraceIdRatioBasedSampler)`
  (or collector tail sampling), not `AlwaysOnSampler`.
- [ ] OTLP exporter uses `https://` / mTLS (outside verified loopback sidecar)
  with bounded `MaxQueueSize` and `TimeoutMilliseconds`.
- [ ] Metric tags are strictly allowlisted low-cardinality dimensions via
  `AddView` or constants.
- [ ] `/healthz/live` has zero external dependency checks; `/healthz/ready`
  enforces 1--3s timeouts and returns minimal error text.
- [ ] `terminationGracePeriodSeconds >= preStop + ShutdownTimeout + 5s`.
- [ ] `ResponseCompressionOptions.EnableForHttps` remains `false` on endpoints
  carrying secrets, cookies, or CSRF tokens.
- [ ] Benchmarks ran in `-c Release` with `[MemoryDiagnoser]`, pinned
  `[GcServer]`, anti-DCE returns/`Consumer`, and non-overlapping error bars.
- [ ] All diagnostic artifacts (`.binlog`, `.nettrace`, `.gcdump`) scrubbed
  before sharing.

## Conventions

- All Markdown uses `[+]` (pass/recommended), `[ ]` (conditional/trade-off), and
  `[-]` (fail/anti-pattern).
- Examples are minimal, original, license-clean integration skeletons using
  `sealed` defaults and zero unflagged null-forgiving operators. Do not claim
  build or runtime execution without running inside a host project.
