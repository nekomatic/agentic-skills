using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using OpenTelemetry;
using OpenTelemetry.Exporter;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

var builder = WebApplication.CreateBuilder(args);

var otlpEndpoint = new Uri(
    builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]
    ?? throw new InvalidOperationException("OTEL_EXPORTER_OTLP_ENDPOINT is required."));
var sampleRatio = Math.Clamp(builder.Configuration.GetValue("OTEL_SAMPLE_RATIO", 0.10), 0.0, 1.0);

builder.Services.AddSingleton<OrderTelemetry>();
builder.Services.Configure<HostOptions>(options =>
{
    // Align with K8s: terminationGracePeriodSeconds (35s) >= preStop (5s) + ShutdownTimeout (25s) + buffer (5s).
    options.ShutdownTimeout = TimeSpan.FromSeconds(25);
});

builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = false; // Safe default against BREACH/CRIME.
});

builder.Services.AddHealthChecks()
    .AddCheck("self", static () => HealthCheckResult.Healthy(), tags: ["live"])
    .AddCheck<DatabaseReadinessCheck>("postgres", HealthStatus.Unhealthy, tags: ["ready"]);

builder.Services.AddOpenTelemetry()
    .ConfigureResource(r => r.AddService(OrderTelemetry.ServiceName, serviceVersion: "1.0.0"))
    .WithTracing(tracing => tracing
        .AddSource(OrderTelemetry.SourceName)
        .SetSampler(new ParentBasedSampler(new TraceIdRatioBasedSampler(sampleRatio)))
        .AddAspNetCoreInstrumentation(o =>
        {
            o.RecordException = false;
            o.Filter = static ctx => !ctx.Request.Path.StartsWithSegments("/healthz");
        })
        .AddHttpClientInstrumentation(o => o.RecordException = false)
        .AddOtlpExporter(o =>
        {
            o.Endpoint = otlpEndpoint;
            o.Protocol = OtlpExportProtocol.Grpc;
            o.TimeoutMilliseconds = 5_000;
            o.ExportProcessorType = ExportProcessorType.Batch;
            o.BatchExportProcessorOptions = new BatchExportProcessorOptions<Activity>
            {
                MaxQueueSize = 2_048,
                MaxExportBatchSize = 512,
                ScheduledDelayMilliseconds = 5_000,
                ExporterTimeoutMilliseconds = 5_000
            };
        }))
    .WithMetrics(metrics => metrics
        .AddMeter(OrderTelemetry.MeterName)
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        .AddRuntimeInstrumentation()
        .AddView(
            instrumentName: "orders.created",
            new MetricStreamConfiguration
            {
                TagKeys = ["region", "tier"]
            })
        .AddOtlpExporter(o =>
        {
            o.Endpoint = otlpEndpoint;
            o.Protocol = OtlpExportProtocol.Grpc;
        }));

var app = builder.Build();

app.MapHealthChecks("/healthz/live", new HealthCheckOptions
{
    Predicate = static _ => false,
    AllowCachingResponses = false
}).AllowAnonymous();

app.MapHealthChecks("/healthz/ready", new HealthCheckOptions
{
    Predicate = static r => r.Tags.Contains("ready"),
    AllowCachingResponses = false
}).AllowAnonymous();

app.MapPost("/orders", static (OrderTelemetry telemetry) =>
{
    using var activity = telemetry.ActivitySource.StartActivity("order.create");
    if (activity?.IsAllDataRequested is true)
    {
        activity.SetTag("app.region", "us-east");
    }

    telemetry.RecordOrderCreated(region: "us-east", tier: "standard");
    return Results.Accepted();
});

await app.RunAsync();
