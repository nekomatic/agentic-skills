# ASP.NET Core Audit Rubric (`.NET 8--10`)

Distilled from cross-source engineering best practices and official documentation.

## Contents

- [1. Minimal APIs, Validation, OpenAPI & Versioning](#1-minimal-apis-validation-openapi--versioning)
- [2. Middleware Pipelines & Native AOT](#2-middleware-pipelines--native-aot)
- [3. Conditional Boundary Checks (`CP-XX`)](#3-conditional-boundary-checks-cp-xx)
- [4. Pass 2 False-Positive Filter Checklist](#4-pass-2-false-positive-filter-checklist)

## 1. Minimal APIs, Validation, OpenAPI & Versioning

| Rule ID | Severity | Anti-Pattern (`AP`) | Pass 2 Verification | Replacement (`BP`) |
| --- | --- | --- | --- | --- |
| Anti-Pattern | `BLOCK` | Missing `.RequireAuthorization` on `POST`/`PUT`/`PATCH`/`DELETE` `MapGroup` | Check if `AuthorizationOptions.FallbackPolicy` is configured globally | Apply `.RequireAuthorization` on every group; opt out explicitly with `.AllowAnonymous` |
| Anti-Pattern | `CONCERNS` | `Results.Problem("msg")` without `statusCode` (defaults to 500) or `Guid.NewGuid` as `traceId` | Confirm whether endpoint intends 400/422 vs. 500 and check `Activity.Current?.Id` | Pass explicit status code (`ValidationProblem` / 400) and use `Activity.Current?.Id ?? ctx.TraceIdentifier` |
| Anti-Pattern | `CONCERNS` | Positional `efiContext.GetArgument<T>(0)` or raw interpolated `_logger.LogWarning(userErr)` | Verify if filter checks parameter count/type or uses structured placeholders | Use `.NET 10` `AddValidation` or `IEndpointFilterFactory` + structured log templates |
| Anti-Pattern | `CONCERNS` | Unconditional `app.MapOpenApi` in prod or unbounded `pageSize` / batch `ids[]` | Check `IsDevelopment` guard, auth requirement, and `Math.Clamp` / max-count checks | Gate `MapOpenApi` to Dev or authZ; clamp `pageSize <= 100` and cap `ids.Length <= 100` |
| Anti-Pattern | `CONCERNS` | `AddValidation` with default `JsonUnmappedMemberHandling.Skip`, cross-assembly DTOs missing `[ValidatableType]`, or exception-driven 400s | Verify DTO assembly and `JsonSerializerOptions.UnmappedMemberHandling` | Set `UnmappedMemberHandling.Disallow`, test cross-assembly validation, return `TypedResults` / `ErrorOr` |

## 2. Middleware Pipelines & Native AOT

| Rule ID | Severity | Anti-Pattern (`AP`) | Pass 2 Verification | Replacement (`BP`) |
| --- | --- | --- | --- | --- |
| Anti-Pattern | `BLOCK` | `UseCors`/`UseAuthentication`/`UseAuthorization`/`UseRateLimiter`/`UseOutputCache` before `UseRouting`; `UseOutputCache` before `UseCors`; deprecated `KnownNetworks` (`ASPDEPR005`); cleared proxy lists without CIDR allowlist | Trace exact registration sequence in `Program.cs`; inspect `.NET 10` TFM | Canonical middleware order; `options.KnownIPNetworks.Add(IPNetwork.Parse(...))` + explicit `ForwardLimit` |
| Anti-Pattern | `BLOCK` | Scoped `DbContext`/service in convention middleware constructor (captive singleton) or `internal static` mutable middleware config | Check if type implements `IMiddleware` (scoped factory-activated) vs. convention middleware | Implement `IMiddleware` with `IOptions<T>`, or inject scoped services in `InvokeAsync` method args |
| Anti-Pattern | `BLOCK` | `StreamReader.ReadToEnd`, `HttpContext` captured in `Task.Run`/`Task.WhenAll`, or fire-and-forget `_ = Task.Run(...)` using scoped services | Check `AllowSynchronousIO`, closure captures, and shutdown handling | Async `PipeReader`/stream reads; copy scalars before parallel tasks; use bounded `Channel<T>` + `BackgroundService` + `IServiceScopeFactory` |
| Anti-Pattern | `BLOCK` | `[UnconditionalSuppressMessage]` hiding `IL2026`/`IL3050`, `Scrutor.Scan`/`Carter`/`Newtonsoft.Json` in `<PublishAot>true</PublishAot>`, or EF Core shipped under Native AOT | Confirm `.csproj` has `<PublishAot>true</PublishAot>` or `<PublishTrimmed>true</PublishTrimmed>` | Treat `IL2026`/`IL3050`/`IL2070` as errors; use `Immediate.Apis`/`Mediator`/`Mapperly`/`Dapper.AOT` |
| Anti-Pattern | `BLOCK` | Writing headers/status after `next(ctx)` without checking `Response.HasStarted`; `[DisableRequestSizeLimit]` on compressed/public routes; `CreateSlimBuilder` exposed without TLS | Inspect ingress config for TLS termination and check `RequestDecompression` caps | Guard with `if (!ctx.Response.HasStarted)`; enforce `[RequestSizeLimit]`; configure TLS or `UseKestrelHttpsConfiguration` |

### Minimal Bad -> Good Diff (Original `.NET 10` Example)

```diff
- app.UseAuthentication();
- app.UseCors();
- app.UseRouting();
- builder.Services.Configure<ForwardedHeadersOptions>(o => o.KnownNetworks.Clear());
+ builder.Services.Configure<ForwardedHeadersOptions>(o =>
+ {
+     o.KnownIPNetworks.Add(System.Net.IPNetwork.Parse("10.0.0.0/8"));
+     o.ForwardLimit = 1;
+ });
+ app.UseForwardedHeaders();
+ app.UseRouting();
+ app.UseCors("AppPolicy");
+ app.UseAuthentication();
+ app.UseAuthorization();
+ app.UseRateLimiter();
```

## 3. Conditional Boundary Checks (`CP-XX`)

- **`FastEndpoints` / `Immediate.Apis`**: Flag as `INFO` on tiny `<20`-endpoint services where vanilla Minimal APIs + `MapGroup` suffice; acceptable `[+]` on 30+ endpoint APIs needing REPR slices or zero-reflection AOT.
- **`Wolverine.Http`**: Flag as `CONCERNS` if used under strict Native AOT without pre-generated code discipline or if team does not already use Wolverine messaging.
- **`Carter`**: Flag as `BLOCK` if `<PublishAot>true</PublishAot>` is enabled (`DependencyContext` reflection scanning) or if referencing unpinned `main` targeting newer-than-`.NET 10` TFMs.
- **`<InvariantGlobalization>true</InvariantGlobalization>`**: Flag as `CONCERNS` if the app formats localized dates/currencies or runs culture-sensitive casing comparisons.
- **`Pure.DI`**: Flag as `INFO` if standard `IServiceCollection` meets startup/AOT needs and third-party libraries expect dynamic registration.

## 4. Pass 2 False-Positive Filter Checklist

- `[ ]` Confirm `FallbackPolicy` is absent before filing for missing `.RequireAuthorization`.
- `[ ]` Confirm `MapOpenApi` is NOT wrapped in `if (app.Environment.IsDevelopment)` before filing.
- `[ ]` Confirm middleware is convention-based (singleton), NOT `IMiddleware` (scoped), before filing.
- `[ ]` Confirm TLS is NOT already terminated at a verified reverse proxy/ingress before filing on `CreateSlimBuilder`.
- `[ ]` Verify `.NET` TFM before flagging `.NET 10`-only APIs (`AddValidation`, `KnownIPNetworks`, `ASPDEPR005`).
