# Ktor Typed Plugins, Arrow-kt Raise/Resource, and Kotlin Idioms

## Ktor, Arrow-kt Raise, and Coroutines

## 03. Ktor Plugins, Arrow `Raise<E>`, `Resource` & Coroutines

### Contents

- [1. Ktor Typed `Plugin` Pipeline & Zero-Copy Channels](#1-ktor-typed-plugin-pipeline--zero-copy-channels)
- [2. Arrow-kt `Raise<E>` Typed Errors (Subject A Link)](#2-arrow-kt-raisee-typed-errors-subject-a-link)
- [3. Cancellation-Safe LIFO `Resource` Scopes](#3-cancellation-safe-lifo-resource-scopes)
- [4. Bounded `parMap` & Error Accumulation](#4-bounded-parmap--error-accumulation)
- [5. Checklist](#5-checklist)

### 1. Ktor Typed `Plugin` Pipeline & Zero-Copy Channels

- Author cross-cutting Ktor concerns using `createApplicationPlugin` /
 `createRouteScopedPlugin` with typed configuration classes.
- Own and close `HttpClient` instances once at application scope (avoid creating
 one `HttpClient` per request, which leaks connection pools and sockets).
- Stream large bodies via `receiveChannel: ByteReadChannel` rather than
 buffering full byte arrays into heap memory.
- **Null-safety catch**: avoid `receive(typeInfo)` paths that force `!!`
 (`receiveNullable(typeInfo)!!`); prefer `receiveOrNull` and handle missing
 bodies explicitly.

### 2. Arrow-kt `Raise<E>` Typed Errors (Subject A Link)

Arrow's `context(Raise<MyError>)` / `either {... }` DSL provides lightweight,
stack-trace-free **capability-based typed errors** closely echoing Subject A's
effect-row discipline:

- Functions declare expected failures directly in their receiver/context type.
- Calling `raise(err)` exits via a fast internal non-local control flow caught
 by the enclosing `either` / `fold` handler -- no `Throwable` stack walk!
- Avoid mixing unchecked exceptions with `Raise<E>` for expected domain errors.

### 3. Cancellation-Safe LIFO `Resource` Scopes

Wrap sockets, DB connections, files, and native handles in Arrow `resourceScope`
(`install({ acquire }, { r, _ -> r.release })`). Resources release in
strict **LIFO order** even on coroutine cancellation or exceptions, and run
cleanup non-cancellably (`NonCancellable`).

### 4. Bounded `parMap` & Error Accumulation

Always pass an explicit concurrency cap: `items.parMap(concurrency = 8) {... }`
(never unbounded fan-out over untrusted request arrays, which exhausts DB pools
and downstream APIs!). Use `parMapOrAccumulate` when independent checks should
collect all domain errors instead of failing on the first.

### 5. Checklist

- `[+]` Shared application-scoped Ktor `HttpClient`; `ByteReadChannel` streaming.
- `[+]` `receiveOrNull` instead of `!!` on nullable body reads.
- `[+]` Arrow `Raise<E>`, LIFO `resourceScope`, and bounded `parMap(concurrency = N)`.

## Ktor and Arrow Quick Reference

## Kotlin, Ktor & Arrow-kt Idioms

### 1. Ktor Plugins, Pooled `HttpClient` & Streaming

- Build reusable cross-cutting middleware using Ktor's typed `createApplicationPlugin` / `createClientPlugin` pipelines.
- Share a single owned `HttpClient` instance per lifecycle/upstream so connection pools are reused cleanly and closed deterministically.
- Stream large request/response bodies via zero-copy **`ByteReadChannel`** instead of materializing `.toByteArray` onto the heap.
- Handle absent/empty payloads explicitly with `receiveNullable` / `receiveOrNull` -- **never** `receive(typeInfo)!!`.

### 2. Arrow-kt `Raise<E>` & LIFO `Resource`

- Use Arrow-kt **`Raise<E>`** context receivers/lambdas for typed domain errors without paying stack-trace allocation overhead.
- Manage external connections, locks, and streams inside **`resourceScope` / `Resource`** so cleanup runs in strict LIFO reverse order even under structured coroutine cancellation.

### 3. Bounded Structured Parallelism

- Always bound concurrent fan-out with **`parMap(concurrency = N)`** (backed by `Semaphore(N)`) so traffic spikes cannot overwhelm downstream databases or APIs.
- Use `parMapOrAccumulate` when independent validations or calls should collect **all** typed errors rather than failing on the first exception.
- Ensure sibling cancellation propagates cleanly through structured `coroutineScope` blocks (never detach into `GlobalScope`).

## Kotlin DSL and Idiom Rules

## Kotlin Idioms & Type-Safe DSL Builders

Distilled from `kotlin-patterns` to complement `style-rules.md` with Kotlin-specific syntax rules.

### `@DslMarker` Type-Safe Builders

- Annotate custom DSL receiver markers with `@DslMarker` so nested lambda blocks cannot accidentally invoke outer-scope receivers.
- Prefer immutable `data class` output models built at `.build` time rather than exposing mutable builder state to callers.

```kotlin
@DslMarker
annotation class RouteDsl

@RouteDsl
class RouteConfigBuilder {
    var path: String = "/"
    fun build(): RouteConfig = RouteConfig(path)
}
```

### Scope Functions, `inline` & Expression Bodies

- Use expression bodies (`fun isValid(x: Int): Boolean = x > 0`) and exhaustive `when` expressions for pure transformations.
- Keep scope functions (`let`, `apply`, `run`, `also`, `with`) shallow; never nest multiple `it`/`this` receivers or bury side effects, logging, or transactions inside chained scope blocks.
- Reserve `inline` + `reified` for small wrapper utilities where type erasure blocks ergonomics; in public library modules, account for binary-compatibility constraints on `inline` functions and default arguments.
