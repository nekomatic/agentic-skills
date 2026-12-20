# 01. Serilog Templates, Bootstrap, and ASP.NET Core

Use Serilog when you want structured log pipelines with rich developer output,
`appsettings.json` sink control, and `ILogger<T>` compatibility in ASP.NET Core.
Pair call sites with `Microsoft.Extensions.Logging` `[LoggerMessage]` when hot
paths require zero-allocation guards.

## Contents

- [1. Two-Stage Bootstrap Initialization](#1-two-stage-bootstrap-initialization)
- [2. Message Templates: Scalar, Destructure, and Stringify](#2-message-templates-scalar-destructure-and-stringify)
- [3. Hardened `UseSerilogRequestLogging`](#3-hardened-useserilogrequestlogging)
- [4. Production `appsettings.json` Baseline](#4-production-appsettingsjson-baseline)
- [Checklist](#checklist)

## 1. Two-Stage Bootstrap Initialization

Always create a lightweight bootstrap logger before building the host so DI
registration failures, bad config keys, and startup exceptions are recorded
instead of silently vanishing. Always call `Log.CloseAndFlush()` in `finally`.

```csharp
using Serilog;
using Serilog.Events;

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Services.AddSerilog((services, loggerConfig) => loggerConfig
        .ReadFrom.Configuration(builder.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext());

    var app = builder.Build();
    app.UseSerilogRequestLogging();
    app.MapGet("/ping", () => Results.Ok("ok"));
    await app.RunAsync();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Host terminated unexpectedly during startup or run");
    throw;
}
finally
{
    await Log.CloseAndFlushAsync();
}
```

> Use `builder.Services.AddSerilog(...)` (or `builder.Host.UseSerilog(...)`) in
> the second stage. Keep `CreateBootstrapLogger()` minimal -- do not attach slow
> network sinks to the bootstrap logger.

## 2. Message Templates: Scalar, Destructure, and Stringify

Message templates retain property names and typed values for structured sinks.
Never use C# string interpolation (`$"..."`), which flattens values into plain
text and creates a unique template string per call.

| Syntax | Behavior | When to Use | Risk |
| --- | --- | --- | --- |
| `{OrderId}` | Preserves scalar (`string`, `int`, `Guid`, `DateTimeOffset`) | Default for primitives and IDs | None if non-PII |
| `{@Summary}` | Destructures object graph into nested structured fields | Small allowlisted DTOs or records | **High**: leaks nested secrets/PII or deep graphs |
| `{$Status}` | Calls `.ToString()` and stores string scalar | Enums or value objects with clean `ToString` | Calls custom `ToString` even if noisy |
| `{Total:0.00}` | Formats rendered text while keeping numeric property value | Display precision in text sinks | Avoid culture-sensitive currency symbols in parsers |

```csharp
// Good: named template placeholders keep typed fields.
logger.Information(
    "Order {OrderId} accepted with {ItemCount} items for {Total:0.00}",
    orderId, itemCount, total);

// Good: stringify enum cleanly; destructure only allowlisted summary records.
logger.Information("Order status changed to {$Status}", status);
logger.Information("Order summary {@Summary}", new { OrderId = orderId, ItemCount = itemCount });
```

## 3. Hardened `UseSerilogRequestLogging`

`UseSerilogRequestLogging` collapses verbose per-middleware ASP.NET Core logs
into one structured event per HTTP request.

- Keep `IncludeQueryInRequestPath = false` (the default) because query strings
  frequently contain search terms, reset tokens, or PII.
- Downgrade `/healthz/*` probes to `LogEventLevel.Verbose` so Kubernetes polling
  does not drown real traffic or inflate ingestion bills.
- Never copy `Authorization`, `Cookie`, or raw request bodies inside
  `EnrichDiagnosticContext`.

```csharp
app.UseSerilogRequestLogging(options =>
{
    options.IncludeQueryInRequestPath = false;
    options.MessageTemplate =
        "HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed:0.000} ms";

    options.GetLevel = static (httpContext, elapsedMs, ex) =>
    {
        if (ex is not null || httpContext.Response.StatusCode >= 500)
        {
            return LogEventLevel.Error;
        }

        if (httpContext.Request.Path.StartsWithSegments("/healthz"))
        {
            return LogEventLevel.Verbose;
        }

        return elapsedMs > 5_000
            ? LogEventLevel.Warning
            : LogEventLevel.Information;
    };

    options.EnrichDiagnosticContext = static (diagnosticContext, httpContext) =>
    {
        diagnosticContext.Set("RequestHost", httpContext.Request.Host.Value);
        diagnosticContext.Set("EndpointName", httpContext.GetEndpoint()?.DisplayName ?? "unknown");
    };
});
```

## 4. Production `appsettings.json` Baseline

Override noisy framework namespaces to `Warning` and bound rolling file growth.

```json
{
  "Serilog": {
    "Using": ["Serilog.Sinks.Console", "Serilog.Sinks.File", "Serilog.Sinks.Async"],
    "MinimumLevel": {
      "Default": "Information",
      "Override": {
        "Microsoft.AspNetCore": "Warning",
        "Microsoft.EntityFrameworkCore": "Warning",
        "System.Net.Http.HttpClient": "Warning"
      }
    },
    "Enrich": ["FromLogContext"],
    "Properties": {
      "Application": "Orders.Api"
    }
  }
}
```

## Checklist

- [+] Call `CreateBootstrapLogger()` before `WebApplication.CreateBuilder`.
- [+] Call `await Log.CloseAndFlushAsync()` (or `Log.CloseAndFlush()`) in `finally`.
- [+] Keep `IncludeQueryInRequestPath = false` and silence `/healthz/*` noise.
- [+] Override `Microsoft.AspNetCore`, `Microsoft.EntityFrameworkCore`, and `System.Net.Http.HttpClient` to `Warning` in production.
- [-] Never use `$"..."` string interpolation or `{@Entity}` on raw EF/domain entities.
