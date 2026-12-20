# 09. Normative Style Rules & Anti-Pattern Hardening Diffs (.NET 8--10)

Apply these RFC 2119 rules as a second-pass hardening sweep after feature logic
is complete. Target `.NET 8`, `.NET 9`, and `.NET 10` strictly.

## 1. Normative Rules (RFC 2119)

1. Endpoints **MUST** use `MapGroup`, `static` handlers, and `TypedResults`
   unions (`Results<Ok<T>, NotFound>`).
2. Mutating route groups **MUST** call `.RequireAuthorization(...)` or inherit a
   fail-closed `FallbackPolicy`.
3. Services on `.NET 10` **SHOULD** call `AddValidation()`, mark DTOs with
   `[ValidatableType]`, and set `JsonUnmappedMemberHandling.Disallow`.
4. Middleware order **MUST** run `UseForwardedHeaders` -> `UseExceptionHandler`
   -> `UseHsts` (non-Dev) -> `UseRouting` -> `UseCors` -> `UseAuthentication` ->
   `UseAuthorization` -> `UseAntiforgery` -> `UseRateLimiter` ->
   `UseRequestTimeouts` -> `UseOutputCache` -> `UseRequestDecompression` ->
   endpoints.
5. `.NET 10` apps **MUST** configure `KnownIPNetworks` with
   `System.Net.IPNetwork` instead of obsolete `KnownNetworks` (`ASPDEPR005`).
6. Custom middleware with scoped services **MUST** implement `IMiddleware`.
7. Post-`next` middleware **MUST** check `!context.Response.HasStarted` (or use
   `Response.OnStarting`) before mutating status codes or headers.
8. Handlers **MUST** read bodies asynchronously (`DeserializeAsync` /
   `PipeReader`) and forward `CancellationToken`.
9. Native AOT services **MUST** use `CreateSlimBuilder` (with explicit TLS
   decision), RDG, `JsonSerializerContext`, and
   `EnableConfigurationBindingGenerator`.
10. Teams **MUST NOT** silence `IL2026`, `IL3050`, or `IL2070` with blanket
    `[UnconditionalSuppressMessage]` attributes.
11. `MapOpenApi`, Swagger UI, and Scalar UI **MUST** stay gated behind
    `IsDevelopment()` or `.RequireAuthorization(...)`.
12. `ProblemDetails` **MUST** set explicit status codes, strip `Detail` outside
    Development, and populate `traceId` from `Activity.Current?.Id ??
    TraceIdentifier`.
13. Handlers and DTOs **MUST** avoid `null!`, `default!`, and `!.` suppressions;
    prefer `TypedResults`, `Try*`, or explicit result types.
14. Request/response DTOs **MUST** stay immutable (`sealed record`,
    `required init`, `IReadOnlyList<T>` / `ImmutableArray<T>`).
15. App endpoints, handlers, middleware, and validators **MUST** default to
    `internal sealed` (reserve `public` strictly for exported contracts).
16. Body/header parsing **SHOULD** prefer zero-copy `PipeReader`,
    `ReadOnlySpan<char>`, and `Utf8JsonReader` over full-body string copies.

## 2. Positive Replacement Table

| Preferred Idiom | Instead Of |
| --- | --- |
| `options.KnownIPNetworks.Add(IPNetwork.Parse(...))` | `options.KnownNetworks` (`ASPDEPR005`) |
| `IMiddleware` with `IOptions<T>` | Convention middleware injecting scoped `DbContext` |
| `Results<Ok<T>, NotFound>` on `static` handlers | Untyped `IResult` closures over mutable state |
| `AddValidation` + `[ValidatableType]` (`.NET 10`) | Reflection `ModelState` or exception-driven `400`s |
| `AddEndpointFilterFactory` parameter lookup | Positional `GetArgument<T>(0)` |
| `Activity.Current?.Id ?? ctx.TraceIdentifier` | Fake `Guid.NewGuid().ToString()` trace IDs |
| `JsonSerializer.DeserializeAsync` / `PipeReader` | `StreamReader.ReadToEnd()` sync reads |
| Bounded `Channel<T>` + `IServiceScopeFactory` | Fire-and-forget `_ = Task.Run(...)` capturing `DbContext` |
| `Immediate.Apis` / `Mediator` / `Mapperly` | Reflection scanning (`Scrutor.Scan`, `Carter`) in AOT |
| `UseKestrelHttpsConfiguration()` or trusted TLS ingress | Bare `CreateSlimBuilder` exposed over public HTTP |

## 3. High-Severity Hardening Diffs

### Group Auth, Error Status & Trace Correlation
```diff
- var group = app.MapGroup("/api/catalog");
- group.MapDelete("/{id:int}", DeleteAsync);
- return Results.Problem("Invalid SKU");
- ctx.ProblemDetails.Extensions["traceId"] = Guid.NewGuid().ToString();
+ var group = app.MapGroup("/api/catalog").RequireAuthorization("CatalogAdmin");
+ group.MapDelete("/{id:int:min(1)}", DeleteAsync);
+ return Results.Problem(detail: "Invalid SKU", statusCode: StatusCodes.Status400BadRequest);
+ ctx.ProblemDetails.Extensions["traceId"] = Activity.Current?.Id ?? ctx.HttpContext.TraceIdentifier;
```

### Captive Scoped DI & `Task.Run` Context Capture
```diff
- public class AuditMiddleware(AppDbContext db) { /* singleton ctor! */ }
- _ = Task.Run(() => db.SaveAuditAsync(httpContext.User.Identity!.Name!));
+ internal sealed class AuditMiddleware(AppDbContext db, IOptions<AuditOptions> opts) : IMiddleware
+ { public Task InvokeAsync(HttpContext ctx, RequestDelegate next) => next(ctx); }
+ await auditChannel.WriteAsync(new AuditItem(userId, action), ct);
```

### Post-`next` Header Mutation & Upload Limits
```diff
- app.Use(async (ctx, next) => { await next(ctx); ctx.Response.Headers["X-Processed"] = "1"; });
- [DisableRequestSizeLimit] app.MapPost("/upload", UploadAsync);
+ app.Use(async (ctx, next) => {
+     ctx.Response.OnStarting(() => { ctx.Response.Headers["X-Processed"] = "1"; return Task.CompletedTask; });
+     await next(ctx);
+ });
+ [RequestSizeLimit(2 * 1024 * 1024)] app.MapPost("/upload", UploadAsync);
```

## Checklist

- `[ ]` Zero `ASPDEPR005`, `ASP0016`/`19`/`22`/`23`/`24`, `IL2026`, `IL3050`, or `IL2070` findings.
- `[ ]` Zero unflagged `null!`/`default!`/`!.` operators or mutable `{ get; set; }` DTOs.
- `[ ]` Zero `public` concrete endpoint/handler/middleware classes unless intentionally exported.
