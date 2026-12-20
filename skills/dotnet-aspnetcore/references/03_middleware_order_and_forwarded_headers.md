# 03. Middleware Order, ForwardedHeaders & IMiddleware (.NET 8--10)

## Contents

- [1. Canonical Middleware Order](#1-canonical-middleware-order)
- [2. `.NET 10` `KnownIPNetworks` (`ASPDEPR005`)](#2-net-10-knownipnetworks-aspdepr005)
- [3. Factory-Activated `IMiddleware` vs Convention Middleware](#3-factory-activated-imiddleware-vs-convention-middleware)
- [4. Branching (`UseWhen`, `MapWhen`) & `.ShortCircuit()`](#4-branching-usewhen-mapwhen--shortcircuit)
- [5. Hardening Diffs & Checklist](#5-hardening-diffs--checklist)

## 1. Canonical Middleware Order

Whenever an app calls `UseCors`, `UseOutputCache`, `UseRateLimiter`, or
`UseAntiforgery`, write the full security sequence explicitly instead of
relying on `WebApplication` implicit middleware insertion:

```csharp
var app = builder.Build();
app.UseForwardedHeaders();
app.UseExceptionHandler();
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}
app.UseRouting();
app.UseCors("SpaPolicy");
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();
app.UseRateLimiter();
app.UseRequestTimeouts();
app.UseOutputCache();
app.UseRequestDecompression();
app.MapOrdersApi();
```

| Reversed Pair | Failure Mode |
| --- | --- |
| `UseHsts`/`UseAuth` before `UseForwardedHeaders` | Wrong HTTPS scheme on OIDC redirects; shared NAT IP locked out by rate limiter |
| `UseCors`/`UseAuth`/`UseRateLimiter` before `UseRouting` | Endpoint metadata (`[Authorize]`, `[EnableCors]`, `[EnableRateLimiting]`) is invisible |
| `UseOutputCache` before `UseCors` | Cached responses omit CORS headers or poison cross-origin callers |
| `UseAuthorization` before `UseAuthentication` | `HttpContext.User` remains anonymous; valid tokens return `401` |
| `UseAntiforgery` before `UseAuthorization` | Cookie-backed antiforgery checks run out of order relative to identity |

## 2. `.NET 10` `KnownIPNetworks` (`ASPDEPR005`)

On `.NET 10`, `ForwardedHeadersOptions.KnownNetworks` is obsolete and triggers
`ASPDEPR005`. Use `KnownIPNetworks` with `System.Net.IPNetwork`. Clear default
lists ONLY when immediately populating exact trusted proxy CIDRs and setting
`ForwardLimit` to the exact reverse-proxy hop count:

```csharp
using Microsoft.AspNetCore.HttpOverrides;

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders =
        ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
    options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse("10.0.0.0/24"));
    options.ForwardLimit = 1;
});
```

On `.NET 8` / `.NET 9`, use `options.KnownNetworks.Add(new
Microsoft.AspNetCore.HttpOverrides.IPNetwork(IPAddress.Parse("10.0.0.0"), 24))`
or conditional compilation `#if NET10_0_OR_GREATER`.

## 3. Factory-Activated `IMiddleware` vs Convention Middleware

| Dimension | `IMiddleware` (Factory) | `UseMiddleware<T>` (Convention) |
| --- | --- | --- |
| Lifetime | Per DI registration (`Scoped`/`Transient`) | Singleton (created once at startup) |
| Scoped DI in ctor | Safe `[+]` | **Captive dependency bug** `[-]` |
| Signature check | Compile-time `InvokeAsync` | Runtime reflection lookup |
| Native AOT | Zero reflection `[+]` | Reflection ctor/method binding `[ ]` |

Register `builder.Services.AddScoped<CorrelationMiddleware>()` and attach
`app.UseMiddleware<CorrelationMiddleware>()`. Read configuration through
`IOptions<T>`, never mutable `static` fields, and mutate headers via
`Response.OnStarting` (or guard post-`next` writes with
`if (!context.Response.HasStarted)`):

```csharp
internal sealed class CorrelationMiddleware(
    IOptions<CorrelationOptions> options,
    ILogger<CorrelationMiddleware> logger) : IMiddleware
{
    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        var header = options.Value.HeaderName;
        var id = context.Request.Headers[header].FirstOrDefault();
        if (string.IsNullOrEmpty(id) || id.Length > 64)
        {
            id = context.TraceIdentifier;
        }

        context.Response.OnStarting(() =>
        {
            context.Response.Headers.TryAdd(header, id);
            return Task.CompletedTask;
        });

        using (logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = id }))
        {
            await next(context);
        }
    }
}
```

Use convention middleware only when stateless and singleton, injecting scoped
services strictly as `InvokeAsync(HttpContext ctx, IAuditWriter writer)`
parameters rather than constructor fields.

## 4. Branching (`UseWhen`, `MapWhen`) & `.ShortCircuit()`

| Helper | Rejoins Main Pipeline? | Best For | Trap |
| --- | --- | --- | --- |
| `UseWhen` | Yes `[+]` | Conditional diagnostics/headers on path subset | Never place before `UseAuth` expecting user claims |
| `Map` / `MapWhen` | No (terminal) | Isolated sub-app (internal admin listener) | Can accidentally bypass auth/CORS on main pipeline |
| `.ShortCircuit()` | Terminal endpoint | Anonymous `/healthz/live`, `robots.txt` | Never apply to routes requiring auth or CORS |

```csharp
app.UseWhen(
    ctx => ctx.Request.Path.StartsWithSegments("/api/diagnostics"),
    branch => branch.Use(async (ctx, next) =>
    {
        var sw = Stopwatch.StartNew();
        ctx.Response.OnStarting(() =>
        {
            ctx.Response.Headers["X-Elapsed-Ms"] =
                sw.ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture);
            return Task.CompletedTask;
        });
        await next(ctx);
    }));

app.MapGet("/healthz/live", () => TypedResults.Ok("ok")).ShortCircuit();
```

## 5. Hardening Diffs & Checklist

```diff
- options.KnownNetworks.Clear(); // ASPDEPR005 + trusts spoofed X-Forwarded-For!
- options.KnownProxies.Clear();
- app.UseOutputCache(); app.UseCors("Spa"); app.UseRouting();
+ options.KnownIPNetworks.Clear();
+ options.KnownProxies.Clear();
+ options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse("10.0.0.0/24"));
+ options.ForwardLimit = 1;
+ app.UseRouting(); app.UseCors("Spa"); app.UseAuthentication(); app.UseAuthorization(); app.UseOutputCache();
```

- `[ ]` Zero `ASPDEPR005` warnings on `.NET 10` (`KnownIPNetworks` + exact proxy CIDRs + `ForwardLimit`).
- `[ ]` Scoped middleware implements `IMiddleware`; zero static mutable config fields.
- `[ ]` Post-`next` writes use `Response.OnStarting` or check `!context.Response.HasStarted`.
- `[ ]` `UseWhen` / `MapWhen` never bypass `UseAuthentication` or `UseAuthorization`.
- `[ ]` `.ShortCircuit()` is applied only to verified anonymous probe endpoints.
