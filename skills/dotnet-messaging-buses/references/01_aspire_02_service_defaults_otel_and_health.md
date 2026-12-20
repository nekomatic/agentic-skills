# Aspire ServiceDefaults: OpenTelemetry, Resilience & Health Checks

## Context

Every service in an Aspire solution references a shared `ServiceDefaults` project (`<IsAspireSharedProject>true</IsAspireSharedProject>`) that standardizes OpenTelemetry logging/tracing/metrics, `Microsoft.Extensions.Http.Resilience`, `Microsoft.Extensions.ServiceDiscovery`, and split `/health` + `/alive` endpoints.

## 1. `ServiceDefaults/Extensions.cs`

Wire all four cross-cutting pillars in a single `AddServiceDefaults` extension method called immediately after `WebApplication.CreateBuilder(args)` (or `Host.CreateApplicationBuilder(args)`).

```csharp
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace Microsoft.Extensions.Hosting;

public static class ServiceDefaultsExtensions
{
    public static TBuilder AddServiceDefaults<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        builder.ConfigureOpenTelemetry();
        builder.AddDefaultHealthChecks();

        builder.Services.AddServiceDiscovery();
        builder.Services.ConfigureHttpClientDefaults(http =>
        {
            http.AddStandardResilienceHandler();
            http.AddServiceDiscovery();
        });

        return builder;
    }

    public static TBuilder ConfigureOpenTelemetry<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        builder.Logging.AddOpenTelemetry(logging =>
        {
            logging.IncludeFormattedMessage = true;
            logging.IncludeScopes = true;
        });

        builder.Services.AddOpenTelemetry()
            .WithMetrics(metrics =>
            {
                metrics
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddRuntimeInstrumentation();
            })
            .WithTracing(tracing =>
            {
                tracing
                    .AddSource(builder.Environment.ApplicationName)
                    .AddAspNetCoreInstrumentation(opts =>
                        opts.Filter = ctx =>
                            !ctx.Request.Path.StartsWithSegments("/health") &&
                            !ctx.Request.Path.StartsWithSegments("/alive"))
                    .AddHttpClientInstrumentation();
            });

        if (!string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
            builder.Services.AddOpenTelemetry().UseOtlpExporter();

        return builder;
    }

    public static TBuilder AddDefaultHealthChecks<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        builder.Services.AddHealthChecks()
            .AddCheck("self", () => HealthCheckResult.Healthy(), ["live"]);
        return builder;
    }

    public static WebApplication MapDefaultEndpoints(this WebApplication app)
    {
        // Readiness: all checks (DB, broker, dependencies)
        app.MapHealthChecks("/health");

        // Liveness: self-check only (prevents restart storms when DB blips!)
        app.MapHealthChecks("/alive", new HealthCheckOptions
        {
            Predicate = r => r.Tags.Contains("live")
        });

        return app;
    }
}
```

## 2. Bad-to-Good Hardening Diff: Missing Health Filter & Production Exposure

```csharp
// [-] BAD: Health probes flood OTel traces + liveness check hits Postgres (causes crash-loop storms!)
tracing.AddAspNetCoreInstrumentation();
app.MapHealthChecks("/alive"); // Runs ALL dependency checks!

// [+] GOOD: Filter /health & /alive from traces + tag liveness strictly with 'live'
tracing.AddAspNetCoreInstrumentation(opts =>
    opts.Filter = ctx => !ctx.Request.Path.StartsWithSegments("/health") &&
                         !ctx.Request.Path.StartsWithSegments("/alive"));
app.MapHealthChecks("/alive", new HealthCheckOptions { Predicate = r => r.Tags.Contains("live") });
```

## Checklist

- `[+]` Mark `ServiceDefaults.csproj` with `<IsAspireSharedProject>true</IsAspireSharedProject>`.
- `[+]` Exclude `/health` and `/alive` from ASP.NET Core trace instrumentation so probe traffic does not skew latency or cost.
- `[+]` Restrict `/health` detailed output (or gate behind internal network/auth) in Production deployments so internal dependency topology is not leaked publicly.
- `[-]` Do not double-wrap `AddStandardResilienceHandler` with manual `Polly` retry loops inside typed clients without adjusting attempt budgets (causes retry amplification!).
