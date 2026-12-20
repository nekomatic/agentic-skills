# 04. Cross-Stack DI Containers, Async LIFO & Manual Roots

## Contents

- [1. Four-Stack DI Comparison Matrix](#1-four-stack-di-comparison-matrix)
- [2. Async LIFO Disposal & Ordered Scopes](#2-async-lifo-disposal--ordered-scopes)
- [3. Thread-Safe Singletons, Thin Adapters & AOT](#3-thread-safe-singletons-thin-adapters--aot)
- [4. Captive Dependencies & Service-Locator Bans](#4-captive-dependencies--service-locator-bans)
- [5. DI-Free Manual Composition Roots (Rust & F#)](#5-di-free-manual-composition-roots-rust--f)

## 1. Four-Stack DI Comparison Matrix

| Stack | Frameworks | Resolution Phase | AOT / Trim Fit | Trade-Off |
| --- | --- | --- | --- | --- |
| `.NET <= 10` | `MS.DI`, `Autofac`, `Scrutor`, `Pure.DI` | Runtime (+ `ValidateOnBuild`) / Source-gen (`Pure.DI`) | `Pure.DI` `[+]`; `Scrutor`/`Autofac` reflection `[ ]` | Rich ecosystem; scan sparingly |
| JVM | `Dagger`, `Quarkus ArC`, `Koin` | Compile/build-time (`Dagger`/`ArC`) vs Runtime (`Koin`) | `Dagger`/`ArC` `[+]`; `Koin` `[ ]` | Fast boot w/ compile-time graphs |
| Python | `Dishka`, `FastAPI Depends` | Runtime scoped graph | Dynamic | Async-native scopes |
| C++ / Rust | `boost-ext/di`, Manual wiring | Compile-time templates / explicit ctors | Ideal (`0` reflection) | Longer C++ template compiles |

## 2. Async LIFO Disposal & Ordered Scopes

- Tear down scopes asynchronously in **LIFO order** (`await using` /
  `IAsyncDisposable`, `Autofac Disposer` lock-guarded `Stack<object>`, `Dishka`
  `AsyncContainer.close`) so dependents close *before* underlying DB/HTTP pools.
- Never call sync `Dispose` on `IAsyncDisposable`-only resources (deadlock risk
  under `SynchronizationContext`) or leak unclosed manual child scopes.
- Enforce monotonic/tagged scope hierarchies:
  - `Dishka`: `RUNTIME < APP < SESSION < REQUEST < ACTION < STEP`.
  - `Autofac`: tagged `ILifetimeScope` isolating workers, HTTP, and consumers.

## 3. Thread-Safe Singletons, Thin Adapters & AOT

- **`Koin` `SingleInstanceFactory`**: `@Volatile` lock-free fast path +
  double-checked locking prevents duplicate lazy creation without steady-state
  lock contention.
- **Thin adapters**: confine `setup_dishka`, `DishkaRoute`, `FromDishka`,
  `FastAPI Depends`, and `Quarkus` annotations to HTTP/worker edges so domain
  services take plain constructor parameters.
- **`Scrutor` AOT caveat**: use `Decorate`/`Scan` strictly in JIT/server
  assemblies; reflection scanning hurts `.NET` Native AOT trimming and startup.
- **`boost-ext/di` (`BSL-1.0`)**: weigh header-only zero-runtime cost against
  verbose template diagnostics and build times.

## 4. Captive Dependencies & Service-Locator Bans

- **Captive dependency**: a `Singleton` capturing a `Scoped`/`Transient` DB
  session, tenant context, or `HttpContext` leaks state across users and holds
  pooled handles indefinitely. Always enable `ValidateOnBuild = true` and
  `ValidateScopes = true` on `.NET` runtime containers (or inject a scope
  factory).
- **Service-locator misuse**: never call `IServiceProvider.GetService` or
  `scope.get<T>` inside domain services. Restrict container access strictly to
  the composition root and thin middleware adapters.

## 5. DI-Free Manual Composition Roots (Rust & F#)

Construct concrete adapters once in `main` / `Program.fs` and pass explicit
constructor parameters, `Arc<dyn Trait>`, or partially applied functions. You
get compile-time completeness, zero reflection, and trivial test fakes with no
container dependency.
