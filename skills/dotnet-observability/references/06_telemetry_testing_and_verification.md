# 06. Telemetry Testing and Runtime Verification

Verify logging templates, redaction policies, sampling ratios, probe isolation,
and heap behavior deterministically without standing up an external observability
stack.

## 1. Asserting `[LoggerMessage]` Output with `FakeLogger`

`Microsoft.Extensions.Logging.Testing.FakeLogger` captures structured state,
`EventId`, and `LogLevel` directly in memory:

```csharp
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;

var fakeLogger = new FakeLogger<OrderProcessor>();
OrderLogMessages.OrderCompleted(fakeLogger, "ORD-42", 12.5);

var record = fakeLogger.LatestRecord;
// Verify EventId == 1001, Level == LogLevel.Information, and structured property OrderId == "ORD-42".
```

For Serilog redaction policies, attach a minimal in-memory sink capturing
`LogEvent` instances, log a record containing synthetic PII (`"test@example.invalid"`),
and assert the rendered JSON **does not contain** the raw secret string while
retaining the allowlisted identifier (`CustomerCode`).

## 2. Verifying Spans and Sampling with `InMemoryExporter`

Always call `provider.ForceFlush()` before reading the exported list. Verify
that a `0.0` ratio drops root spans while still keeping spans whose incoming
parent has `ActivityTraceFlags.Recorded`:

```csharp
using System.Diagnostics;
using OpenTelemetry;
using OpenTelemetry.Trace;

var exported = new List<Activity>();
using var source = new ActivitySource("Orders.Sampling.Test");
using var provider = Sdk.CreateTracerProviderBuilder()
    .AddSource(source.Name)
    .SetSampler(new ParentBasedSampler(new TraceIdRatioBasedSampler(0.0)))
    .AddInMemoryExporter(exported)
    .Build();

using (source.StartActivity("dropped-root")) { }

var sampledParent = new ActivityContext(
    ActivityTraceId.CreateRandom(),
    ActivitySpanId.CreateRandom(),
    ActivityTraceFlags.Recorded);

using (source.StartActivity("kept-child", ActivityKind.Server, sampledParent)) { }

provider.ForceFlush();
// Expect exported.Count == 1 and exported[0].DisplayName == "kept-child".
```

## 3. Verifying Health Probe Isolation

Run a two-state check during integration validation:
1. Dependency healthy: `GET /healthz/live` returns `200`, `GET /healthz/ready`
   returns `200`.
2. Dependency unavailable (simulated timeout or down container):
   `GET /healthz/live` **still returns `200`**, `GET /healthz/ready` returns
   `503` with no connection strings, hostnames, or exception stack traces in the
   response body.

## 4. Verifying `BREACH` and `DATAS` Settings

- Inspect response headers on authenticated HTTPS routes carrying cookies or
  CSRF tokens: confirm `Content-Encoding: br` or `gzip` is **absent**.
- Under sustained load on `.NET 9/10`, capture two `.gcdump` snapshots five
  minutes apart at steady RPS (not burst ramp-up) before diagnosing a memory
  leak under `DATAS`.

## Checklist

- [+] Assert `[LoggerMessage]` `EventId` and redacted fields in unit tests.
- [+] Call `ForceFlush()` before inspecting `InMemoryExporter` collections.
- [+] Test both healthy and dependency-down outcomes for `/healthz/live` vs `/healthz/ready`.
- [+] Verify sensitive HTTPS endpoints omit compressed `Content-Encoding` headers.
