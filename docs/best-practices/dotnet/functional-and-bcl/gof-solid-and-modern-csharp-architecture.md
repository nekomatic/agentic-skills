# GoF, SOLID & Modern C# Architecture (<= .NET 10)

- **Domain**: `design-patterns-and-reactive`
- **Target Scope**: `.NET 8`, `.NET 9`, `.NET 10` (C# 12/13/14; no `.NET 11`-only APIs or monikers)
- **Side**: Server-side ASP.NET Core C# + C# Client-side (`DelegatingHandler`, typed `HttpClient`, `ResiliencePipeline`)
- **Justification Rubric**: [5-Pillar Methodology](../../methodology.md) (`Correctness/Concurrency`, `Security`, `Performance/Memory`, `Maintainability/AOT`, `Ops/Licensing/Cost`)
- **Primary Evidence**: `INV-005/01`, `INV-006/01`, `INV-007/01`, `INV-007/02`, `INV-010/03`

## 1. Context & When to Apply

Apply these practices when structuring ASP.NET Core applications, domain services, and C# HTTP clients using classic GoF patterns (Strategy, Decorator, State, Builder, Flyweight, Specification, Mediator, Proxy, Visitor) adapted to modern C# (`Keyed DI`, `record` + `switch`, `ObjectPool<T>`, `TimeProvider`, source generators, and `Options` validation).

**Core tension:** Textbook OOP GoF implementations often introduce reflection (`Scrutor.Scan`, `DispatchProxy`), mutable shared state (`Stateless` state machines), or accidental shallow copies (`record with`), breaking Native AOT, thread safety, or clarity. Modern C# and `.NET 8`--`.NET 10` replace much of that boilerplate natively.

## 2. Decision & Justification Matrix (`[+]` vs. `[ ]` vs. `[-]`)

| ID | Class | Pattern / Practice | Correctness | Security | Perf / Mem | Maint / AOT | Ops / License / Cost | Primary Evidence |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| `BP-01` | `[+]` | Keyed DI (`AddKeyedSingleton` / `[FromKeyedServices]`) | Type-safe dispatch | Explicit allowlist | O(1) lookup | Built-in, AOT-safe | Zero 3rd-party pkg | `INV-005/01` P05; `INV-006/01` P04 |
| `BP-02` | `[+]` | Fail-Fast Options (`IValidateOptions<T>` + `ValidateOnStart`) | Catches bad cfg early | Rejects empty secrets | Startup-only cost | AOT source-gen option | Stops broken rollouts | `INV-005/01` P06 |
| `BP-03` | `[+]` | `TimeProvider` & `IApplicationDbContext` Abstractions | Deterministic tests | Reliable token expiry | Zero alloc singleton | Built-in `.NET 8+` | Flake-free CI | `INV-005/01` P07 |
| `BP-04` | `[+]` | Client Facade + `DelegatingHandler` Decorator Chain | Composable HTTP cross-cut | Scoped auth headers | Reuses pooled handler | Standard `IHttpClientFactory` | Clean telemetry/retry | `INV-005/01` P08-P10 |
| `BP-05` | `[+]` | Exhaustive `switch` / `[Union]` Over Classic Visitor | Compiler checks cases | No unhandled branch | Zero virtual double-dispatch | Clean & AOT-safe | Easy evolution | `INV-006/01` P10; `INV-007/01` P03, P04 |
| `BP-06` | `[+]` | `ObjectPool<T>` + `IResettable` Flyweight | Resets state cleanly | Zero cross-tenant leak | Cuts GC/LOH churn | Built-in extensions | Lower pod RAM | `INV-006/01` P07 |
| `CP-01` | `[ ]` | Explicit `Scrutor.Decorate<T, TDec>()` (No `Scan`) | Clean decorator wrap | Single wiring point | Minimal delegate wrap | Explicit = AOT-friendly | MIT; watch `Scan` | `INV-005/01` P01; `INV-006/01` P05 |
| `CP-02` | `[ ]` | `Stateless` Hierarchical State Machine | Clear transitions | Guarded transitions | Low memory | Great for complex FSMs | **Not thread-safe!** | `INV-006/01` P01, P02 |
| `CP-03` | `[ ]` | Source-Generated `Mediator` / `Pure.DI` | Compile-time graph | No runtime scan | Zero-reflection speed | Native AOT safe | Extra generator step | `INV-006/01` P09; `INV-007/01` P09 |
| `CP-04` | `[ ]` | Vertical Slice vs. Clean / Hexagonal Architecture | Pick one boundary axis | Clear auth/domain edge | Minimal indirection (VSA) | Enforce with `ArchUnitNET` | Avoid mixing rules | `INV-010/03` Family C |
| `AP-01` | `[-]` | `Scrutor.Scan(...)` / `DispatchProxy` in Native AOT | Late missing-reg fail | Loads unexpected types | Startup scan + emit | Breaks trim / AOT | Silent runtime crash | `INV-005/01` P01; `INV-006/01` P05, P06 |
| `AP-02` | `[-]` | Treating `record with { ... }` as Deep Copy | Aliased mutable refs | Cross-request mutation | Looks immutable | Subtle state bugs | Data races in caches | `INV-006/01` (modern C# caveats) |
| `AP-03` | `[-]` | Sharing One `Stateless` `StateMachine` Across Threads | Corrupted state | Bypassed guards | Race under load | Hard-to-repro bugs | Auth/workflow drift | `INV-006/01` P01, P02 |
| `AP-04` | `[-]` | Direct `DateTime.UtcNow` / `new HttpClient()` in Services | Untestable & SNAT leak | Clock/TLS bugs | Socket exhaustion | Violates DIP | Flaky CI & outages | `INV-005/01` P07, P08 |
| `AP-05` | `[-]` | Premature Layering & Speculative Abstractions (Anti-YAGNI) | Traceability buried | Missed guards in glue | Extra wrappers/allocs | High ceremony/churn | Slow onboarding | `INV-010/03` Family C |

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### `BP-01` `[+]` Strategy & Factory via Native Keyed DI

- **Why Best Practice**: Replaces manual `Dictionary<string, Func<IStrategy>>` factories and service-locator anti-patterns with built-in `.NET 8+` keyed registrations (`AddKeyedSingleton`, `[FromKeyedServices]`). Ensures compile-time DI wiring (`Maintainability`), Native AOT compatibility, O(1) lookup (`Performance`), and explicit allowlisting of supported strategies (`Security`).
- **Why Not Alternatives**: Switching on reflection (`Type.GetType(userInput)`) enables type-injection risks and breaks trimming; custom factory wrappers add boilerplate with zero extra safety.

```csharp
// Original .NET 8-10 keyed DI strategy registration & consumption
builder.Services.AddKeyedSingleton<IPaymentGateway, StripeGateway>("stripe");
builder.Services.AddKeyedSingleton<IPaymentGateway, AdyenGateway>("adyen");

app.MapPost("/pay/{provider}", async (
    string provider,
    [FromServices] IServiceProvider sp,
    PaymentRequest req,
    CancellationToken ct) =>
{
    var gateway = sp.GetKeyedService<IPaymentGateway>(provider);
    return gateway is null
        ? Results.BadRequest("Unsupported payment provider.")
        : Results.Ok(await gateway.ChargeAsync(req, ct));
});
```

### `BP-02` `[+]` Options Pattern with `IValidateOptions<T>` & `ValidateOnStart()`

- **Why Best Practice**: Fails fast during host startup when required URLs, limits, or secret references are missing or malformed, instead of crashing mid-request hours later. Improves **Correctness**, **Security** (rejects empty signing keys or `http://` endpoints before accepting traffic), and **Ops** (failed Kubernetes readiness stops bad deployments immediately).
- **Why Not Alternatives**: Calling `config["MyKey"]!` lazily inside endpoints hides misconfiguration until that exact code path executes in production.

```csharp
// Original .NET 8-10 fail-fast options validation
builder.Services.AddOptions<WebhookOptions>()
    .BindConfiguration("Webhooks")
    .Validate(o => Uri.TryCreate(o.Endpoint, UriKind.Absolute, out var u) && u.Scheme == "https",
        "Webhook endpoint must be a valid HTTPS URI.")
    .Validate(o => o.Timeout > TimeSpan.Zero && o.Timeout <= TimeSpan.FromSeconds(30),
        "Timeout must be between 0s and 30s.")
    .ValidateOnStart();
```

### `BP-03` `[+]` `TimeProvider` & Lean ISP Abstractions

- **Why Best Practice**: Injecting `System.TimeProvider` (built into `.NET 8+`) lets production read `TimeProvider.System` with zero overhead while tests inject `FakeTimeProvider` for instant, deterministic expiry/retry/cron verification (`Correctness`/`Ops`). Lean ISP interfaces (e.g., `IApplicationDbContext`) decouple application handlers from concrete providers without hiding query composition.
- **Why Not Alternatives**: Static `DateTime.UtcNow` makes time-dependent security tests (JWT expiry, lockout windows) slow with `Task.Delay` and flaky on loaded CI runners.

### `BP-04` `[+]` Client Adapter Facade + `DelegatingHandler` Decorator Chain

- **Why Best Practice**: Stacks orthogonal HTTP client concerns (correlation ID, auth token injection, logging, `AddStandardResilienceHandler`) as a `DelegatingHandler` pipeline managed by `IHttpClientFactory`, wrapped behind a clean typed client facade. Pools `SocketsHttpHandler` safely (`Performance`), prevents header mutation across callers (`Correctness`/`Security`), and isolates external contracts (`Maintainability`).
- **Why Not Alternatives**: Subclassing a monolithic base client or mutating `DefaultRequestHeaders` per request causes data races and duplicates resilience code.

### `BP-05` `[+]` Exhaustive `switch` Pattern Matching (or `[Union]`) Over Visitor

- **Why Best Practice**: Closed `record` hierarchies (or source-generated `Dunet` `[Union]` types) paired with exhaustive `switch` expressions let the C# compiler flag unhandled variants at build time. Eliminates double-dispatch Visitor boilerplate (`Maintainability`), avoids heap/vtable indirection (`Performance`), and stays 100% Native AOT safe.
- **Why Not Alternatives**: Classic GoF `Accept(IVisitor)` forces modifying every visitor interface whenever a new node type is added and requires fragile boilerplate across all concrete subclasses.

```csharp
// Original C# 12+ exhaustive switch expression replacing Visitor
public abstract record PricingRule;
public sealed record FlatDiscount(decimal Amount) : PricingRule;
public sealed record PercentDiscount(decimal Rate) : PricingRule;

static decimal Apply(PricingRule rule, decimal subtotal) => rule switch
{
    FlatDiscount f => Math.Max(0m, subtotal - f.Amount),
    PercentDiscount p => subtotal * (1m - Math.Clamp(p.Rate, 0m, 1m)),
    _ => throw new UnreachableException($"Unhandled rule: {rule.GetType().Name}")
};
```

### `BP-06` `[+]` `ObjectPool<T>` + `IResettable` Flyweight

- **Why Best Practice**: Reuses expensive mutable scratch objects (`StringBuilder`, buffers, protocol parsers) through `ObjectPool<T>` and implements `IResettable.TryReset()` so state is **always** cleared before reuse. Cuts Gen0/LOH allocations (`Performance`) while preventing cross-request data leaks (`Security`).
- **Why Not Alternatives**: Renting mutable objects without resetting fields leaks prior tenants' request data into subsequent responses.

### `CP-01` `[ ]` Explicit `Scrutor.Decorate<TService, TDecorator>()`

- **Apply Only When**: Layering caching, logging, or metrics decorators cleanly over explicit DI interfaces where manual factory lambdas become repetitive.
- **Do NOT Apply When**: Using reflection assembly scanning (`Scrutor.Scan`) in Native AOT / trimmed apps (`AP-01`), or when simple constructor wrapping in 2 lines is clearer.
- **Why Conditional**: Explicit `Decorate<T, TDec>()` stays readable and keeps concrete types statically visible, whereas `Scan(...)` introduces trimming/AOT hazards and hidden registration order bugs.

### `CP-02` `[ ]` `Stateless` Hierarchical State Machine

- **Apply Only When**: Modeling complex domain workflows with nested sub-states, guard clauses, and async entry/exit hooks (`ActivateAsync`, `FireAsync`) scoped **per request or per aggregate instance**.
- **Do NOT Apply When**: Sharing a single `StateMachine` instance as a singleton across concurrent threads (`AP-03`), or when a 10-line `switch` expression suffices.
- **Why Conditional**: Vastly cleaner than nested `if/else` flags for 5+ state lifecycles, but `Stateless` is **not thread-safe** -- callers must serialize transitions (lock/actor/per-instance scope) and persist state externally.

### `CP-03` `[ ]` Source-Generated `Mediator` / `Pure.DI`

- **Apply Only When**: Applications needing CQRS pipeline behaviors or compile-time DI graphs under Native AOT / zero-reflection budgets (`INV-006/01` P09; `INV-007/01` P09).
- **Do NOT Apply When**: Simple CRUD APIs where calling an injected service directly from a Minimal API endpoint is clearer and has zero indirection.
- **Why Conditional**: Removes runtime reflection overhead and validates graphs at compile time, traded against indirection and extra build-time generator dependencies.

### `CP-04` `[ ]` Vertical Slice Architecture vs. Clean / Hexagonal Layered Architecture

- **Apply Only When**:
  - **Vertical Slice Architecture (VSA)**: Building feature-isolated Minimal APIs or CRUD/BFF services where minimizing cross-file churn and keeping endpoint, validator, DTO, and query together speeds delivery (`INV-010/03` Family C).
  - **Clean / Hexagonal Architecture**: Building rich, multi-delivery domains (shared by HTTP API, gRPC, workers, and CLI) with complex invariants that justify inward dependency inversion enforced by `TNG/ArchUnitNET`.
- **Do NOT Apply When**: Mixing conflicting VSA and Clean layer rules in the same assembly without automated `ArchUnitNET` boundary tests, or forcing 4--5 project layers onto simple data-centric services (`AP-05`).
- **Why Conditional**: Both styles preserve **Correctness**, **Security** (clear auth/domain boundaries), **Performance** (VSA avoids pass-through wrappers), **Maintainability/AOT**, and **Ops/Cost** -- **only** when applied deliberately to the right complexity tier without blending rules.

```text
// Vertical Slice layout (.NET 8-10 Minimal API -- low ceremony, co-located change axis)
src/Orders.Api/
  Features/
    CreateOrder/
      CreateOrderEndpoint.cs   // MapPost + TypedResults + AuthZ
      CreateOrderRequest.cs    // DataAnnotations / [ValidatableType]
      CreateOrderHandler.cs    // Direct DbContext / domain logic
  Infrastructure/
    OrdersDbContext.cs
```

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### `AP-01` `[-]` `Scrutor.Scan(...)` or `DispatchProxy` Under Native AOT

- **What It Looks Like**: Assembly-scanning DI registrations via `services.Scan(s => s.FromAssemblyOf<...>())` or generating runtime proxies via `DispatchProxy.Create<T, TProxy>()` (`INV-005/01` P01; `INV-006/01` P06).
- **Why It Is a Bad Practice**: Violates **Maintainability/AOT** and **Security** -- breaks IL trimming / Native AOT, slows cold starts, and can accidentally register unintended internal/test types.
- **Replace With**: Explicit registrations, Keyed DI (`BP-01`), source-generated `Mediator` / `Pure.DI` (`CP-03`), or compile-time `Decorate<T, TDec>()` (`CP-01`).

### `AP-02` `[-]` Assuming `record with { ... }` Performs a Deep Copy

- **What It Looks Like**: Cloning a `record` containing `List<string>`, `Dictionary<K, V>`, or mutable arrays via `var copy = original with { Name = "Updated" };` and mutating the collection.
- **Why It Is a Bad Practice**: Violates **Correctness** and **Security** -- `with` performs a **shallow copy**, so both records share the exact same mutable collection reference, causing cross-request corruption in caches or concurrent pipelines.
- **Replace With**: `ImmutableArray<T>` / `IReadOnlyList<T>` properties or explicit defensive collection cloning.

### `AP-03` `[-]` Sharing One `Stateless` `StateMachine` Across Threads

- **What It Looks Like**: Registering a `Stateless.StateMachine<TState, TTrigger>` as a DI singleton and firing triggers concurrently from HTTP requests (`INV-006/01` P01, P02).
- **Why It Is a Bad Practice**: Violates **Correctness** and **Security** -- unsynchronized mutations corrupt current state and bypass transition guards under concurrency.
- **Replace With**: Instantiate per request/scope using persisted entity state, or serialize access behind a `Channel<T>` mailbox actor / pessimistic DB lock.

### `AP-04` `[-]` Direct `DateTime.UtcNow` & `new HttpClient()` in Domain Code

- **What It Looks Like**: Calling `DateTime.UtcNow` or instantiating `new HttpClient()` inside services/handlers instead of injecting `TimeProvider` and `IHttpClientFactory`.
- **Why It Is a Bad Practice**: Violates **Correctness** (untestable time logic), **Performance** (SNAT/socket exhaustion), and **Maintainability** (violates DIP).
- **Replace With**: `TimeProvider` (`BP-03`) and typed `HttpClient` via `IHttpClientFactory` (`BP-04`).

### `AP-05` `[-]` Premature Layering & Speculative Abstraction Boilerplate (Violating Minimalism / YAGNI)

- **What It Looks Like**: Creating 5 separate class-library projects (`Core`, `Domain`, `Application`, `Contracts`, `Infrastructure`), single-implementation `IRepository<T>`/`IService` pass-through interfaces, and `MediatR` + `AutoMapper` glue around trivial CRUD endpoints with zero domain invariants -- echoing the complexity warnings in *The Grug Brained Developer* and *Choose Boring Technology* (`INV-010/03` Family C).
- **Why It Is a Bad Practice**: Violates **Maintainability** (scatters one feature edit across 6+ files), **Correctness** (hides control flow behind indirection), **Security** (easy to drop auth/validation guards across boilerplate layers), **Performance** (extra allocations and wrapper dispatches), and **Ops/Cost** (slow onboarding and excessive review burden).
- **Replace With**: Start with a single-project Vertical Slice layout (`CP-04`) using boring stdlib primitives (`MapGroup`, `TypedResults`, `DbContext`, `AddValidation()`), extracting Clean/Hexagonal layers only when real domain complexity or multiple delivery hosts demand it.

## 5. Production Hardening & Review Checklist

- [ ] Strategy dispatch uses Keyed DI or explicit `switch`, never `Type.GetType(untrustedInput)` (`BP-01`).
- [ ] All critical configuration sections enforce `IValidateOptions<T>` / `Validate()` + `ValidateOnStart()` (`BP-02`).
- [ ] Time-dependent logic injects `TimeProvider` rather than calling `DateTime.UtcNow` / `DateTime.Now` directly (`BP-03`).
- [ ] Outbound HTTP flows use typed facades with `DelegatingHandler` chains and `IHttpClientFactory` (`BP-04`).
- [ ] `record` DTOs/state objects use immutable collections so `with` expressions never alias mutable state (`AP-02`).
- [ ] `ObjectPool<T>` pooled objects implement `IResettable` to prevent cross-request data leaks (`BP-06`).
- [ ] `Stateless` state machines are never shared across concurrent threads without serialization (`AP-03`).
- [ ] Native AOT services avoid `Scrutor.Scan` and `DispatchProxy` (`AP-01`).
- [ ] Project structure intentionally chooses Vertical Slice or Clean/Hexagonal without mixing conflicting layer rules or adding speculative pass-through abstractions (`CP-04`, `AP-05`).

## 6. Source Citations

- `INV-005/01`: INV-005/01: Design Patterns & SOLID in ASP.NET Core (`Scrutor`, `MediatR`/`Mediator`, `Keyed DI`, `IValidateOptions`, `TimeProvider`, `DelegatingHandler`)
- `INV-006/01`: INV-006/01: GoF & Modern C# Design Patterns (`Stateless`, `ResiliencePipelineBuilder`, `ObjectPool<T>`, `DispatchProxy`, `switch` Visitor)
- `INV-007/01`: INV-007/01: Framework Enablers & Syntax Simplifiers Catalog (`Dunet`, `Pure.DI`, `Vogen`)
- `INV-007/02`: INV-007/02: Roslyn Analyzers, API Restrictions & Code Quality (`ArchUnitNET`, `BannedApiAnalyzers`)
- `INV-010/03`: INV-010/03: Engineering, Testing, Systems & Visual Design Style Skills (`Vertical Slice` vs. `Clean`/`Hexagonal`, *Grug-Brained* / *Boring Tech* minimalism)
- [5-Pillar Stage 3 Methodology](../../methodology.md)
