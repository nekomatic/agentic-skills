# 03. Exception Handling & RFC 9457 ProblemDetails (.NET 8--10)

Standardize every error response on RFC 9457 `ProblemDetails` with real W3C
trace correlation, ordered `IExceptionHandler` delegation, and strict
production detail stripping (CWE-209).

## 1. Centralized `AddProblemDetails` Configuration

Populate `traceId` from `Activity.Current?.Id ?? ctx.HttpContext.TraceIdentifier`
and null out `Detail` outside Development so stack traces, SQL errors, and
internal paths never leak to callers:

```csharp
using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;

builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = ctx =>
    {
        ctx.ProblemDetails.Extensions["traceId"] =
            Activity.Current?.Id ?? ctx.HttpContext.TraceIdentifier;
        ctx.ProblemDetails.Instance =
            $"{ctx.HttpContext.Request.Method} {ctx.HttpContext.Request.Path}";

        if (!builder.Environment.IsDevelopment())
        {
            ctx.ProblemDetails.Detail = null;
        }
    };
});
```

## 2. Ordered `IExceptionHandler` Chain

Handlers run in DI registration order and return `ValueTask<bool>`:
- `true`: exception handled; pipeline stops.
- `false`: pass to the next registered `IExceptionHandler` (or default handler).

On `.NET 10`, returning `true` automatically suppresses duplicate unhandled
error logs (tune via `ExceptionHandlerOptions.SuppressDiagnosticsCallback` if
custom observability is required).

```csharp
builder.Services.AddExceptionHandler<DomainConflictHandler>();
builder.Services.AddExceptionHandler<FallbackExceptionHandler>();

var app = builder.Build();
app.UseExceptionHandler();
app.UseStatusCodePages(); // Emits ProblemDetails JSON for empty 401/403/404

internal sealed class DomainConflictHandler(ILogger<DomainConflictHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is not InvalidOperationException)
        {
            return false;
        }

        if (httpContext.Response.HasStarted)
        {
            return false;
        }

        logger.LogWarning(
            exception,
            "Domain conflict on {TraceId}",
            Activity.Current?.Id ?? httpContext.TraceIdentifier);

        httpContext.Response.StatusCode = StatusCodes.Status409Conflict;
        await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = StatusCodes.Status409Conflict,
            Title = "Request conflicts with current resource state.",
            Extensions =
            {
                ["traceId"] = Activity.Current?.Id ?? httpContext.TraceIdentifier
            }
        }, cancellationToken);

        return true;
    }
}
```

Note: Register `UseDeveloperExceptionPage()` strictly inside
`if (app.Environment.IsDevelopment())` -- never in staging or production.

## 3. Reading `ProblemDetails` Safely in C# Clients

```csharp
if (!response.IsSuccessStatusCode
    && response.Content.Headers.ContentType?.MediaType == "application/problem+json")
{
    var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(ct);
    logger.LogWarning(
        "Upstream API failed with {Status} (traceId={TraceId})",
        response.StatusCode,
        problem?.Extensions.GetValueOrDefault("traceId"));
}
```

## 4. Bad -> Good Diff: Default HTTP 500 & Fake `traceId`

```diff
- ctx.ProblemDetails.Extensions["traceId"] = Guid.NewGuid().ToString();
- return Results.Problem("Missing required field");      // Defaults to HTTP 500!
- return Results.Ok(ex.Message);                         // Leaks internals as 200!
+ ctx.ProblemDetails.Extensions["traceId"] = Activity.Current?.Id ?? ctx.HttpContext.TraceIdentifier;
+ return Results.Problem(detail: "Missing required field", statusCode: StatusCodes.Status400BadRequest);
```

## Checklist

- `[ ]` `app.UseExceptionHandler()` runs early (before routing and authentication).
- `[ ]` `app.UseStatusCodePages()` converts empty `401`/`403`/`404` responses to RFC 9457 JSON.
- `[ ]` `ProblemDetails.Detail` is stripped outside Development; zero stack traces leak.
- `[ ]` `traceId` uses `Activity.Current?.Id ?? HttpContext.TraceIdentifier`, never `Guid.NewGuid()`.
- `[ ]` `IExceptionHandler` checks `!httpContext.Response.HasStarted` before writing responses.
- `[ ]` Every `Results.Problem(...)` call specifies an explicit HTTP `statusCode`.
- `[ ]` `UseDeveloperExceptionPage` is strictly gated to `IsDevelopment()`.
