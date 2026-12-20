# Incremental KSP, KotlinPoet, NullAway, and Detekt

## Codegen and Static Analysis Overview

## Incremental KSP, KotlinPoet, NullAway & Detekt Coroutines

Source basis: (`google/ksp @ f06db5a`, `square/kotlinpoet @ 8edf5f0`, `uber/NullAway @ 8d96759`, `detekt/detekt @ c4a2073`; `Apache-2.0` / `MIT`).

### Incremental KSP (`CodeGenerator`)

- Pass explicit `Dependencies(aggregating = false, sourceFile)` to `codeGenerator.createNewFile(...)` for 1:1 isolating processors so unrelated file edits never invalidate untouched outputs (mirrors Roslyn `IIncrementalGenerator`).
- Reserve `aggregating = true` strictly for processors combining multiple source inputs into a single registry/index output, listing only the participating `KSFile` inputs.
- **Anti-pattern**: Passing `Dependencies.ALL_FILES` disables incremental compilation across the entire module, forcing full regeneration on every edit.

### Structured Codegen via KotlinPoet

- Build generated Kotlin source files with `KotlinPoet` (`FileSpec`, `TypeSpec`, `FunSpec`, `PropertySpec`) rather than raw string concatenation.
- Automatically handles imports, identifier escaping, indentation, and Kotlin nullability markers.
- **Anti-pattern**: Hand-rolled string templates drift when packages, keywords, or generics change and invite syntax or code-injection bugs.

### NullAway + JSpecify Null-Safety

- Enable `NullAway` in JSpecify mode with `@NullMarked` package boundaries and `org.jspecify.annotations.Nullable` annotations.
- Delivers low-overhead compile-time null-safety across Java modules and Java-to-Kotlin interop boundaries (analogous to C# `<Nullable>enable</Nullable>`) without heavyweight SMT solver compile penalties.

### Detekt Coroutine Hygiene

- Enforce `GlobalCoroutineUsage` in CI to ban `GlobalScope.launch` / `async` leaks that outlive caller cancellation scopes.
- Enforce `InjectDispatcher` so suspending classes accept an injected `CoroutineDispatcher` (defaulting to `Dispatchers.IO` or `Dispatchers.Default`) rather than hardcoding dispatchers.
- Enables deterministic coroutine testing with `kotlinx.coroutines.test.runTest` and `StandardTestDispatcher`.

### Checklist

- [ ] KSP processors declare minimal `Dependencies` (zero `Dependencies.ALL_FILES`).
- [ ] Generated Kotlin code uses `KotlinPoet` builders (zero raw string concatenation).
- [ ] Java modules enable `NullAway` JSpecify mode with `@NullMarked` boundaries.
- [ ] Kotlin CI enforces `Detekt` `GlobalCoroutineUsage` and `InjectDispatcher`.

## KSP Incremental and KotlinPoet

## Incremental `KSP` & Type-Safe `KotlinPoet` Codegen

Distilled from cross-source engineering best practices and official documentation.

### Isolating vs Aggregating `KSP` (`google/ksp`)

- Pass **`Dependencies(aggregating = false, sourceFile)`** to `codeGenerator.createNewFile(...)` for 1:1 generators so KSP rebuilds only changed files (matches Roslyn `IIncrementalGenerator`).
- Reserve `aggregating = true` strictly for processors combining multiple inputs into one registry output.
- **Anti-Pattern**: passing `Dependencies.ALL_FILES` invalidates the entire module on every unrelated edit, destroying incremental compile speed.

### Structured Source Emission via `KotlinPoet`

- Build generated Kotlin files using `KotlinPoet` (`FileSpec`, `TypeSpec`, `FunSpec`).
- Automatically handles imports, identifier escaping, indentation, and Kotlin nullability markers.
- **Anti-Pattern**: raw string concatenation breaks on keyword collisions, generic escaping, and package changes.

## NullAway JSpecify and Detekt Coroutines

## `NullAway` (JSpecify) & `Detekt` Coroutine Hygiene

Distilled from cross-source engineering best practices and official documentation.

### `NullAway` in JSpecify Mode

- Mark package boundaries with `@NullMarked` and explicitly annotate nullable types with `org.jspecify.annotations.Nullable`.
- Delivers low-overhead compile-time null safety across Java modules comparable to C# `<Nullable>enable</Nullable>`, preventing NPE leaks across Java/Kotlin boundaries.

### `Detekt` Coroutine Rules

Enforce both rules in CI:
1. **`GlobalCoroutineUsage`**: blocks `GlobalScope.launch`/`async`, which leak coroutines beyond caller cancellation.
2. **`InjectDispatcher`**: blocks hardcoded `Dispatchers.IO`/`Dispatchers.Default` inside services so tests can inject deterministic `runTest` schedulers.

```kotlin
class SampleService(private val ioDispatcher: CoroutineDispatcher = Dispatchers.IO) {
    suspend fun load(id: String): String = withContext(ioDispatcher) { id }
}
```

## Quick Reference Summary

## JVM KSP, Analyzers, Testing, OTel, Compose UI & AI/MCP

### 1. KSP, KotlinPoet, Analyzers & Testing (--, --)

- **KSP & KotlinPoet**: Pass explicit `Dependencies(aggregating)` to `CodeGenerator.createNewFile` (**never** `Dependencies.ALL_FILES`) and generate Kotlin via `KotlinPoet` builders rather than string concatenation.
- **NullAway & Detekt**: Run `NullAway` in JSpecify mode (`@NullMarked`/`@Nullable`); enable Detekt `GlobalCoroutineUsage` and `InjectDispatcher` (ban `GlobalScope` and hardcoded dispatchers).
- **JUnit 5 & Testcontainers**: Compose `@ExtendWith` lifecycle callbacks; run tests on real ephemeral `Testcontainers` engines (keep local reuse off in shared CI).
- **OpenTelemetry**: Libraries depend **only** on `opentelemetry-api` so hosts own sampling and OTLP exporters.

### 2. Compose Multiplatform, Spring AI & MCP Java SDK

- **Compose Multiplatform**: Keep UI in `shared/` with thin platform shells and automate native packaging/signing/notarization early.
- **Spring AI**: Use fluent `ChatClient` + `ObservationRegistry` + `defaultAdvisors` (centralized guardrails; separate `call` vs `stream`).
- **MCP Java SDK**: Pick `McpServer.async` streamable vs `sync` stateless transports for horizontal scaling; pin version explicitly across transitional `server` vs `modern/server` packages.
