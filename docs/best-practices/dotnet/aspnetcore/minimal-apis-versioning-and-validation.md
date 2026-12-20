# Minimal APIs, Versioning, Validation & OpenAPI (<= .NET 10)

- **Domain**: `aspnetcore`
- **Target Scope**: ASP.NET Core Minimal APIs on `.NET 8`, `.NET 9`, and `.NET 10` (strictly excluding `.NET 11+` APIs/monikers)
- **Side**: Server-side ASP.NET Core C# (with C# contract implications)
- **Justification Rubric**: [Stage 3 Methodology](../../methodology.md) (5-Pillar Rubric: Correctness/Concurrency, Security, Performance/Memory, Maintainability/AOT, Ops/Licensing/Cost)
- **Primary Evidence**: `INV-001/01`, `INV-002/01`, `INV-002/03`, `INV-003/01`, `INV-003/03`, `INV-005/01`

## 1. Context & When to Apply

Apply this guide when designing, refactoring, or auditing HTTP JSON APIs in ASP.NET Core 8--10, especially when choosing between built-in Minimal APIs, REPR frameworks (`FastEndpoints`, `Immediate.Apis`, `Wolverine.Http`, `Carter`), validation engines (`.NET 10` `AddValidation()` vs. FluentValidation vs. endpoint filters), OpenAPI generation, and exception-to-ProblemDetails mapping.

**Version & Licensing Notes**:
- All patterns target `.NET 8`--`.NET 10`. Built-in `AddValidation()` and `Microsoft.OpenApi` v2 require `.NET 10`; `AddOpenApi()`/`MapOpenApi()` require `.NET 9+`. Upstream `.NET 11` targets in `dotnet/eShop`, `FastEndpoints`, `Wolverine`, `Carter`, and `Immediate.Apis` are excluded.
- `Asp.Versioning.Http`, `FastEndpoints`, `Immediate.Apis`, `Wolverine.Http`, and `Carter` are MIT-licensed. Verify pinned versions of third-party mediator/mapper packages (for example, newer commercial terms on upstream MediatR/AutoMapper noted in `INV-005/01` P02).

## 2. Decision & Justification Matrix ([+] vs. [ ] vs. [-])

| ID | Status | Pattern | Primary Pillar Driver | Evidence / Counter-Evidence |
| --- | --- | --- | --- | --- |
| BP-01 | `[+]` | `MapGroup` + Static Handlers + `TypedResults` Unions + Group AuthZ | Correctness, Security, Maintainability/AOT | `eShop` `CatalogApi.cs`, `TodoApp` `TodoApi.cs`, `CleanArchitecture` `TodoItems.cs` (`INV-001/01` P01/P07, `INV-005/01` P04) |
| BP-02 | `[+]` | `.NET 10` `AddValidation()` + `[ValidatableType]` + `JsonUnmappedMemberHandling.Disallow` | Security, Performance, AOT | `AspNetCore.Docs` `validation.md` & `MinApiIproblemDetailsService` (`INV-002/01` P01, `INV-003/03` P04) |
| BP-03 | `[+]` | `AddOpenApi()` + DI `IOpenApiDocumentTransformer` (Env/Auth Gated) | Security, Maintainability/AOT | `AspNetCore.Docs` `WebMinOpenApi` (`INV-002/01` P03, `INV-003/03` P03) |
| BP-04 | `[+]` | `AddProblemDetails()` + `IExceptionHandler` + `.NET 10` `SuppressDiagnosticsCallback` | Security, Correctness, Ops | `AspNetCore.Docs` `CustomExceptionHandler.cs` (`INV-002/01` P05) |
| BP-05 | `[+]` | `Asp.Versioning.Http` Explicit `NewVersionedApi` + `ReportApiVersions` | Maintainability, Ops | `eShop` `CatalogApi.cs` (`INV-001/01` P01), `INV-005/04` P09 |
| BP-06 | `[+]` | `IEndpointFilterFactory` (Type-Safe) Over Positional Filters | Correctness, Performance, AOT | `AspNetCore.Docs` `ToDoIsValidFilter.cs` & `Filters/Program.cs` (`INV-002/01` P02, `INV-003/01` P05) |
| CP-01 | `[ ]` | `FastEndpoints` or `Immediate.Apis` Source-Gen REPR Frameworks | Maintainability, AOT vs. Lock-in | `FastEndpoints` `FluentValidationEndpoint.cs`, `Immediate.Apis` `Get.cs`/`Post.cs` (`INV-002/03` P01, `INV-003/03` P05/P06) |
| CP-02 | `[ ]` | `Wolverine.Http` Compound Handlers (`LoadAsync` + `ProblemDetails`) | Maintainability, Ops vs. Runtime Code-Gen | `WolverineWebApi` `CompoundHandlerOpenApiEndpoints.cs`, `ProblemDetailsUsage.cs` (`INV-002/03` P04/P05, `INV-003/01` P08) |
| CP-03 | `[ ]` | `Carter` `ICarterModule` Route Modularization | Maintainability vs. Reflection/AOT | `Carter` `ActorsModule.cs` (`INV-002/03` P03, `INV-003/03` matrix) |
| AP-01 | `[-]` | Missing `.RequireAuthorization()` on Mutating Route Groups | Security (Broken Access Control) | `eShop` `CatalogApi.cs` L100-L117, `Carter` `ActorsModule.cs` (`INV-001/01` P01, `INV-002/03` P03) |
| AP-02 | `[-]` | Returning `Results.Problem(msg)` Without Status Code or Fake `traceId` | Correctness, Security, Ops | `ToDoIsValidFilter.cs`, `MinApiIproblemDetailsService` (`INV-002/01` P01/P02, `INV-003/01` P05) |
| AP-03 | `[-]` | Positional `GetArgument<T>(0)` & Raw String Log Interpolation | Correctness, Security (Log Injection) | `ToDoIsValidFilter.cs` (`INV-002/01` P02, `INV-003/01` P05) |
| AP-04 | `[-]` | Unbounded `MapOpenApi()` in Production & Missing Pagination/Batch Caps | Security (Info Disclosure / DoS) | `TodoApp` `Program.cs` L58, `eShop` `CatalogApi.cs` (`INV-001/01` P01/P07) |
| AP-05 | `[-]` | Unmapped JSON Allowed, Cross-Assembly Silent Skip & Exception-Driven 400s | Correctness, Security, Performance | `validation.md` L46/L70/L90, `ValidationBehaviour.cs` (`INV-002/01` P01, `INV-005/01` P03) |

## 3. Recommended Best Practices ([+]) & Conditional Patterns ([ ])

### BP-01: `MapGroup` + Static Handlers + `TypedResults` Unions + Group AuthZ

- **Why Best Practice**:
  1. *Correctness & Concurrency*: Static handler methods cannot accidentally capture mutable closure state across requests. `Results<Ok<T>, NotFound, BadRequest<ProblemDetails>>` enforces compile-time agreement between returned HTTP codes and OpenAPI schemas.
  2. *Security*: Calling `.RequireAuthorization()` (plus `.RequireRateLimiting(...)`) on the `RouteGroupBuilder` establishes fail-closed defaults so newly added write endpoints inherit auth automatically.
  3. *Performance & Memory*: Avoids MVC controller activation, filter dictionaries, and `ActionResult` reflection dispatch.
  4. *Maintainability & AOT*: Works cleanly with `.NET 8--10` Request Delegate Generator (RDG) and Native AOT with zero third-party lock-in.
  5. *Ops, Licensing & Cost*: MIT first-party ASP.NET Core; lower CPU/RAM per RPS than controller pipelines.
- **Why Not Alternatives**: MVC Controllers are unsupported in Native AOT (`native-aot.md` L55) and encourage monolithic 800-line classes mixing concerns. Returning untyped `IResult` forfeits compile-time response contract checking and requires redundant `.Produces<T>()` metadata.

```csharp
public static class OrderEndpoints
{
    public static RouteGroupBuilder MapOrders(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/orders")
            .WithTags("Orders")
            .RequireAuthorization("OrdersAccess")
            .RequireRateLimiting("PerUser");

        group.MapGet("/{id:int}", GetByIdAsync);
        group.MapPost("/", CreateAsync);
        return group;
    }

    private static async Task<Results<Ok<OrderDto>, NotFound>> GetByIdAsync(
        int id, IOrderStore store, CancellationToken ct)
    {
        var order = await store.FindOwnedAsync(id, ct);
        return order is null ? TypedResults.NotFound() : TypedResults.Ok(order);
    }

    private static async Task<Created<OrderDto>> CreateAsync(
        CreateOrderRequest request, IOrderStore store, CancellationToken ct)
    {
        var created = await store.CreateAsync(request, ct);
        return TypedResults.Created($"/api/orders/{created.Id}", created);
    }
}
```

### BP-02: `.NET 10` `AddValidation()` + `[ValidatableType]` + `JsonUnmappedMemberHandling.Disallow`

- **Why Best Practice**:
  1. *Correctness & Concurrency*: Source-generated validation runs deterministically before the handler without mutable `ModelState` bags. Explicit `[ValidatableType]` catches nested graphs and records.
  2. *Security*: Pairing `AddValidation()` with `JsonUnmappedMemberHandling.Disallow` blocks unexpected/mass-assignment fields that `AddValidation()` silently ignores by default (`validation.md` L46).
  3. *Performance & Memory*: Zero runtime reflection; eliminates exception allocations for routine 400 validation errors.
  4. *Maintainability & AOT*: First-party, Native AOT/trim-safe on `.NET 10` without external packages.
  5. *Ops, Licensing & Cost*: Emits consistent RFC 9457/7807 `ValidationProblem` responses with zero extra licensing cost.
- **Why Not Alternatives**: Legacy MVC `ModelState` relies on runtime reflection (breaks AOT). Third-party validation libraries add dependencies when simple DataAnnotations or `IValidatableObject` rules suffice. Note: for `.NET 10` nullable value-type parameter validation edge cases (`validation.md` L90) and cross-assembly DTOs (`validation.md` L70), enforce explicit guards and integration tests for invalid payloads.

```csharp
var builder = WebApplication.CreateSlimBuilder(args);

builder.Services.AddValidation();
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
    options.SerializerOptions.TypeInfoResolverChain.Insert(0, ApiJsonContext.Default);
});

[ValidatableType]
public sealed record CreateOrderRequest(
    [property: Required, StringLength(64, MinimumLength = 2)] string Sku,
    [property: Range(1, 500)] int Quantity);

[JsonSerializable(typeof(CreateOrderRequest))]
internal partial class ApiJsonContext : JsonSerializerContext;
```

### BP-03: `AddOpenApi()` + DI `IOpenApiDocumentTransformer` (Env/Auth Gated)

- **Why Best Practice**:
  1. *Correctness & Concurrency*: Reflects actual `TypedResults` and route metadata; `.NET 10` defaults to OpenAPI 3.1 (`Microsoft.OpenApi` v2) and supports YAML output.
  2. *Security*: Gating `MapOpenApi()` behind `IsDevelopment()` (or `.RequireAuthorization()` in internal staging) avoids leaking internal routes and schemas to anonymous attackers. Document transformers attach Bearer schemes cleanly without hardcoding secrets.
  3. *Performance & Memory*: Supports build-time document generation via `Microsoft.Extensions.ApiDescription.Server` so production serves zero runtime generation cost.
  4. *Maintainability & AOT*: Native AOT friendly and DI-aware via `sealed` `IOpenApiDocumentTransformer` classes using primary constructors.
  5. *Ops, Licensing & Cost*: Replaces unmaintained/third-party Swashbuckle dependencies with MIT first-party support.
- **Why Not Alternatives**: Legacy Swashbuckle relies heavily on reflection, slows Native AOT adoption, and has historically lagged `Microsoft.OpenApi` major updates (note `eShop` `Directory.Build.props` L14 suppressing `NU1608` on mismatched OpenAPI versions).

```csharp
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer<BearerSchemeTransformer>();
});

var app = builder.Build();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi(); // Prefer build-time generation for production Native AOT.
}

internal sealed class BearerSchemeTransformer(IAuthenticationSchemeProvider schemes)
    : IOpenApiDocumentTransformer
{
    public async Task TransformAsync(
        OpenApiDocument doc, OpenApiDocumentTransformerContext ctx, CancellationToken ct)
    {
        if ((await schemes.GetAllSchemesAsync()).Any(s => s.Name == "Bearer"))
        {
            doc.Components ??= new OpenApiComponents();
            doc.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
            doc.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                In = ParameterLocation.Header,
                BearerFormat = "JWT"
            };
        }
    }
}
```

### BP-04: `AddProblemDetails()` + `IExceptionHandler` + `.NET 10` `SuppressDiagnosticsCallback`

- **Why Best Practice**:
  1. *Correctness & Concurrency*: Ordered `IExceptionHandler` chain returns `ValueTask<bool>` (`true` = handled, `false` = fall through) with full `CancellationToken` support.
  2. *Security*: Prevents CWE-209 by stripping raw `exception.Message` and stack traces outside Development while returning real correlation IDs (`Activity.Current?.Id ?? ctx.TraceIdentifier`).
  3. *Performance & Memory*: `ValueTask<bool>` avoids task allocations on synchronous fast paths.
  4. *Maintainability & AOT*: Centralizes error formatting (SRP) instead of repeating `try/catch` blocks inside every endpoint.
  5. *Ops, Licensing & Cost*: `.NET 10` suppresses duplicate error logs when `TryHandleAsync` returns `true` (customizable via `SuppressDiagnosticsCallback`), cutting log-ingestion bills for expected domain errors.
- **Why Not Alternatives**: Inline `try/catch` blocks across endpoints drift in status codes and risk leaking stack traces. Leaving `app.UseDeveloperExceptionPage()` unguarded leaks source paths and environment internals.

```csharp
builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = ctx =>
    {
        ctx.ProblemDetails.Extensions["traceId"] =
            Activity.Current?.Id ?? ctx.HttpContext.TraceIdentifier;
        if (!builder.Environment.IsDevelopment())
        {
            ctx.ProblemDetails.Detail = null;
        }
    };
});
builder.Services.AddExceptionHandler<DomainExceptionHandler>();

internal sealed class DomainExceptionHandler(ILogger<DomainExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken ct)
    {
        if (exception is not InvalidOperationException)
        {
            return false;
        }

        logger.LogWarning(exception, "Handled domain conflict for {TraceId}", httpContext.TraceIdentifier);
        httpContext.Response.StatusCode = StatusCodes.Status409Conflict;
        await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = StatusCodes.Status409Conflict,
            Title = "Request conflicts with current resource state."
        }, ct);
        return true;
    }
}
```

### BP-05: `Asp.Versioning.Http` Explicit `NewVersionedApi` + `ReportApiVersions`

- **Why Best Practice**:
  1. *Correctness & Concurrency*: Explicit version sets prevent accidental route collisions when `v1` and `v2` share a path prefix.
  2. *Security*: Keeps legacy versions clearly isolated so deprecated endpoints can carry targeted monitoring, deprecation headers, and retirement schedules.
  3. *Performance & Memory*: Zero per-request reflection beyond standard endpoint routing metadata.
  4. *Maintainability & AOT*: Pairs cleanly with `MapGroup` and static handlers (`INV-001/01` P01).
  5. *Ops, Licensing & Cost*: MIT licensed; `ReportApiVersions = true` advertises `api-supported-versions` and `api-deprecated-versions` automatically (see [`api-versioning-deprecation-and-client-testing.md`](../httpclient/api-versioning-deprecation-and-client-testing.md)).
- **Why Not Alternatives**: Ad-hoc URL strings (`/api/v1-new/...`) lack standardized version negotiation, sunset reporting, and OpenAPI multi-document alignment.

```csharp
var vApi = app.NewVersionedApi("Orders");
var v1 = vApi.MapGroup("/api/orders").HasDeprecatedApiVersion(1, 0).RequireAuthorization();
var v2 = vApi.MapGroup("/api/orders").HasApiVersion(2, 0).RequireAuthorization();

v1.MapGet("/{id:int}", GetOrderV1Async).WithName("GetOrderV1");
v2.MapGet("/{id:int}", GetOrderV2Async).WithName("GetOrderV2");
```

### BP-06: `IEndpointFilterFactory` (Type-Safe) Over Positional Filters

- **Why Best Practice**:
  1. *Correctness & Concurrency*: Inspects `MethodInfo.GetParameters()` once at startup to locate the target DTO index rather than hardcoding `GetArgument<T>(0)`, so parameter reordering never causes runtime `InvalidCastException`.
  2. *Security*: Explicitly passes `statusCode: StatusCodes.Status400BadRequest` on `Results.ValidationProblem` / `Results.Problem` and uses structured logging templates.
  3. *Performance & Memory*: `ValueTask<object?>` avoids allocations on short-circuit; parameter discovery runs once at route build time.
  4. *Maintainability & AOT*: Composes per route or per `RouteGroupBuilder` with zero global middleware pollution.
  5. *Ops, Licensing & Cost*: Built into ASP.NET Core since `.NET 7`.
- **Why Not Alternatives**: Global middleware runs before model binding and lacks typed DTO access; positional `GetArgument<T>(0)` silently breaks on refactors.

```csharp
public static RouteHandlerBuilder AddPayloadGuard<T>(
    this RouteHandlerBuilder builder, Func<T, string?> validate)
{
    return builder.AddEndpointFilterFactory((factoryCtx, next) =>
    {
        var idx = Array.FindIndex(
            factoryCtx.MethodInfo.GetParameters(),
            p => typeof(T).IsAssignableFrom(p.ParameterType));

        if (idx < 0)
        {
            return next;
        }

        return ctx =>
        {
            var arg = ctx.GetArgument<T>(idx);
            var error = arg is null ? "Payload is required." : validate(arg);
            if (error is not null)
            {
                return ValueTask.FromResult<object?>(
                    Results.Problem(detail: error, statusCode: StatusCodes.Status400BadRequest));
            }
            return next(ctx);
        };
    });
}
```

### CP-01: `FastEndpoints` or `Immediate.Apis` Source-Gen REPR Frameworks

- **Apply Only When**: Building medium-to-large APIs (30+ endpoints) where teams want strict single-file Request-Endpoint-Response vertical slices, built-in FluentValidation / pre-processors (`FastEndpoints`), or zero-reflection static `[MapGet]` + `TransformResult` (`Immediate.Apis`) with Native AOT compatibility.
- **Do NOT Apply When**: Building small/medium microservices (< 20 endpoints) where plain Minimal APIs + `MapGroup` + `AddValidation()` deliver lower dependency footprint and zero framework lock-in, or when team standardization prioritizes vanilla ASP.NET Core docs/tooling.
- **Why Conditional**: Both frameworks are MIT-licensed and Native AOT compatible (`FastEndpoints` `IsAotCompatible=true`; `Immediate.Apis` emits compile-time `MapGet` calls with analyzers catching duplicate routes or invalid `[Authorize]`), yet they impose opinionated abstractions and migration cost back to plain Minimal APIs. Remember with `FastEndpoints` SSE endpoints to register `[JsonSerializable(typeof(T))]` manually (`INV-002/03` P02 L12).

```csharp
// Minimal Immediate.Apis-style vertical slice (original illustrative example)
[Handler]
[MapGet("/api/items/{id:int}")]
[Authorize]
public static partial class GetItemEndpoint
{
    public sealed record Query(int Id);
    public sealed record ItemDto(int Id, string Name);

    internal static Results<Ok<ItemDto>, NotFound> TransformResult(ItemDto? item) =>
        item is null ? TypedResults.NotFound() : TypedResults.Ok(item);

    private static ValueTask<ItemDto?> Handle(Query query, IItemStore store, CancellationToken ct) =>
        store.FindAsync(query.Id, ct);
}
```

### CP-02: `Wolverine.Http` Compound Handlers (`LoadAsync` + `ProblemDetails`)

- **Apply Only When**: The service already adopts Wolverine for durable messaging, transactional outbox, or Marten/EF Core integration and wants HTTP endpoints and message handlers sharing the same `Validate`/`Before`/`Handle` convention (`INV-002/03` P04/P05).
- **Do NOT Apply When**: Strict Native AOT single-file trimming is mandatory without pre-generated code discipline, or when teams dislike implicit convention-based method names (`Load`, `Validate`, `Before`, `After`) because of onboarding/debugging friction.
- **Why Conditional**: `Wolverine.Http` cuts controller/MediatR ceremony sharply and surfaces `ProblemDetails` directly as control flow, keeping business logic trivially unit-testable. However, convention-based Roslyn code generation is less explicit than plain Minimal APIs and trades startup code-gen discipline for conciseness. Never bind untrusted headers like `x-tenant` as authoritative tenant identity without verifying against authenticated claims (`CompoundHandlerOpenApiEndpoints.cs` L42).

```csharp
public static class UpdateOrderEndpoint
{
    public static ProblemDetails Validate(UpdateOrderRequest req) =>
        req.Quantity <= 0
            ? new ProblemDetails { Status = 400, Detail = "Quantity must be positive." }
            : WolverineContinue.NoProblems;

    [Authorize]
    [WolverinePost("/api/orders/update")]
    public static OrderUpdated Handle(UpdateOrderRequest req) => new(req.OrderId, req.Quantity);
}
```

### CP-03: `Carter` `ICarterModule` Route Modularization

- **Apply Only When**: Maintaining existing `.NET 8--10` Minimal API apps already standardized on Carter 8.x--10.x that value auto-discovered `ICarterModule` files paired with FluentValidation `req.Validate<T>()`.
- **Do NOT Apply When**: Starting greenfield `.NET 10` services, targeting Native AOT/trimming (`Carter` uses `DependencyContext` reflection scanning per `INV-003/03`), or pulling unpinned `main` (`src/Carter/Carter.csproj` targets `net11.0`, outside the `.NET 10` cap).
- **Why Conditional**: `ICarterModule` is a thin convenience wrapper over Minimal APIs, easily replaced today by `IEndpointRouteBuilder` extension methods plus `MapGroup` and `AddValidation()` with zero reflection or third-party coupling.

```csharp
// Pin Carter 8.x-10.x for .NET <= 10; prefer native MapGroup extension methods on new apps.
public sealed class HealthModule : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/widgets").RequireAuthorization();
        group.MapGet("/{id:int}", (int id) => TypedResults.Ok(new { id }));
    }
}
```

## 4. Non-Best-Practices & Anti-Patterns ([-])

### AP-01: Missing `.RequireAuthorization()` on Mutating Route Groups

- **What It Looks Like**: Registering `POST`/`PUT`/`DELETE` Minimal API routes without group-level `.RequireAuthorization()` or a global `FallbackPolicy`, relying on individual developers to remember auth per route.
- **Why It Is a Bad Practice**: Violates Security (OWASP A01 Broken Access Control). Static analysis found `dotnet/eShop` `src/Catalog.API/Apis/CatalogApi.cs` L100-L117 registering mutating routes without `.RequireAuthorization()` on the group (`INV-001/01` P01) and `Carter` `ActorsModule.cs` omitting auth on `PUT /actors/{id}` (`INV-002/03` P03). A single forgotten endpoint exposes unauthenticated writes.
- **Replace With**: Apply `.RequireAuthorization(...)` on every `RouteGroupBuilder` (BP-01) and/or configure `AuthorizationOptions.FallbackPolicy` so endpoints fail closed and require explicit `.AllowAnonymous()`.

### AP-02: Returning `Results.Problem(msg)` Without Status Code or Fake `traceId`

- **What It Looks Like**: Returning `Results.Problem("Invalid input")` (which defaults to HTTP `500`), or assigning `Guid.NewGuid().ToString()` to `ProblemDetails.Extensions["traceId"]`.
- **Why It Is a Bad Practice**: Violates Correctness and Ops/Observability. Clients and circuit breakers treat `500` as server faults triggering pointless retries and alerts. Fake GUID trace IDs break correlation with OpenTelemetry/W3C `traceparent` logs (`AspNetCore.Docs` `MinApiIproblemDetailsService/Program.cs` L14 and `ToDoIsValidFilter.cs` in `INV-002/01` P01/P02; `Filters/Program.cs` in `INV-003/01` P05).
- **Replace With**: Always pass explicit `statusCode: StatusCodes.Status400BadRequest` (or `Results.ValidationProblem(...)`) and populate `traceId` from `Activity.Current?.Id ?? ctx.HttpContext.TraceIdentifier` (BP-04).

### AP-03: Positional `GetArgument<T>(0)` & Raw String Log Interpolation

- **What It Looks Like**: Extracting DTOs via `efiContext.GetArgument<Todo>(0)` inside endpoint filters and calling `_logger.LogWarning(validationError)` with user-influenced text.
- **Why It Is a Bad Practice**: Violates Correctness and Security. Reordering handler parameters silently throws `InvalidCastException` at runtime; passing unescaped user strings directly as log message templates causes format-string errors (`{` characters) and log-injection risk (`ToDoIsValidFilter.cs`, `INV-002/01` P02).
- **Replace With**: Use `.NET 10` `AddValidation()` (BP-02) or type-safe `AddEndpointFilterFactory` (BP-06) with structured templates (`_logger.LogWarning("Validation failed: {Reason}", reason)`).

### AP-04: Unbounded `MapOpenApi()` in Production & Missing Pagination/Batch Caps

- **What It Looks Like**: Calling `app.MapOpenApi()` outside `if (app.Environment.IsDevelopment())` without auth, and accepting unbounded `pageSize` or `ids[]` query arrays.
- **Why It Is a Bad Practice**: Violates Security (information disclosure and DoS/OOM). Observed in `davidfowl/TodoApp` `Todo.Api/Program.cs` L58 (`app.MapOpenApi()` unconditional, `INV-001/01` P07) and `dotnet/eShop` `CatalogApi.cs` lacking upper bounds on `pageSize` / batch `ids` (`INV-001/01` P01). Unbounded queries exhaust database memory and connection pools.
- **Replace With**: Gate `MapOpenApi()` to Development or require authorization (BP-03), clamp `pageSize = Math.Clamp(pageSize, 1, 100)`, and reject batch `ids.Length > 100` with `400 Bad Request`.

### AP-05: Unmapped JSON Allowed, Cross-Assembly Silent Skip & Exception-Driven 400s

- **What It Looks Like**: Enabling `AddValidation()` while leaving default `JsonUnmappedMemberHandling.Skip`, defining DTOs in a separate class library without `[ValidatableType]`/cross-assembly metadata, or throwing `ValidationException` on every invalid user payload in high-throughput APIs.
- **Why It Is a Bad Practice**: Violates Correctness, Security, and Performance. `validation.md` L46/L70/L90 warns that unmapped properties are ignored and cross-assembly validation silently skips without throwing at runtime (`INV-002/01` P01). Throwing exceptions for routine 4xx errors incurs stack-trace CPU/GC churn (`ValidationBehaviour.cs`, `INV-005/01` P03).
- **Replace With**: Set `JsonUnmappedMemberHandling.Disallow` (BP-02), verify invalid-payload integration tests cover cross-assembly DTOs, and return `TypedResults.ValidationProblem` / `ErrorOr<T>` instead of throwing exceptions for expected validation failures.

## 5. Production Hardening & Review Checklist

- `[ ]` Every `RouteGroupBuilder` sets explicit `.RequireAuthorization()` (or global `FallbackPolicy` fails closed); `.AllowAnonymous()` is intentional and reviewed.
- `[ ]` Handlers are `static`, accept `CancellationToken`, and declare `Results<...>` unions instead of untyped `IResult` where feasible.
- `[ ]` `.NET 10` services call `AddValidation()`, annotate root/nested models with `[ValidatableType]`, and test invalid payloads (including nullable value types and cross-assembly DTOs).
- `[ ]` `JsonSerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow` is evaluated for strict write contracts.
- `[ ]` `pageSize` and batch `ids[]` query parameters enforce hard server-side upper bounds.
- `[ ]` `MapOpenApi()` is restricted to Development (or authorized) and never leaks production topology anonymously; build-time generation is preferred for Native AOT.
- `[ ]` `AddProblemDetails()` uses `Activity.Current?.Id ?? TraceIdentifier` (never `Guid.NewGuid()`) and nulls `Detail` outside Development.
- `[ ]` `IExceptionHandler` returns explicit 4xx/5xx status codes and logs structured exceptions internally without leaking `exception.Message` to callers.
- `[ ]` `Asp.Versioning.Http` sets `ReportApiVersions = true` and `AssumeDefaultVersionWhenUnspecified = false`.
- `[ ]` All third-party endpoint frameworks (`FastEndpoints`, `Wolverine.Http`, `Carter`) are pinned to `.NET <= 10`-compatible versions with verified licenses.

## 6. Source Citations

- Rubric & Stage 4 handoff: [`../methodology.md`](../../methodology.md)
- `INV-001` REST & Minimal APIs (`eShop`, `TodoApp`): `INV-001/01` (`01-rest-minimal-apis-and-sse.md`)
- `INV-002` Official ASP.NET Core `<= .NET 10` APIs: `INV-002/01` (`01-official-aspnetcore-net10-apis-and-best-practices.md`)
- `INV-002` Code-Simplifying & Fluent Frameworks: `INV-002/03` (`03-code-simplifying-and-fluent-frameworks.md`)
- `INV-003` Middleware & Pipelines: `INV-003/01` (`01-middleware-and-aspnet-pipelines.md`)
- `INV-003` Native AOT Ecosystem: `INV-003/03` (`03-native-aot-publish-and-ecosystem-support.md`)
- `INV-005` Design Patterns & SOLID: `INV-005/01` (`01-design-patterns-and-solid-in-aspnetcore.md`)
- `INV-005` Production Gaps & API Lifecycle: `INV-005/04` (`04-production-gaps-cost-observability-testing-and-lifecycle.md`)
