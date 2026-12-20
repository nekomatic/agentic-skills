---
name: jvm-core
description: >-
  Core Java 21+ and Kotlin JVM engineering across sealed ADTs, Virtual Threads,
  ScopedValue, Error Prone, BigDecimal safety, Ktor streaming, Arrow-kt Raise,
  Java-to-Kotlin migrations, IntelliJ Swing UDF architecture, plugin verification
  pipelines, and JetBrains IDE vmoptions tuning. USE FOR: sealed records,
  ReentrantLock pinning fixes, CheckReturnValue, LockNotBeforeTry, ByteReadChannel,
  parMap bounds, framework-aware j2k conversion, Swing View/Controller boundaries,
  and JBR vmoptions diagnostics. DO NOT USE FOR: OAuth2/gRPC/Netty/JPA/Flyway/
  Jackson stacks, Kafka/Temporal/KSP/Compose/AI services, Gradle audits, or
  standalone IntelliJ Platform SDK plugin.xml reference lookups.
license: MIT
compatibility: Java 21+ and Kotlin 2.x on JVM; static reference and original examples (no compilation or runtime execution performed here).
metadata:
  style: tech
---

# Java 21+ & Kotlin JVM Core Engineering

This skill unifies core Java 21+ and Kotlin JVM engineering patterns: immutable algebraic
data types, Virtual Thread safety, Error Prone static checks, exact decimal math, Ktor
streaming, Arrow-kt typed errors, framework-aware Java-to-Kotlin conversion, IntelliJ
Swing feature architecture, headless plugin verification pipelines, and JetBrains IDE
`.vmoptions` diagnostics.

## How to use this skill

1. Confirm the runtime baseline first: Java major version (21/24/25), Kotlin compiler
   version, concurrency model (Virtual Threads vs Coroutines vs WebFlux), and whether the
   task targets a service, library, IDE UI component, or IDE boot runtime.
2. Read the **Core invariants** below before changing concurrency, nullability, numeric,
   UI threading, or JVM flag behavior.
3. Open only the single matching reference file from the **Capability index** -- do not
   bulk-read every reference up front.
4. For end-to-end wiring of classes and contracts, inspect the matching folder under
   `examples/` alongside its paired reference.
5. Walk the **Pre-flight checklist** before declaring work complete.

For JetBrains IDE `.vmoptions` work, never edit the installation's default file or tune
IDE heap settings to fix a Gradle daemon or test JVM issue. For Java-to-Kotlin conversion,
detect imports first and load only the matching framework guide.

## Boundaries and evidence discipline

- **Static-only examples**: All snippets under `examples/` are minimal original
  integration skeletons illustrating contracts and structure. Do not claim compilation or
  runtime execution without running the target project's own toolchain.
- **No fabricated flags or APIs**: Do not invent Error Prone checker names, IntelliJ EP
  identifiers, or JBR JVM flags. Verify version-sensitive options against the running
  process (`jcmd VM.command_line` and `jcmd VM.flags -all`) before recommending changes.
- **License cleanliness**: Framework guidance for LGPL or commercial ecosystems stays
  conceptual only; use minimal original code in every project change.
- **Process isolation**: Separate IDE boot runtime tuning from application JDK, Gradle
  daemon, build worker, and language-server processes.

## Mental model -- six invariants you must hold

These six invariants explain the majority of production regressions across Java 21+,
Kotlin JVM, and JetBrains IDE tooling.

1. **Immutable ADTs and explicit optionality.** Model domain states with Java `sealed
   interface` + `record` (using defensive `List.copyOf`) or Kotlin `sealed interface` +
   `data class`. Enforce JSpecify `@Nullable` with `NullAway` on Java and ban unflagged
   `!!` (such as Ktor `receive(typeInfo)!!`) on Kotlin.
2. **One primary concurrency model per boundary.** On JDK 21-23 Virtual Threads, guard
   blocking I/O critical sections with `ReentrantLock` acquired immediately before
   `try { ... } finally { unlock(); }` to avoid carrier-thread pinning. On Kotlin, use
   structured coroutines with injected dispatchers and bounded `parMap(concurrency = N)`.
   Pass request-scoped immutable context with `ScopedValue` (or explicit context
   propagation) rather than leaking mutable `ThreadLocal` state.
3. **Never silence discarded futures or locks.** Enable Error Prone checks
   `CheckReturnValue`, `FutureReturnValueIgnored`, `LockNotBeforeTry`,
   `BigDecimalEquals`, and `FloatingPointLiteralPrecision` so lost `CompletableFuture`
   results, leaked locks, and precision bugs fail compilation.
4. **Exact decimal math and lean hot paths.** Construct `BigDecimal` from `String`
   (never `new BigDecimal(double)`) and compare numeric equality with `.compareTo(...)
   == 0` (never `.equals(...)`, which distinguishes `1.0` from `1.00`). Drop boxed
   collections to primitive arrays or Panama FFM segments only after profiling.
5. **EDT confinement and unidirectional UI flow.** In IntelliJ Swing features, keep
   widgets private inside the View, emit semantic intents to a Controller, keep services
   Swing-free, render from immutable state, capture `ModalityState` per operation, and
   cancel work through an owner `CoroutineScope` or `Disposer`.
6. **Diagnose before changing `.vmoptions`.** Treat flag acceptance as compatibility
   evidence only. Confirm the active JBR major and build, isolate the offending process,
   collect thread dump / heap / GC / CPU evidence first, and propose a minimal delta
   with verification and rollback steps.

## Capability index

Start with the single most specific reference below and load companion files only when
the task crosses that boundary.

### Core Java 21+, Kotlin, Concurrency, and Numerics

- [01_core_adts_spring_boot.md](references/01_core_adts_spring_boot.md): Sealed ADTs,
  immutable records, `@AutoConfiguration(proxyBeanMethods = false)`, role-gated
  Actuator endpoints (`ENDPOINT_ADMIN`), Micrometer cardinality split, and core JVM
  style rules.
- [02_core_concurrency_error_prone_numerics.md](references/02_core_concurrency_error_prone_numerics.md):
  Error Prone gates (`CheckReturnValue`, `FutureReturnValueIgnored`, `LockNotBeforeTry`),
  Virtual Threads vs Coroutines vs WebFlux, `ReentrantLock` pinning rules, `BigDecimal`
  safety, memory hot paths, architecture decision matrix, and delivery phase checklists.
- [03_core_ktor_arrow_kotlin_idioms.md](references/03_core_ktor_arrow_kotlin_idioms.md):
  Ktor typed plugins, owned `HttpClient`, zero-copy `ByteReadChannel`, `receiveOrNull`,
  Arrow-kt `Raise<E>`, LIFO `resourceScope`, bounded `parMap`, and `@DslMarker` idioms.

### Java-to-Kotlin Migration (j2k)

- [04_j2k_methodology.md](references/04_j2k_methodology.md): Four-step conversion
  methodology (faithful translation, nullability/mutability audit, collections, idiomatic
  transforms) with five invariants and two-phase git rename workflow.
- [04_j2k_known_issues.md](references/04_j2k_known_issues.md): Kotlin keyword escaping,
  SAM ambiguity, platform types, `@JvmStatic`/`@JvmField`/`@JvmOverloads`, checked
  exceptions (`@Throws`), and generic variance mapping.
- Framework guides under `references/04_j2k_frameworks/`:
  - [SPRING.md](references/04_j2k_frameworks/SPRING.md) |
    [LOMBOK.md](references/04_j2k_frameworks/LOMBOK.md) |
    [HIBERNATE.md](references/04_j2k_frameworks/HIBERNATE.md) |
    [JACKSON.md](references/04_j2k_frameworks/JACKSON.md)
  - [JUNIT.md](references/04_j2k_frameworks/JUNIT.md) |
    [MOCKITO.md](references/04_j2k_frameworks/MOCKITO.md) |
    [RXJAVA.md](references/04_j2k_frameworks/RXJAVA.md) |
    [RETROFIT.md](references/04_j2k_frameworks/RETROFIT.md)
  - [DAGGER-HILT.md](references/04_j2k_frameworks/DAGGER-HILT.md) |
    [GUICE.md](references/04_j2k_frameworks/GUICE.md) |
    [MICRONAUT.md](references/04_j2k_frameworks/MICRONAUT.md) |
    [QUARKUS.md](references/04_j2k_frameworks/QUARKUS.md)

### IntelliJ Plugin Verification Pipeline and Swing Architecture

- [05_intellij_swing_architecture.md](references/05_intellij_swing_architecture.md):
  Level 1/2/3 Swing component architecture, View/Controller/Service ownership, immutable
  UI state, `ModalityState` safety, `CoroutineScope` / `Disposer` teardown, and review
  finding severity rubric.
- Headless verification pipeline references under `references/05_intellij_plugin_pipeline/`:
  - [setup-basics.md](references/05_intellij_plugin_pipeline/setup-basics.md): Gradle v2
    wiring, unified SDK setup, K2 properties, and version bounds.
  - [setup-preview.md](references/05_intellij_plugin_pipeline/setup-preview.md): Shared
    UI source sync and standalone Jewel preview wiring.
  - [setup-snapshot.md](references/05_intellij_plugin_pipeline/setup-snapshot.md):
    Visual regression golden gates and opaque-corner alpha checks.
  - [analysis-api-testing.md](references/05_intellij_plugin_pipeline/analysis-api-testing.md):
    K2 Analysis API headless tests and logged error handling.
  - [headless-preview.md](references/05_intellij_plugin_pipeline/headless-preview.md):
    `renderComposeScene` PNG inspection and golden update discipline.
  - [ide-integration.md](references/05_intellij_plugin_pipeline/ide-integration.md):
    Compose tabs, gutter markers, debounce, PSI writes, and `runCatching` traps.
  - [driver-smoke.md](references/05_intellij_plugin_pipeline/driver-smoke.md): Headful /
    Xvfb Driver UI smoke tests and Swing XML tree inspection.
  - [gotchas.md](references/05_intellij_plugin_pipeline/gotchas.md): Trackpad zoom,
    AS vs IDEA skew, CJK CI fonts, and duplicate source-root bugs.

### JetBrains IDE `.vmoptions` Diagnostics

- [prerequisite-check.md](references/06_jetbrains_vmoptions/prerequisite-check.md):
  Collecting IDE product, active JBR vendor/build, effective flags, and process boundary.
- [gc-options.md](references/06_jetbrains_vmoptions/gc-options.md): Collector
  compatibility, conflict removal, and measured GC latency.
- [memory-options.md](references/06_jetbrains_vmoptions/memory-options.md): Heap, code
  cache, metaspace, and native-memory trade-offs.
- [common-options.md](references/06_jetbrains_vmoptions/common-options.md): Compiler,
  string, thread, diagnostic, and process-boundary flags.
- [performance-validation.md](references/06_jetbrains_vmoptions/performance-validation.md):
  Controlled A/B measurement and post-change verification.

## Common replacement table

| Preferred baseline | Avoid |
| --- | --- |
| `sealed interface` + `record` (`List.copyOf`) | Mutable POJOs with nullable fields |
| `ReentrantLock` immediately before `try/finally` | Blocking I/O inside `synchronized` (JDK 21-23) |
| `new BigDecimal("0.10")` + `.compareTo(...) == 0` | `new BigDecimal(0.1)` / `.equals(...)` |
| `@AutoConfiguration(proxyBeanMethods = false)` | Default CGLIB `proxyBeanMethods = true` |
| Actuator `.hasRole("ENDPOINT_ADMIN")` | `toAnyEndpoint().permitAll()` |
| Owned `HttpClient` + `ByteReadChannel` + `receiveOrNull` | Per-request `HttpClient` / `.toByteArray` / `!!` |
| Arrow `Raise<E>` + LIFO `resourceScope` + `parMap(concurrency = N)` | Expected-error exceptions / unbounded parallel fan-out |
| Swing View emitting semantic intents + `render(state)` | Widget properties queried as application state |

## Pre-flight checklist before declaring work done

- [ ] Domain models use immutable `record` / `data class` + `sealed interface` ADTs with
      exhaustive `switch` / `when` handling.
- [ ] Java builds enforce JSpecify `@Nullable` + `NullAway` and Error Prone
      (`CheckReturnValue`, `FutureReturnValueIgnored`, `LockNotBeforeTry`,
      `BigDecimalEquals`); Kotlin code has zero unflagged `!!`.
- [ ] Spring Boot auto-configurations use `proxyBeanMethods = false`; Actuator endpoints
      require `ENDPOINT_ADMIN`; shared `WebClient.Builder` is cloned before mutation.
- [ ] Blocking I/O on JDK 21-23 Virtual Threads uses `ReentrantLock` inside `try/finally`;
      Arrow `parMap` declares an explicit `concurrency` limit; `BigDecimal` uses `String`
      constructors and `compareTo`.
- [ ] Ktor services reuse an owned `HttpClient`, stream large bodies via
      `ByteReadChannel`, and decode safely with `receiveOrNull`.
- [ ] Java-to-Kotlin conversions follow the checklist in
      [assets/checklist.md](assets/checklist.md), preserve git rename history, and pass
      framework annotation site-target audits.
- [ ] Swing UI code keeps widgets private, confines Swing access to EDT, captures
      `ModalityState` per operation, and tears down listeners/scopes cleanly.
- [ ] `.vmoptions` proposals specify confirmed JBR version/build, minimal delta,
      `jcmd` verification commands, rollback steps, and A/B measurement plan.
- [ ] For architecture intakes, complete [assets/adr-template.md](assets/adr-template.md)
      before scaffolding modules or frameworks.
- [ ] For automated static checks or formal Pass 2 reviews, hand off to the companion
      JVM core gate scanner or read-only review workflow.

## Conventions used across this skill

- "EDT" = Swing Event Dispatch Thread; "BGT" = any non-EDT background thread.
- "JBR" = JetBrains Runtime (the boot JVM running the IDE, distinct from project JDK).
- "j2k" = framework-aware Java-to-Kotlin source conversion.
- "UDF" = unidirectional data flow (View intents -> Controller -> immutable State render).
- Default visibility to package-private (Java) or `internal` (Kotlin); reserve `public`
  for intentional exported API surfaces.

## Where to look inside this skill

- `references/` -- capability-indexed deep dives and framework migration guides.
- `assets/adr-template.md` -- 1-page MADR ADR + EARS intake template.
- `assets/checklist.md` -- post-conversion Java-to-Kotlin verification checklist.
- `scripts/scaffold.sh` and `scripts/verify.sh` -- IntelliJ Jewel/K2 AA plugin scaffold
  and 6-channel verification helpers (run as-is when working in a supported bash host).
- `examples/virtual_threads_sealed_adt/` -- Java 21+ sealed ADT, `ReentrantLock`,
  `ScopedValue`, safe `BigDecimal`, and non-proxied Spring Boot configuration skeleton.
- `examples/ktor_arrow_raise/` -- Kotlin Ktor typed plugin, `ByteReadChannel`, owned
  `HttpClient`, Arrow `Raise<E>`, LIFO `resourceScope`, and bounded `parMap`.
- `examples/intellij_swing_udf/` -- IntelliJ Swing feature wrapper with View,
  Controller, immutable State, `ModalityState`, and `CoroutineScope` cleanup.
