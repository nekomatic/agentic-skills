# 03. Rate Limiting, Request Timeouts & URL Rewriting (.NET 8--10)

Protect endpoints against burst floods, slowloris/hung downstream calls, and
ReDoS regexes using built-in ASP.NET Core resilience middleware.

## 1. Partitioned Rate Limiting (`AddRateLimiter`)

Prefer partitioned limiters keyed by authenticated user/tenant claim (falling
back to real remote IP only after `UseForwardedHeaders` runs). Always return
HTTP `429 Too Many Requests` with `Retry-After` and RFC 9457 `ProblemDetails`.

```csharp
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddPolicy("PerUser", httpContext =>
    {
        var key = httpContext.User.FindFirst("sub")?.Value
            ?? httpContext.Connection.RemoteIpAddress?.ToString()
            ?? "anonymous";

        return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 60,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        });
    });

    options.AddPolicy("AuthStrict", httpContext =>
    {
        var ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetSlidingWindowLimiter(ip, _ => new SlidingWindowRateLimiterOptions
        {
            PermitLimit = 10,
            Window = TimeSpan.FromMinutes(1),
            SegmentsPerWindow = 6,
            QueueLimit = 0
        });
    });

    options.OnRejected = async (ctx, ct) =>
    {
        if (ctx.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            ctx.HttpContext.Response.Headers.RetryAfter =
                Math.Ceiling(retryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);
        }

        await ctx.HttpContext.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = StatusCodes.Status429TooManyRequests,
            Title = "Rate limit exceeded."
        }, ct);
    };
});
```

Place `app.UseRateLimiter()` strictly **after** `UseRouting`,
`UseAuthentication`, and `UseAuthorization` so per-user partitioning sees
authenticated claims and endpoint attributes (`RequireRateLimiting`).

| Limiter Algorithm | Best For | Key Tuning Note |
| --- | --- | --- |
| Fixed Window | Simple quotas, predictable reset | Boundary bursts possible (up to 2x) |
| Sliding Window | Auth/login endpoints (`AuthStrict`) | Smooths boundary bursts with segments |
| Token Bucket | Public read APIs allowing short bursts | Set `TokensPerPeriod` + `TokenLimit` |
| Concurrency | Expensive exports/CPU endpoints | Always set `QueueLimit` low or `0` |

## 2. Cooperative Request Timeouts (`AddRequestTimeouts`)

`AddRequestTimeouts` cancels `HttpContext.RequestAborted` after the budget
expires and returns `504 Gateway Timeout` (never kills threads abruptly).
Handlers **must** pass `CancellationToken` to every DB and HTTP call.

```csharp
builder.Services.AddRequestTimeouts(options =>
{
    options.DefaultPolicy = new RequestTimeoutPolicy
    {
        Timeout = TimeSpan.FromSeconds(15),
        TimeoutStatusCode = StatusCodes.Status504GatewayTimeout
    };
    options.AddPolicy("LongExport", TimeSpan.FromSeconds(60));
});

var app = builder.Build();
app.UseExceptionHandler();
app.UseRouting();
app.UseRequestTimeouts();

app.MapGet("/api/report", async (IReportService svc, CancellationToken ct) =>
    TypedResults.Ok(await svc.BuildAsync(ct)))
    .RequireAuthorization("ReportsRead")
    .WithRequestTimeout("LongExport");
```

Note: Request timeouts are disabled while a debugger is attached by default.

## 3. URL Rewriting (`RewriteOptions`) & ReDoS Defense

Use anchored, bounded quantifiers in rewrite rules to prevent catastrophic
regex backtracking:

```csharp
var rewrite = new RewriteOptions()
    .AddRedirect(
        @"^legacy/items/(\d{1,10})$",
        "api/items/$1",
        StatusCodes.Status308PermanentRedirect)
    .AddRewrite(@"^health$", "healthz/live", skipRemainingRules: true);

app.UseRewriter(rewrite);
```

## 4. Bad -> Good Diff

```diff
- app.MapGet("/api/report", async (IReportService svc) =>
-     Results.Ok(await svc.BuildAsync(CancellationToken.None))); // Ignores timeout!
- rewrite.AddRedirect(@"^(.*)/(.*)/old$", "$1/$2/new");         // ReDoS risk!
+ app.MapGet("/api/report", async (IReportService svc, CancellationToken ct) =>
+     TypedResults.Ok(await svc.BuildAsync(ct))).WithRequestTimeout("LongExport");
+ rewrite.AddRedirect(@"^v0/items/(\d{1,10})$", "api/items/$1", StatusCodes.Status308PermanentRedirect);
```

## Checklist

- `[ ]` `UseRateLimiter` runs after `UseForwardedHeaders`, `UseRouting`, and `UseAuthentication`.
- `[ ]` Login/register/passkey endpoints carry a strict per-IP/per-account rate-limit policy.
- `[ ]` `OnRejected` emits `429` + `Retry-After` + `ProblemDetails` with `QueueLimit` bounded.
- `[ ]` Every async endpoint forwards `CancellationToken` to honor `UseRequestTimeouts`.
- `[ ]` Rewrite regexes use anchored, bounded quantifiers (zero nested `.*`).
