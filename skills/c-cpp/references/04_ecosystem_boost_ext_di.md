# Ecosystem: `boost-ext/di` Header-Only Compile-Time C++ DI

Distilled from cross-source engineering best practices and official documentation.

## 1. License Clarification & Core Characteristics

- **`boost-ext/di`** is a single-header (`boost/di.hpp`) C++14/20 dependency
  injection library licensed under the permissive **Boost Software License
  (`BSL-1.0`)** -- **not** the HashiCorp Business Source License.
- Resolves constructor dependency graphs entirely at **compile time** via
  template metaprogramming (`boost::di::make_injector`).
- Provides zero runtime container metadata, zero reflection overhead, and
  compile-time diagnostics for missing or ambiguous bindings.

## 2. When to Use vs Plain Constructor Injection

| Scenario | Recommended Choice | Rationale |
| --- | --- | --- |
| Small/trivial object graphs (3--6 classes) | Plain constructor injection | Clearer, faster builds, zero template errors |
| Medium/large C++20/23 services with swappable interfaces | `boost-ext/di` at composition root | Compile-time verification, near-zero runtime cost |
| Build-time budgets already saturated by heavy templates | Plain factories / composition module | Avoids template instantiation compile-time bloat |

## 3. Rules & Scope Hygiene

1. **Single composition root**: Bind interfaces to concrete types exclusively
   inside `main()` (or a dedicated bootstrap translation unit). **Never** pass
   the injector object itself into domain services (avoids hidden service-locator
   coupling).
2. **Explicit scopes**: Choose scope tags matching object lifetime and thread
   safety:
   - `di::singleton`: one shared instance across the injector lifetime (ensure
     thread safety if accessed from multiple threads).
   - `di::unique`: fresh instance per injection site (preferred default for
     stateless or caller-owned workers).
   - `di::instance`: bind an externally owned instance whose lifetime strictly
     outlives all dependents.
   - `di::deduce`: automatic scope selection -- use explicitly only when
     lifetime implications are documented.
3. **Deterministic RAII ownership**: Prefer value semantics or `std::unique_ptr`
   for sole ownership and reverse-order destruction; restrict `std::shared_ptr`
   to genuinely shared or immutable dependencies with zero reference cycles.

## 4. Minimal Composition-Root Pattern

```cpp
// Conceptual shape (requires single header boost/di.hpp in external build):
// namespace di = boost::di;
// auto injector = di::make_injector(
//     di::bind<IStorage>().to<FileStorage>().in(di::singleton),
//     di::bind<IWorker>().to<AsyncWorker>().in(di::unique)
// );
// auto app = injector.create<std::unique_ptr<Application>>();
```

## 5. Checklist

- [ ] License confirmed as permissive `BSL-1.0` (`boost-ext/di`).
- [ ] Injector stays strictly inside the composition root (`main` / bootstrap).
- [ ] Every binding specifies an intentional lifetime scope (`singleton` / `unique` / `instance`).
- [ ] Compile-time impact is acceptable for CI build budgets.
- [ ] No `std::shared_ptr` cycles introduced by singleton-to-unique wiring.
