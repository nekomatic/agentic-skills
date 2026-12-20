# Functional C# in ASP.NET Core Pipelines

- **Domain**: `performance-and-functional`
- **Target Scope**: `.NET 8.0` / `.NET 9.0` / `.NET 10.0` (Max `.NET 10` cap)
- **Side**: ASP.NET Core Server + C# Client Shared
- **Justification Rubric**: [5-Pillar Methodology](../../methodology.md)
- **Primary Evidence**: `INV-004/01`, `INV-007/01`, `INV-010/03`, `INV-013/02`, `INV-013/04`

## 1. Context & When to Apply

Apply this guide when replacing exception-driven domain control flow with explicit **Result / Discriminated Union** types (`ErrorOr<T>`, `Dunet` `[Union]`, `CSharpFunctionalExtensions`, `LanguageExt`) and shaping async event streams (`Ix.NET`, `Rx.NET`, `Channel<T>`) inside ASP.NET Core endpoints and C# HTTP clients.

- Keep functional abstractions **pragmatic and team-aligned**: `ErrorOr<T>` and `Dunet` `[Union]` deliver 90% of the safety benefits with minimal learning curve and clean Native AOT profiles.
- Reserve exceptions strictly for truly exceptional faults (OOM, broken infra invariants, cancelled tokens) -- use typed results for expected outcomes (`NotFound`, `Validation`, `Conflict`, `Forbidden`).

## 2. Decision & Justification Matrix (`[+]` vs. `[ ]` vs. `[-]`)

| ID | Status | Pattern / Practice | Correctness | Security | Perf / Memory | Maintainability / AOT | Ops / Licensing |
| --- | --- | --- | --- | --- | --- | --- | --- |
| BP-01 | `[+]` | `ErrorOr<TValue>` Struct Union & Async Railway (`ThenAsync`/`Match`) | Explicit error typing; no hidden throws | Clean mapping to RFC 9457 `ProblemDetails` | Readonly struct, avoids exception stack trace cost | MIT, minimal API surface, AOT-friendly | Predictable 4xx vs. 5xx metrics |
| BP-02 | `[+]` | `Dunet` `[Union]` Exhaustive Matching for HTTP Results & ASTs | Compiler enforces every union case handled | Prevents forgotten auth/error branch | Source-gen zero-reflection dispatch | MIT, Native AOT safe | Clear OpenAPI / client contracts |
| BP-03 | `[+]` | `Rx.NET` `Throttle` / `Ix.NET` `Buffer` for Bounded Shaping | Smooths bursts cleanly | Add max-window / item-size caps | Reduces downstream write pressure | Standard reactive operators | Lowers downstream API/DB cost |
| BP-04 | `[+]` | Functional Core, Imperative Shell & *Parse, Don't Validate* at Boundaries | Illegal states become unrepresentable; pure core tests cleanly | Parses untrusted inputs once at API edge; blocks bypasses | Zero redundant re-validation or mock setup overhead | Pure C# `readonly record struct` types; fully AOT-safe | Fewer production validation bugs; zero new deps |
| CP-01 | `[ ]` | `CSharpFunctionalExtensions` `Result<T, E>` (Server & HTTP Client) | Pragmatic railway `Bind`/`Finally` | MUST cap/sanitize HTTP error body reads! | Low alloc class/struct options | MIT, approachable for OO teams | Good incremental migration choice |
| CP-02 | `[ ]` | `LanguageExt` v5 `Fin<A>`, `Validation<F, A>` & `SourceT<M, A>` | Strong pure-FP laws & error accumulation | `Monoid<F>` checked only at runtime! | Higher generic/JIT footprint | Steep curve, beta v5 churn, no `IsAotCompatible` | Only for dedicated FP teams |
| CP-03 | `[ ]` | `OneOf`, `FluentResults` & `ManagedCode.Communication` | Typed result/union options | Map strictly to 400 vs. 422 `ProblemDetails` | Class/struct trade-offs | Vary in exhaustiveness & AOT flags | MIT; pick one per solution |
| AP-01 | `[-]` | `IObservable<T>.ToAsyncEnumerable()` Unbounded Queue Bridge | Looks clean for SSE / `IAsyncEnumerable` | Slow consumer triggers **OOM DoS** | Unbounded `ConcurrentQueue<T>` | Hides dropped backpressure | Pod crash loops |
| AP-02 | `[-]` | `LanguageExt` v5 `Validation<F, A>` With Unchecked `F` (`Monoid<F>`) | Runtime **`TypeLoadException`** if `F` lacks `Monoid` | Unhandled 500 on malformed request path | Extra runtime trait lookup | Breaks compile-time safety promise | Fragile beta upgrade risk |
| AP-03 | `[-]` | `CSharpFunctionalExtensions` Unbounded Error Body `ReadAsStringAsync()` | Ignores `CancellationToken` | Buffers huge error bodies + leaks upstream stack traces | Unbounded string alloc | Embeds raw HTTP body in domain error | Security/observability leak |
| AP-04 | `[-]` | Shotgun Parsing & Primitive Obsession Across Domain Layers | Scattered checks drift out of sync | Injection/bypass gaps on alternate code paths | Repeated string/regex re-checks per layer | Swapped `string`/`Guid` params compile silently | Costly cross-layer validation bugs |
| AP-05 | `[-]` | C# 14 `field` / Primary-Ctor Capture (`CS9124`), `record` List Eq. & `VogenEfCoreConverters` Trap | Silent ref-eq / startup crashes | Bypassed guards or TOCTOU `AnyAsync` | Hidden closure/field allocs | Fragile EF Core converter registration | Prod startup outages |

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### BP-01: `[+]` `ErrorOr<TValue>` Struct Union & Async Railway (`ThenAsync` / `Match`)

- **Why Best Practice**: `ErrorOr<T>` (`INV-004/01` P03, P04; `SSW.VerticalSliceArchitecture` `ErrorOr<Success>` aggregate idiom, `INV-013/02`) represents either a success value or one-or-more categorized `Error` values (`Validation`, `Conflict`, `NotFound`, `Unauthorized`) as a lightweight struct. Mapping `Match(...)` directly to `TypedResults` eliminates exception-throw overhead for expected 4xx flows (`400` malformed request syntax vs. `422` domain/business validation failure) and guarantees callers handle failure explicitly.
- **Why Not Alternatives**: Throwing custom `DomainException`s for normal validation/not-found paths incurs stack-trace capture cost and obscures endpoint return contracts from OpenAPI analyzers.

```csharp
app.MapPost("/orders", async (CreateOrderCmd cmd, OrderService svc, CancellationToken ct) =>
{
    ErrorOr<OrderDto> result = await svc.ValidateAsync(cmd, ct)
        .ThenAsync(valid => svc.ReserveInventoryAsync(valid, ct))
        .ThenAsync(reserved => svc.PersistAsync(reserved, ct));

    return result.Match<IResult>(
        order => TypedResults.Created($"/orders/{order.Id}", order),
        errors => errors[0].Type switch
        {
            ErrorType.Validation => TypedResults.ValidationProblem(ToDict(errors)),
            ErrorType.NotFound => TypedResults.NotFound(),
            ErrorType.Conflict => TypedResults.Conflict(),
            _ => TypedResults.Problem("Order processing failed.")
        });
});
```

### BP-02: `[+]` `Dunet` `[Union]` Exhaustive Matching for HTTP Results & ASTs

- **Why Best Practice**: `Dunet` (`INV-007/01` P03, P04) source-generates sealed discriminated-union hierarchies and exhaustive `Match(...)` methods. Adding a new failure variant (e.g., `RateLimited`) turns every unhandled caller into a **compile-time error**, closing a common bug class in HTTP clients and rule engines with zero runtime reflection.
- **Why Not Alternatives**: Returning `Tuple<T?, string?>` or enums lets new error states silently fall through a default `switch` arm.

```csharp
[Union]
public partial record FetchUserResult
{
    partial record Ok(UserDto User);
    partial record NotFound();
    partial record RateLimited(TimeSpan RetryAfter);
    partial record TransientFailure(int StatusCode);
}

// Every call site must handle all four cases -- compiler enforces exhaustiveness.
string summary = result.Match(
    ok => $"Found {ok.User.DisplayName}",
    _ => "User missing",
    rl => $"Retry after {rl.RetryAfter.TotalSeconds:F0}s",
    err => $"Upstream HTTP {err.StatusCode}");
```

### BP-03: `[+]` `Rx.NET` `Throttle` / `Ix.NET` `Buffer` for Bounded Shaping

- **Why Best Practice**: Shaping noisy telemetry or UI/webhook event bursts with `Rx.NET` `Throttle` (debounce) and `Ix.NET` `Buffer(count, timeSpan)` (`INV-004/01` P08, P09) batches downstream writes and prevents write amplification against databases or external APIs. On `.NET 10`, evaluate BCL LINQ/async-enumerable primitives before adding `Ix.NET` dependencies.
- **Why Not Alternatives**: Forwarding every burst event individually triggers DB connection starvation and 429 storms on downstream providers.

```csharp
// Flush in batches of up to 100 items or every 2 seconds, whichever comes first.
await foreach (var batch in incomingEvents.Buffer(TimeSpan.FromSeconds(2), count: 100).WithCancellation(ct))
{
    if (batch.Count > 0)
        await sink.WriteBatchAsync(batch, ct);
}
```

### BP-04: `[+]` Functional Core, Imperative Shell & *Parse, Don't Validate* at Boundaries

- **Why Best Practice**: Combining *Functional Core / Imperative Shell* with Alexis King's *Parse, Don't Validate* (`INV-010/03` Family C) parses untrusted primitives **once** at the ASP.NET Core / CLI shell into strongly typed value objects (`readonly record struct` or `Vogen` IDs), passing guaranteed-valid data into pure, deterministic domain functions with zero I/O or ambient clock calls. Across all five pillars: **Correctness & Concurrency** (pure functions are trivially thread-safe and unit-testable without mocks), **Security** (centralizes sanitization/length/format enforcement at trust boundaries so downstream code cannot receive unparsed input), **Performance & Memory** (`readonly record struct` incurs zero heap allocation and avoids repeated validation passes), **Maintainability & AOT** (zero reflection, zero runtime codegen, explicit type signatures prevent swapped parameters), and **Ops / Licensing** (plain C# BCL features, zero dependencies, fast reliable CI test suites).
- **Why Not Alternatives**: Keeping raw `string`/`decimal`/`Guid` across service layers forces every caller to guess whether data was already validated, encourages redundant defensive checks, and hides business rules behind mock-heavy I/O orchestration.

```csharp
// Boundary type: illegal empty or oversized SKU cannot exist once parsed.
public readonly record struct NonEmptySku
{
    public string Value { get; }
    private NonEmptySku(string value) => Value = value;

    public static bool TryParse(string? raw, out NonEmptySku sku)
    {
        var trimmed = raw?.Trim();
        if (!string.IsNullOrEmpty(trimmed) && trimmed.Length <= 32)
        {
            sku = new NonEmptySku(trimmed.ToUpperInvariant());
            return true;
        }
        sku = default;
        return false;
    }
}

// Pure functional core: zero I/O, zero DateTime.UtcNow, zero re-validation.
static OrderQuote ComputeQuote(NonEmptySku sku, int quantity, DateTimeOffset nowUtc)
    => new(sku, quantity, UnitPriceFor(sku) * quantity, nowUtc.AddDays(7));
```

### CP-01: `[ ]` `CSharpFunctionalExtensions` `Result<T, E>` (Server & HTTP Client)

- **Apply Only When**: Teams want a pragmatic, low-ceremony `Result<T, E>` library for OO codebases (`INV-004/01` P05, P06).
- **Do NOT Apply When**: Adopting `HttpResponseMessageJsonExtensions.ReadResultAsync` verbatim without hardening its error-body reading.
- **Why Conditional**: Upstream `HttpResponseMessageJsonExtensions.cs` L21/L38 reads `await response.Content.ReadAsStringAsync()` without a `CancellationToken` or max-byte cap and embeds raw upstream bodies into `Result.Failure`. Wrap HTTP calls with bounded error-body reading and redacted error DTOs.

```csharp
// Hardened client-side Result<T, ApiError> wrapper.
public static async Task<Result<T, ApiError>> ReadBoundedResultAsync<T>(
    HttpResponseMessage resp, JsonTypeInfo<T> typeInfo, CancellationToken ct)
{
    if (resp.IsSuccessStatusCode)
    {
        var value = await resp.Content.ReadFromJsonAsync(typeInfo, ct);
        return value is not null ? value : new ApiError((int)resp.StatusCode, "Empty payload.");
    }
    return new ApiError((int)resp.StatusCode, "Upstream request failed."); // do not expose raw body!
}
```

### CP-02: `[ ]` `LanguageExt` v5 `Fin<A>`, `Validation<F, A>` & `SourceT<M, A>`

- **Apply Only When**: A dedicated FP-fluent team explicitly needs pure higher-kinded abstractions, applicative error accumulation (`Validation<Seq<Error>, A>`), or lifted `SourceT<M, A>` streams (`INV-004/01` P01, P02, P07).
- **Do NOT Apply When**: Standard ASP.NET Core CRUD/validation APIs suffice (use `.NET 10` built-in `AddValidation()` + `ErrorOr<T>`), or when strict Native AOT + low onboarding cost are priorities.
- **Why Conditional**: `LanguageExt` v5 (`5.0.0-beta-78`) carries no `IsAotCompatible` flag, breaks v4 idioms, and performs **ad-hoc runtime `Monoid<F>` resolution** on `Validation<F, A>`.

### CP-03: `[ ]` `OneOf`, `FluentResults` & `ManagedCode.Communication` Comparison & Selection

- **Apply Only When**: Joining an existing codebase already standardized on `OneOf`, `FluentResults`, or `ManagedCode.Communication` (`v10.2.2`), or evaluating alternatives to `ErrorOr<T>` / `Dunet` (`INV-013/02`, `INV-013/04`).
- **Do NOT Apply When**: Mixing two or more Result/Union libraries inside the same service boundary (pick **one** canonical library per solution).
- **Why Conditional**: All three are MIT-licensed and viable on `.NET 8--10`, yet trade off allocation profile, exhaustive compile-time matching, and Native AOT safety differently:

| Library | Exhaustive `Match` | Alloc / Shape | Native AOT | Best-Fit Scenario |
| --- | --- | --- | --- | --- |
| `ErrorOr<T>` (MIT) | No (list of `Error`) | `readonly record struct` | Friendly | Pragmatic ASP.NET Core / VSA (`ErrorOr<Success>` aggregates) |
| `Dunet` `[Union]` (MIT) | **Yes** (source-gen) | Sealed record hierarchy | **Safe** (zero reflection) | HTTP client/API result unions & ASTs |
| `OneOf` (MIT) | **Yes** (arity `T0..T8`) | Struct wrappers / source-gen variant | Friendly (avoid reflection helpers) | Lightweight closed unions without custom generator |
| `FluentResults` (MIT) | No (class `Result<T>`) | Class heap alloc | Friendly | Rich metadata/chained-error diagnostics in OO apps |
| `CSharpFunctionalExtensions` (MIT) | No (`Result<T, E>`) | Struct/class options | Friendly | DDD teams using railway `Bind`/`Finally` |
| `ManagedCode.Communication` (MIT) | No (`Result<T>`) | Wire-serializable DTO | Verify serializer ctx | Distributed/API result envelope parity (`v10.2.2`) |
| `LanguageExt` v5 (MIT) | Partial (FP traits) | Higher generic footprint | Not `IsAotCompatible` | Dedicated pure-FP teams accepting beta churn |

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### AP-01: `[-]` `IObservable<T>.ToAsyncEnumerable()` Unbounded Queue Bridge

- **What It Looks Like**: `dotnet/reactive` `ToAsyncEnumerable.Observable.cs` L33 (`INV-004/01` P10) backs the bridge with an **unbounded** `ConcurrentQueue<TSource>` with no capacity or drop policy.
- **Why It Is a Bad Practice**: Fast push producers feeding slow HTTP/SSE clients grow memory silently until OOM pod termination.
- **Replace With**: Explicit `Channel.CreateBounded<T>(new BoundedChannelOptions(capacity) { FullMode = DropOldest })` exposing `Reader.ReadAllAsync(ct)`.

### AP-02: `[-]` `LanguageExt` v5 `Validation<F, A>` With Unchecked `F` (`Monoid<F>`)

- **What It Looks Like**: Supplying a custom error type `F` to `Validation<F, A>` without implementing/testing `Monoid<F>` (`INV-004/01` P02, `Validation.cs` L15-L32).
- **Why It Is a Bad Practice**: `LanguageExt` v5 resolves `Monoid<F>` at runtime rather than via C# generic constraints -- invalid types compile cleanly and crash with **`TypeLoadException`** in production.
- **Replace With**: Always use tested `Seq<Error>` when using `LanguageExt`, or prefer `ErrorOr<T>` / `.NET 10` built-in `AddValidation()`.

### AP-03: `[-]` `CSharpFunctionalExtensions` Unbounded Error Body `ReadAsStringAsync()`

- **What It Looks Like**: `HttpResponseMessageJsonExtensions.cs` L21/L38 (`INV-004/01` P06) calls `ReadAsStringAsync()` without `CancellationToken` or size cap and embeds the raw upstream response directly into the returned `Result.Failure` string.
- **Why It Is a Bad Practice**: Huge error responses spike memory; uncancelled reads hang past deadlines; raw upstream bodies leak internal stack traces/tokens into API responses and logs.
- **Replace With**: CP-01's hardened wrapper that maps status codes to sanitized `ApiError` records and passes `CancellationToken`.

### AP-04: `[-]` Shotgun Parsing & Primitive Obsession Across Domain Layers

- **What It Looks Like**: Passing raw `string sku`, `string email`, `Guid tenantId`, and `decimal amount` through endpoints, services, and repositories while scattering inconsistent `IsNullOrWhiteSpace` / length / regex checks at random points inside business logic (`INV-010/03` Family C).
- **Why It Is a Bad Practice**: Violates **Security** (alternate entry points such as background jobs or gRPC handlers skip one check and allow invalid/malicious input into core logic), **Correctness** (parameter swaps like `(orderId, tenantId)` compile silently and partial checks leave half-mutated state), **Performance** (re-parses/re-validates identical strings across layers), and **Maintainability** (validation rules drift across files).
- **Replace With**: BP-04 (parse untrusted inputs once at the API/message shell into `readonly record struct` value objects or `Vogen` IDs before entering the pure functional core).

### AP-05: `[-]` C# 14 `field` / Primary-Ctor Capture (`CS9124`), `record` List Equality & `VogenEfCoreConverters` Trap

- **What It Looks Like**: (a) Mutating a primary-constructor parameter inside a method body (double-storage `CS9124` capture); (b) placing mutable `List<T>` inside a `record` expecting structural value equality; (c) omitting validation inside a C# 14 `field`-backed setter; (d) forgetting explicit `[EfCoreConverter<TId>]` registration when using `VogenEfCoreConverters` (runtime startup crash flagged in `SSW.VerticalSliceArchitecture`, `INV-013/02`); or (e) running `FluentValidation` `MustAsync(AnyAsync)` uniqueness checks as a substitute for DB unique constraints (TOCTOU race).
- **Why It Is a Bad Practice**: Violates **Correctness** (silent reference-equality bugs, unguarded mutations, startup crashes), **Concurrency/Security** (TOCTOU duplicate-key bypasses), and **Performance** (unexpected closure/field storage).
- **Replace With**: Use `ImmutableArray<T>` or custom equality on `record`s; copy primary-ctor params into `readonly` fields/properties; guard C# 14 `field` setters explicitly; register `[EfCoreConverter<TId>]` and test DI/DbContext startup in `WebApplicationFactory`; and back uniqueness with real DB unique constraints + `409 Conflict` mapping.

## 5. Production Hardening & Review Checklist

- `[ ]` Reserve exceptions for unexpected faults; return `ErrorOr<T>` or `Dunet` `[Union]` for expected domain errors.
- `[ ]` Map every terminal `Result`/`ErrorOr` explicitly to RFC 9457 `ProblemDetails` without leaking stack traces.
- `[ ]` Avoid `IObservable<T>.ToAsyncEnumerable()` in ASP.NET Core endpoints -- bridge via bounded `Channel<T>`.
- `[ ]` Pass `CancellationToken` and enforce max response size caps on client-side `ReadResultAsync` error paths.
- `[ ]` Test `Validation<F, A>` failure types explicitly if using `LanguageExt` v5 (prefer `Seq<Error>`).
- `[ ]` Avoid catch-all `_ =>` arms when matching `Dunet` unions so new error cases fail the build.
- `[ ]` Apply count + time-window bounds on `Buffer`/`Throttle` operators to prevent unbounded batch memory.
- `[ ]` Parse untrusted primitives once at the API/message edge into validated value objects (`readonly record struct` / `Vogen`) and keep domain calculations pure (zero I/O, explicit `TimeProvider`/timestamp arguments).
- `[ ]` Standardize on **one** Result/Union library per service (`ErrorOr`, `Dunet`, `OneOf`, `FluentResults`, `CFE`, or `ManagedCode.Communication`) and distinguish `400` vs. `422` `ProblemDetails` (`CP-03`).
- `[ ]` Audit C# 14 `field` setters, primary-ctor captures (`CS9124`), `record` collection properties (`ImmutableArray<T>` vs. `List<T>`), and `Vogen` `[EfCoreConverter<TId>]` startup registration (`AP-05`).

## 6. Source Citations

- `INV-004/01`: INV-004/01: Functional C# in ASP.NET Pipelines
- `INV-007/01`: INV-007/01: Framework Enablers Catalog
- `INV-010/03`: INV-010/03: Engineering, Testing & Design Style Skills
- `INV-013/02`: INV-013/02: Functional C# Skills & Frameworks Audit
- `INV-013/04`: INV-013/04: Cross-Style Gap Analysis & Enrichment Blueprint
