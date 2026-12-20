# 03. OpenTelemetry Declarative Config, Audit Pipelines, and Processors

Decouple SDK exporter wiring from application code using declarative YAML or
standard `OTEL_*` environment variables, isolate audit logs from operational
logs, and keep pull-based Prometheus endpoints off public ingress.

## 1. Declarative YAML Configuration (`UseDeclarativeConfiguration`)

Declarative YAML lets platform teams change samplers, batch limits, and OTLP
endpoints without recompiling. Always validate the config path stays inside the
application directory and inject bearer tokens via env vars or secret mounts,
never committed YAML.

```csharp
using OpenTelemetry;

var configPath = ResolveOtelConfigPath(
    AppContext.BaseDirectory,
    builder.Configuration["OTEL_EXPERIMENTAL_CONFIG_FILE"] ?? "otel-config.yaml");

builder.Services.AddOpenTelemetry()
    .UseDeclarativeConfiguration(configPath);
```

Validate the path before loading:

```csharp
static string ResolveOtelConfigPath(string baseDir, string relativePath)
{
    var fullBase = Path.GetFullPath(baseDir);
    var fullTarget = Path.GetFullPath(Path.Combine(fullBase, relativePath));
    if (!fullTarget.StartsWith(fullBase + Path.DirectorySeparatorChar, StringComparison.Ordinal))
    {
        throw new InvalidOperationException("OTel config path escapes application directory.");
    }

    return File.Exists(fullTarget)
        ? fullTarget
        : throw new FileNotFoundException("OTel config file not found.", fullTarget);
}
```

Minimal production YAML shape (verify `file_format` against your pinned SDK):

```yaml
file_format: "1.0"
resource:
  attributes:
    - name: service.name
      value: orders-api
tracer_provider:
  sampler:
    parent_based:
      root:
        trace_id_ratio_based:
          ratio: 0.1
  processors:
    - batch:
        schedule_delay: 5000
        max_queue_size: 2048
        max_export_batch_size: 512
        exporter:
          otlp_grpc:
            endpoint: https://otel-collector.internal:4317
            timeout: 5000
```

Do not mix conflicting programmatic `SetSampler(...)` calls with
`UseDeclarativeConfiguration(...)` unless you intentionally verified precedence.

## 2. Standard `OTEL_*` Environment Variables

When not using YAML, configure deployments via standard environment variables:

```text
OTEL_SERVICE_NAME=orders-api
OTEL_EXPORTER_OTLP_ENDPOINT=https://otel-collector.internal:4317
OTEL_EXPORTER_OTLP_PROTOCOL=grpc
OTEL_TRACES_SAMPLER=parentbased_traceidratio
OTEL_TRACES_SAMPLER_ARG=0.10
```

## 3. Correlated Logs and Dedicated Audit Pipeline

Set `IncludeFormattedMessage = false` on OTLP-only backends to eliminate
duplicate formatted text payloads when structured attributes already capture
every field. Keep security/compliance audit logs on an isolated marker logger
(`IAuditLogger<T>`) with separate retention and destination permissions so
operational noise filters never drop audit events.

```csharp
builder.Logging.AddOpenTelemetry(logging =>
{
    logging.IncludeFormattedMessage = false;
    logging.IncludeScopes = true;
    logging.ParseStateValues = true;
    logging.AddOtlpExporter();
});
```

## 4. Custom Filtering `BaseProcessor<LogRecord>`

Filter low-value records before batching/export to cut egress spend. Keep
`OnEnd` fast, allocation-free, and exception-safe:

```csharp
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Logs;

internal sealed class MinSeverityFilterProcessor(
    BaseExporter<LogRecord> exporter,
    LogLevel minLevel)
    : BatchLogRecordExportProcessor(exporter)
{
    public override void OnEnd(LogRecord data)
    {
        if (data.LogLevel >= minLevel)
        {
            base.OnEnd(data);
        }
    }
}
```

## 5. Internal-Only Prometheus Scrape Endpoint

If using pull-based scraping instead of OTLP metrics push, bind the scrape route
to an internal management port and restrict it via network policy:

```csharp
builder.Services.AddOpenTelemetry()
    .WithMetrics(m => m
        .AddAspNetCoreInstrumentation()
        .AddRuntimeInstrumentation()
        .AddPrometheusExporter());

var app = builder.Build();
app.MapPrometheusScrapingEndpoint("/internal/metrics")
   .RequireHost("*:9464");
```

## Checklist

- [+] Validate declarative YAML paths against directory traversal.
- [+] Inject OTLP auth headers via secret mounts/env vars, never committed YAML.
- [+] Set `IncludeFormattedMessage = false` for high-volume OTLP log pipelines.
- [+] Bind Prometheus `/internal/metrics` strictly to an internal port/policy.
- [-] Never expose Prometheus metrics anonymously on public internet ingress.
