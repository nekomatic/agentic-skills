# Temporal OpenTelemetry Tracing, Metrics & Diagnostics

## Context

`temporalio/sdk-dotnet` (`main @ 90a14d2`, MIT) provides `Temporalio.Extensions.OpenTelemetry`, `Temporalio.Extensions.DiagnosticSource`, and `Temporalio.Extensions.Aws.Lambda.OpenTelemetry` to propagate W3C trace context seamlessly across client starters -> workflows -> activities -> downstream HTTP/DB calls.

## 1. Client + Worker OpenTelemetry Wiring

Attach `TracingInterceptor` to both client and worker options so trace IDs flow across task queue boundaries automatically, and subscribe OpenTelemetry tracing/metrics to Temporal's `ActivitySource` names.

```csharp
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using Temporalio.Client;
using Temporalio.Extensions.Hosting;
using Temporalio.Extensions.OpenTelemetry;

internal static class TemporalTelemetrySetup
{
    public static void Configure(HostApplicationBuilder builder)
    {
        builder.Services.AddOpenTelemetry()
            .WithTracing(tracing =>
            {
                tracing
                    .AddSource(TracingInterceptor.ClientSource.Name)
                    .AddSource(TracingInterceptor.WorkflowsSource.Name)
                    .AddSource(TracingInterceptor.ActivitiesSource.Name)
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddOtlpExporter();
            })
            .WithMetrics(metrics =>
            {
                metrics
                    .AddMeter("Temporalio")
                    .AddOtlpExporter();
            });

        builder.Services.AddHostedTemporalClient(
            clientTargetHost: builder.Configuration["Temporal:Address"] ?? "localhost:7233",
            clientNamespace: builder.Configuration["Temporal:Namespace"] ?? "default",
            configureOptions: opts =>
            {
                opts.Interceptors = [new TracingInterceptor()];
            });

        builder.Services.AddTemporalWorker(
            clientTargetHost: builder.Configuration["Temporal:Address"] ?? "localhost:7233",
            clientNamespace: builder.Configuration["Temporal:Namespace"] ?? "default",
            taskQueue: "orders-v1")
            .AddWorkflow<OrderFulfillmentWorkflow>()
            .AddScopedActivities<PaymentActivities>();
    }
}
```

## 2. Safe Custom Tags & Replay-Aware Telemetry

When emitting custom spans or logs inside workflows, use `Workflow.Logger` (which automatically suppresses duplicate log records during replay) and keep span/metric attributes low-cardinality.

```csharp
using Microsoft.Extensions.Logging;
using Temporalio.Workflows;

[Workflow]
internal sealed class InstrumentedWorkflow
{
    [WorkflowRun]
    public async Task<string> RunAsync(string orderRegion)
    {
        // Safe during replay -- SDK suppresses replayed log emissions:
        Workflow.Logger.LogInformation("Processing workflow in region {Region}", orderRegion);

        await Workflow.DelayAsync(TimeSpan.FromSeconds(1));
        return $"done:{orderRegion}";
    }
}
```

## 3. DiagnosticSource & Serverless Telemetry Notes

- For non-OTel consumers (or lightweight internal hooks), `Temporalio.Extensions.DiagnosticSource` publishes `System.Diagnostics.DiagnosticListener` events without pulling in the full OTel SDK.
- On AWS Lambda, `Temporalio.Extensions.Aws.Lambda.OpenTelemetry` ensures spans flush cleanly **before** the Lambda invocation freezes.
- Keep `workflow_id`, `run_id`, and `user_id` out of **metric labels** (high-cardinality explosion!) -- place them on **trace spans** and structured logs only.

## Checklist

- `[+]` Register `TracingInterceptor` on **both** starter clients and workers to keep traces unbroken across task queues.
- `[+]` Export `TracingInterceptor.ClientSource`, `WorkflowsSource`, and `ActivitiesSource`.
- `[+]` Flush tracer/meter providers on serverless (`Lambda`) shutdown so tail spans are never lost.
- `[-]` Never emit raw workflow inputs or PII as OpenTelemetry span attributes.
