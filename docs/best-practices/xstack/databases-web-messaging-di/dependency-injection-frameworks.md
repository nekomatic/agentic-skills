# Cross-Stack Dependency Injection Frameworks & Composition Roots

- **Domain**: `databases-web-messaging-and-di` (Domain 26, Stage 3 -- Doc 4/4)
- **Target Scope**: `.NET <= 10` (`MS.DI`, `Autofac`, `Scrutor`, `Pure.DI`), JVM (`Dagger`, `Koin`, `Quarkus ArC`), Python (`Dishka`, `FastAPI Depends`), Native C++/Rust (`boost-ext/di`, manual wiring, `Arc<dyn Trait>`)
- **Side**: Shared / Application Composition Roots, Services, Workers & Libraries
- **Justification Rubric**: [`../methodology.md`](../../methodology.md) (5-Pillar Rubric)
- **Primary Evidence**: `INV-029/01` (`P01`--`P12`) (`autofac/Autofac @ cf0539a` MIT, `khellang/Scrutor @ 7f315da` MIT, `google/dagger @ 9ca88c7` Apache-2.0, `InsertKoinIO/koin @ 3f7ae49` Apache-2.0, `reagento/dishka @ 3216d29` Apache-2.0, `boost-ext/di @ e35c8d9` BSL-1.0)
- **Cross-Links**: `INV-028` (`FastAPI`/`Quarkus`/`Axum`), `INV-020`, [`c-cpp-and-rust-native.md`](../../c-cpp/core/c-cpp-native.md), [`python-engineering.md`](../../python/core/python-engineering.md)
- **License Hygiene**: All six inspected upstream repos are permissive OSS (`MIT`, `Apache-2.0`, `BSL-1.0`); snippets below are minimal and original.

---

## 1. Context & When to Apply

Apply this document when selecting a dependency-injection strategy, enforcing
scope/lifetime hygiene, preventing captive dependencies, tearing down async
resources cleanly, or deciding when a **DI-free manual composition root** beats
a runtime container.

### Four-Stack DI Comparison Matrix

| Dimension | `.NET <= 10` (`MS.DI` / `Autofac` / `Scrutor`) | JVM (`Dagger` / `Koin` / `Quarkus ArC`) | Python (`Dishka` / `FastAPI Depends`) | Native (`boost-ext/di` / Rust Manual) |
| --- | --- | --- | --- | --- |
| **Resolution Phase** | Runtime + `ValidateOnBuild` / `ValidateScopes` | **Compile-time** (`Dagger`/`Quarkus`) vs **Runtime** (`Koin`) | Runtime scoped graph (`Dishka`) | **Compile-time** templates (`boost-ext/di`) or explicit constructors (Rust) |
| **Per-Resolve Cost** | Compiled delegates after startup scan | Near-zero (`Dagger`/`Quarkus`) vs map lookup (`Koin`) | Lightweight async dict lookup per scope | Zero runtime container overhead |
| **Scope Hierarchy** | `Singleton`, `Scoped`, `Transient`, tagged `ILifetimeScope` | `@Singleton`/`@Subcomponent` vs `single`/`scoped`/`factory` | Ordered enum: `RUNTIME < APP < SESSION < REQUEST < ACTION < STEP` | `singleton`/`unique`/`instance`/`deduce` vs lexical ownership (Rust) |
| **Async Teardown** | `IAsyncDisposable` LIFO stack (`Autofac Disposer`) | Explicit `Scope.close()` callbacks | `AsyncContainer.close()` async generators | Deterministic RAII `Drop` / destructors |
| **AOT / Trim Impact** | Reflection scans (`Scrutor`/`Autofac`) hurt Native AOT | `Dagger`/`Quarkus ArC` excel; `Koin` uses reflection/DSL | Dynamic runtime | Ideal (zero reflection, zero bloat) |

---

## 2. Decision & Justification Matrix (`[+]`, `[ ]`, `[-]`)

| ID | Status | Decision Summary | 5-Pillar Rationale Summary |
| --- | --- | --- | --- |
| `BP-01` | `[+]` | Prefer compile-time/build-time DI (`Dagger`, `Quarkus ArC`, `boost-ext/di`, `.NET` `Pure.DI`) or strict startup validation (`ValidateOnBuild`/`ValidateScopes`) | `[P1/P3/P4]` Moves missing-binding and cycle bugs from production to build/startup (`P04`, `P09`) |
| `BP-02` | `[+]` | Tear down scopes asynchronously in **LIFO order** (`IAsyncDisposable` / `await using`, `AsyncContainer.close()`) | `[P1/P3]` Ensures dependents dispose before dependencies without sync-over-async deadlocks (`Autofac` `P01`) |
| `BP-03` | `[+]` | Enforce monotonic, tagged scope isolation (`ILifetimeScope` tags, `Dishka` `RUNTIME < APP < SESSION < REQUEST < ACTION < STEP`) | `[P1/P2]` Blocks cross-request state leaks across HTTP, workers, and queues (`P02`, `P07`) |
| `BP-04` | `[+]` | Keep framework glue in thin adapter modules (`setup_dishka`, `FromDishka`, `DishkaRoute`) so domain cores stay framework-free | `[P4/P5]` Simplifies unit testing and preserves framework portability (`P08`) |
| `BP-05` | `[+]` | Use lock-free fast-path + double-checked locking for thread-safe lazy singletons (`SingleInstanceFactory`) | `[P1/P3]` Eliminates duplicate singleton creation and steady-state lock contention (`Koin` `P05`) |
| `BP-06` | `[+]` | Use **DI-free manual composition roots** (constructor wiring, `Arc<dyn Trait>`, partial application) in Rust & functional `.NET` (F#) | `[P1/P3/P4]` Compile-time completeness, zero reflection, zero container dependency (`P12`) |
| `CP-01` | `[ ]` | Use `Scrutor` assembly scanning & `Decorate`/`TryDecorate` only in explicit server assemblies (not Native AOT hot paths) | `[P3/P4]` Great for cross-cutting decorators; reflection scans hurt trim/AOT and startup (`P03`) |
| `CP-02` | `[ ]` | Use `Quarkus ArC` build-time CDI or `FastAPI Depends` request composition behind thin endpoint adapters | `[P1/P4]` Ergonomic per-request wiring; do not leak framework annotations into domain models (`P11`) |
| `CP-03` | `[ ]` | Use `boost-ext/di` header-only template injector on C++14/20 services when compile-time cost is acceptable | `[P3/P4]` Zero runtime overhead; watch longer C++ compile times and template error verbosity (`P09`) |
| `AP-01` | `[-]` | **Captive dependencies** (injecting `Scoped`/`Transient` DB sessions or request state into a `Singleton`) | `[P1/P2]` Leaks stale state across users and holds resources until process shutdown (`P10`) |
| `AP-02` | `[-]` | **Service-locator misuse** (calling `scope.get<T>()` / `IServiceProvider.GetService` inside domain services) | `[P1/P4]` Hides collaborator graphs and defers missing-dependency crashes to runtime (`Koin` `P06`, `P10`) |
| `AP-03` | `[-]` | Unclosed runtime scopes or synchronous `Dispose()` on `IAsyncDisposable`-only resources | `[P1/P3]` Leaks DB connections/sockets and risks `SynchronizationContext` deadlocks (`P01`, `P06`) |

---

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### `[+] BP-01`: Compile-Time Graphs & Startup Validation
- **Why Best Practice**: `google/dagger @ 9ca88c7` (`CommandProcessorFactory.java` L19--L44) generates plain Java factories at compile time; `boost-ext/di @ e35c8d9` (`make_injector.hpp` L34--L36) resolves C++ graphs via templates. On runtime `.NET <= 10` containers (`MS.DI`), enable **`ValidateOnBuild = true`** and **`ValidateScopes = true`** in Development/CI (or switch to source-generated `Pure.DI` for Native AOT) so missing registrations fail immediately instead of on the first live request.
- **Why Not Alternatives**: Unvalidated runtime containers defer trivial wiring typos into production outages.

### `[+] BP-02`: Async-First LIFO Resource Disposal
- **Why Best Practice**: `autofac/Autofac @ cf0539a` (`src/Autofac/Core/Disposer.cs` L13--L110) pops disposables off a lock-guarded `Stack<object>` (LIFO) so dependents release *before* the connections they use, preferring `IAsyncDisposable` over `IDisposable`. Its sync `Dispose()` fallback even warns (`Trace.TraceWarning`) and offloads `IAsyncDisposable`-only types via `Task.Run` to avoid deadlocking a caller's `SynchronizationContext`. Always use `await using` at host, worker, and request boundaries.
- **Why Not Alternatives**: FIFO teardown or sync-over-async `.GetAwaiter().GetResult()` deadlocks UI/legacy contexts and crashes late shutdown hooks.

### `[+] BP-03`: Ordered & Tagged Scope Isolation
- **Why Best Practice**: `reagento/dishka @ 3216d29` (`src/dishka/entities/scope.py` L35--L49, `async_container.py` L45, L150--L174) enforces strict monotonic scope ordering (`RUNTIME < APP < SESSION < REQUEST < ACTION < STEP`), preventing short-lived dependencies from leaking into longer-lived containers. In `.NET`, `Autofac`'s tagged `ILifetimeScope` (`LifetimeScope.cs` L24, L163--L230) isolates message consumers and background jobs cleanly.
- **Why Not Alternatives**: Untyped global singletons share mutable per-request state across concurrent tenants.

### `[+] BP-04`: Thin Framework Adapter Boundaries
- **Why Best Practice**: `Dishka` isolates web/worker glue inside adapter modules (`setup_dishka`, `DishkaRoute`, `FromDishka[T]`, `src/dishka/integrations/fastapi.py` L5, L29, L148--L185). Keep domain services accepting plain constructor parameters with zero imports from `FastAPI`, `ASP.NET Core`, `Ktor`, or `Celery`.
- **Why Not Alternatives**: Scattering framework attributes across domain classes couples core logic to HTTP lifecycles and slows unit tests.

### `[+] BP-05`: Thread-Safe Double-Checked Singleton Initialization
- **Why Best Practice**: `InsertKoinIO/koin @ 3f7ae49` (`SingleInstanceFactory.kt` L27--L66) pairs a `@Volatile` backing field with a lock-free fast path before taking a synchronized block for lazy singleton creation -- avoiding both duplicate construction races and steady-state lock contention.
- **Why Not Alternatives**: Locking on every resolve adds needless tail latency; unlocked lazy checks risk duplicate expensive clients/pools.

### `[+] BP-06`: DI-Free Manual Composition Roots (Rust & Functional `.NET`)
- **Why Best Practice**: Explicit constructor wiring in `main()` (Rust `axum::State<AppState>` with `Arc<dyn Trait>`, or partial function application in F# `Giraffe`/`Falco`) delivers compile-time completeness, zero reflection, and trivial fake substitution in tests without adding any DI container library (`INV-029` `P12`).
- **Why Not Alternatives**: Forcing a reflection-heavy container into Rust or pure F# adds runtime overhead and obscures dependency flow.

```rust
// Original minimal Rust DI-free composition root (INV-029 P12)
use std::sync::Arc;

pub trait Clock: Send + Sync {
    fn now_unix_ms(&self) -> i64;
}

pub struct AppState {
    pub clock: Arc<dyn Clock>,
}
```

```csharp
// Original minimal .NET 8-10 explicit scope + startup validation (internal sealed)
internal static class CompositionRoot
{
    internal static ServiceProvider BuildValidated(Action<IServiceCollection> configure)
    {
        var services = new ServiceCollection();
        configure(services);
        return services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        });
    }
}
```

### `[ ] CP-01`: `Scrutor` Scanning & Decorators (`.NET` Server Hosts)
- **Apply Only When**: Server/JIT hosts need clean cross-cutting decorator chains (`Decorate<TService, TDecorator>`) or explicit-assembly registration (`khellang/Scrutor @ 7f315da`).
- **Do NOT Apply When**: Publishing Native AOT / aggressively trimmed binaries or scanning broad unbounded assembly sets.
- **Why Conditional**: Reflection assembly scanning hurts trimming and startup time; prefer explicit registrations or `Pure.DI` for AOT.

### `[ ] CP-02`: `Quarkus ArC` Build-Time CDI & `FastAPI Depends`
- **Apply Only When**: Running inside `Quarkus` (compile-time bean wiring) or `FastAPI` endpoints (request-scoped generator dependencies with single-`yield` cleanup).
- **Do NOT Apply When**: Inside pure domain/core libraries that should remain framework-agnostic.
- **Why Conditional**: Great ergonomics at the HTTP edge (`INV-028`); keep business logic plain and injectable.

### `[ ] CP-03`: `boost-ext/di` Header-Only C++ Injector
- **Apply Only When**: Modern C++14/20 services need compile-time dependency graphs with zero runtime metadata overhead (`boost-ext/di @ e35c8d9`, `BSL-1.0`).
- **Do NOT Apply When**: Simple object graphs where plain constructor injection is clearer or compile-time budgets are tight.
- **Why Conditional**: Trades C++ template compile time for zero runtime reflection.

---

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### `[-] AP-01`: Captive Dependencies (`P10`)
- **What It Looks Like**: Injecting a `Scoped` `DbContext`, DB session, or request context into a `Singleton` cache/worker.
- **Why It Is a Bad Practice**: Pins a short-lived resource for the entire process lifetime, leaking stale state across tenants and causing thread-safety corruption.
- **Replace With**: Enable `ValidateScopes = true` (`.NET`), use ordered async scopes (`Dishka`), or inject a factory (`IServiceScopeFactory` / `IDbContextFactory<T>`).

### `[-] AP-02`: Ambient Service-Locator Misuse (`P06`, `P10`)
- **What It Looks Like**: Calling `scope.get<T>()` (`Koin`), `IServiceProvider.GetRequiredService<T>()` inside domain/application services instead of constructor parameters.
- **Why It Is a Bad Practice**: Hides true dependencies, breaks isolated unit testing, and pushes missing-binding failures to runtime code paths.
- **Replace With**: Restrict `get()` / `GetService()` strictly to the composition root and thin framework adapters; use explicit constructor injection everywhere else.

### `[-] AP-03`: Unclosed Scopes & Sync-Over-Async Disposal (`P01`, `P06`)
- **What It Looks Like**: Creating manual scopes (`BeginLifetimeScope`, `CreateScope`, Koin `createScope`) without `await using` / `try-finally close()`, or calling sync `Dispose()` on `IAsyncDisposable`-only objects.
- **Why It Is a Bad Practice**: Leaks open sockets/DB handles and triggers deadlock risks on captured `SynchronizationContext`s.
- **Replace With**: Always pair scope creation with deterministic `await using` / `async close()` in LIFO order.

---

## 5. Production Hardening & Review Checklist

- `[ ]` Composition root validates missing bindings, cycles, and scope mismatches at compile time (`Dagger`, `Quarkus ArC`, `boost-ext/di`, Rust) or startup (`ValidateOnBuild = true`, `ValidateScopes = true`).
- `[ ]` Zero captive dependencies (`Singleton` never holds `Scoped`/`Transient` stateful or disposable collaborators).
- `[ ]` Zero ambient service-locator calls (`GetService`/`scope.get`) inside domain or application services.
- `[ ]` Every manually created scope uses deterministic LIFO async teardown (`await using` / `async close()`).
- `[ ]` Native AOT `.NET` targets avoid unbounded `Scrutor` reflection scanning; domain cores stay free of web-framework DI imports.

---

## 6. Source Citations

- Methodology & 5-Pillar Rubric: [`../methodology.md`](../../methodology.md)
- Primary Investigation: `INV-029/01` (`01-dependency-injection-frameworks.md`, `P01`--`P12`)
- Cross-References: `INV-028`, `INV-020`, [`c-cpp-and-rust-native.md`](../../c-cpp/core/c-cpp-native.md), [`python-engineering.md`](../../python/core/python-engineering.md)
- Attributed Upstream Repos:
  - `autofac/Autofac` (`develop @ cf0539a`, MIT): `src/Autofac/Core/Disposer.cs`, `LifetimeScope.cs`
  - `khellang/Scrutor` (`master @ 7f315da`, MIT): `ServiceCollectionExtensions.Scanning.cs`, `ServiceCollectionExtensions.Decoration.cs`
  - `google/dagger` (`master @ 9ca88c7`, Apache-2.0): `CommandProcessorFactory.java`
  - `InsertKoinIO/koin` (`main @ 3f7ae49`, Apache-2.0): `SingleInstanceFactory.kt`, `Scope.kt`
  - `reagento/dishka` (`develop @ 3216d29`, Apache-2.0): `scope.py`, `async_container.py`, `integrations/fastapi.py`
  - `boost-ext/di` (`cpp14 @ e35c8d9`, BSL-1.0): `include/boost/di.hpp`, `make_injector.hpp`
