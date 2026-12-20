# Virtual Threads, Error Prone, BigDecimal Numerics, and Delivery Checklists

## Error Prone, Virtual Threads, and Concurrency

## 02. Error Prone, Virtual Threads & JVM Concurrency

### Contents

- [1. High-Value Error Prone Compile-Time Gates](#1-high-value-error-prone-compile-time-gates)
- [2. `ReentrantLock` + `try-finally` Discipline](#2-reentrantlock--try-finally-discipline)
- [3. Virtual Threads vs Coroutines vs WebFlux](#3-virtual-threads-vs-coroutines-vs-webflux)
- [4. Anti-Patterns](#4-anti-patterns)
- [5. Checklist](#5-checklist)

### 1. High-Value Error Prone Compile-Time Gates

Promote these checks to `ERROR` in Maven/Gradle builds:

- **`CheckReturnValue`**: catches silently ignored immutable updates (`str.trim`,
 `list.plus(...)`, `Status` objects).
- **`FutureReturnValueIgnored`**: catches fire-and-forget `CompletableFuture` /
 `ExecutorService.submit` calls that swallow exceptions silently.
- **`LockNotBeforeTry`**: ensures `lock.lock` executes strictly *before*
 `try {... } finally { lock.unlock; }` so a failed lock acquisition never
 unlocks an unheld lock.
- **`BigDecimalEquals`** & **`FloatingPointLiteralPrecision`**: catches numeric
 precision defects (see Playbook `04`).

### 2. `ReentrantLock` + `try-finally` Discipline

Always prefer `ReentrantLock` (never `synchronized` around blocking I/O on
Java 21 virtual threads, which pins the carrier platform thread in Java 21;
Java 24 addresses JEP 491 pinning, but `ReentrantLock` remains portable across
JDK 21 LTS estates). Always bound thread pools and queues explicitly.

### 3. Virtual Threads vs Coroutines vs WebFlux

| Model | Style | Best Fit | Key Watch-Out |
| --- | --- | --- | --- |
| Virtual Threads (Java 21) | Imperative blocking I/O | Existing JDBC/Servlet Spring stacks | Carrier pinning (`synchronized` in JDK 21), `ThreadLocal` bloat |
| Kotlin Coroutines | Structured `suspend` + `Flow` | Kotlin backends, Ktor, Arrow-kt | Cancellation cooperativity, dispatcher choice (`Dispatchers.IO`) |
| Reactive WebFlux | Non-blocking operators | Existing Reactor pipelines | Steep debugging / stack-trace complexity |

### 4. Anti-Patterns

- `[-]` Discarding `CompletableFuture` / `ExecutorService.submit` return values.
- `[-]` Acquiring locks inside `try { lock.lock;... }` (`LockNotBeforeTry`).
- `[-]` Wrapping blocking JDBC/HTTP calls inside `synchronized` on JDK 21 virtual threads.

### 5. Checklist

- `[+]` Error Prone `CheckReturnValue`, `FutureReturnValueIgnored`, `LockNotBeforeTry` at `ERROR`.
- `[+]` `ReentrantLock` outside `try`, released in `finally`.
- `[+]` One concurrency model chosen consistently per service layer.

## JVM Numerics, BigDecimal, and Memory

## 04. JVM Numerics, `BigDecimal` Traps & Native Memory

### Contents

- [1. `BigDecimal` Precision & Equality Traps (Subject B Link)](#1-bigdecimal-precision--equality-traps-subject-b-link)
- [2. Primitive Boxing, GC Pressure & Escape Analysis](#2-primitive-boxing-gc-pressure--escape-analysis)
- [3. Off-Heap Native Interop (`ByteBuffer` & Panama FFM)](#3-off-heap-native-interop-bytebuffer--panama-ffm)
- [4. Anti-Patterns](#4-anti-patterns)
- [5. Checklist](#5-checklist)

### 1. `BigDecimal` Precision & Equality Traps (Subject B Link)

Apply Subject B exact-arithmetic discipline on the JVM:

- **Never use `new BigDecimal(0.1)`**: passes binary64 `0.10000000000000000555...`
 into `BigDecimal`. Always use `new BigDecimal("0.1")` or `BigDecimal.valueOf(0.1)`
 (which stringifies first).
- **Never use `a.equals(b)` for numeric equality**: `new BigDecimal("1.0").equals(new BigDecimal("1.00"))`
 returns **`false`** because scale differs! Use **`a.compareTo(b) == 0`**, and
 enable Error Prone's `BigDecimalEquals` check.
- Always supply an explicit `MathContext` or `(scale, RoundingMode)` on
 `BigDecimal.divide(...)` to avoid `ArithmeticException` on non-terminating
 decimals like `1 / 3`.

### 2. Primitive Boxing, GC Pressure & Escape Analysis

Generic collections (`List<Double>`, `Map<Long, Integer>`) box every element as
a 16--24 byte heap object. For hot numeric/DSP/ML loops on the JVM:

- Use contiguous primitive arrays (`double[]`, `float[]`, `int[]`, `FloatArray`),
 Vector API (`jdk.incubator.vector`), or specialized primitive maps.
- Watch JDK evolution carefully (Project Valhalla value types are preview/future
 work -- keep production code on standard Java 21 LTS primitives today).

### 3. Off-Heap Native Interop (`ByteBuffer` & Panama FFM)

Prefer Java 22+ `Arena` / Foreign Function & Memory (`FFM`) confined arenas or
explicitly scoped `ByteBuffer` pools over legacy `sun.misc.Unsafe` or JNI
boilerplate. Always close native scopes deterministically (`try-with-resources`)
so off-heap tensor/IO buffers never leak (cf. DJL `NDManager.newSubManager`).

### 4. Anti-Patterns

- `[-]` `new BigDecimal(double)` and `bigDecimal.equals(other)`.
- `[-]` `BigDecimal.divide(divisor)` without explicit `RoundingMode`.
- `[-]` Boxing millions of floats into `ArrayList<Float>` in hot pipelines.

### 5. Checklist

- `[+]` String `BigDecimal` constructors, `compareTo == 0`, explicit `RoundingMode`.
- `[+]` Error Prone `BigDecimalEquals` and `FloatingPointLiteralPrecision` enabled.
- `[+]` Primitive arrays + deterministic `try-with-resources` off-heap buffer scopes.

## Architecture Decision Matrix

## Java 21+ & Kotlin JVM Decision Matrix

Use after gathering answers to Questions 1--6.

| Option | Apply When | Do NOT Apply When | Key Risk | Trade-Off |
| --- | --- | --- | --- | --- |
| **Java 21+ Virtual Threads (JEP 444)** | Blocking-style JDBC/HTTP I/O services wanting simple imperative code | CPU-bound compute or native/synchronized pinning hotspots | Carrier pinning with `synchronized` (use `ReentrantLock`) | Minimal refactor cost |
| **Kotlin Coroutines + `Arrow Resource`** | Structured cancellation, LIFO cleanup, bounded `parMap(concurrency = N)` | Blocking legacy Java libraries without dispatcher isolation | Leaking `GlobalScope` or missing `CancellationException` rethrow | Explicit structured concurrency |
| **Spring WebFlux (Reactive)** | Existing reactive end-to-end R2DBC/WebClient stacks | Simple CRUD better served by Virtual Threads | Steep debugging & context-propagation complexity | Fine-grained backpressure |
| **Spring Boot (`proxyBeanMethods = false`)** | Rich enterprise ecosystem, Actuator, Security, OTel starters | Ultra-minimal memory/startup edge CLI | Actuator `permitAll` exposure or shared `WebClient.Builder` mutation | Mature batteries-included |
| **Ktor (Typed Plugins + `ByteReadChannel`)** | Kotlin-first services needing lean multiplatform HTTP & zero-copy streaming | Heavy Spring-only enterprise integrations | Calling `receiveNullable!!` instead of `receiveOrNull` | Small footprint, idiomatic Kotlin |
| **Arrow-kt `Raise<E>` / Sealed Records** | Expected domain errors without exception overhead (Subject A effect link) | Unchecked throwing across module boundaries | Mixing `Either`, `Raise`, and exceptions in one service | Exhaustive compile-time checks |

### Anti-Patterns to Reject Explicitly in ADR

- `[-]` Exposing Spring Boot Actuator with `.permitAll` instead of admin RBAC.
- `[-]` Mutating a shared `WebClient.Builder` across requests or threads.
- `[-]` Comparing `BigDecimal` values with `.equals` instead of `compareTo == 0` (violates Subject B).
- `[-]` Using Kotlin `!!` or ignoring `CheckReturnValue` / `FutureReturnValueIgnored` diagnostics.
- `[-]` Putting high-cardinality IDs (user ID, request ID) into Micrometer metric tags.

## Phase Exit Checklists

## Phase Checklists: Java 21+ & Kotlin (JVM) Delivery Pipeline

`Source:

### Contents

- [Phase 1: Frame](#phase-1-frame)
- [Phase 2: Concurrency & Surface Gate](#phase-2-concurrency--surface-gate)
- [Phase 3: Service / ADT Build](#phase-3-service--adt-build)
- [Phase 4: Security, Nullability & Numeric Audit](#phase-4-security-nullability--numeric-audit)
- [Phase 5: Hygiene + Static Gates / Tests](#phase-5-hygiene--static-gates--tests)
- [Phase 6: Ship](#phase-6-ship)

### Phase 1: Frame

- [ ] Target JVM runtime confirmed (Java `21+` LTS and/or Kotlin version).
- [ ] Concurrency model selected intentionally: Virtual Threads (imperative Spring) vs. Coroutines (Ktor/KMP) vs. WebFlux (full Reactor backpressure).
- [ ] Numeric hot-path profiling need checked: primitive arrays / `MemorySegment` / Panama FFM vs. boxed generic collections.

### Phase 2: Concurrency & Surface Gate

- [ ] **GATE-1** approved before choosing WebFlux, adding native FFM bindings, or exporting new public library APIs.
- [ ] Domain outcomes modeled with immutable `record`/`data class` + `sealed interface` ADTs (defensive `List.copyOf`).
- [ ] Spring Boot auto-config sets `@AutoConfiguration(proxyBeanMethods = false)` with explicit `@ConditionalOnClass`/`@ConditionalOnMissingBean`.
- [ ] Downstream fan-out limits planned via bounded `parMap(concurrency = N)` / `Semaphore(N)`.

### Phase 3: Service / ADT Build

- [ ] Exhaustive `switch`/`when` handles every `sealed interface` branch without catch-all masking.
- [ ] `Error Prone` + `NullAway` + `-Werror` configured with `CheckReturnValue`, `FutureReturnValueIgnored`, and `LockNotBeforeTry`.
- [ ] Virtual-Thread blocking sections use `ReentrantLock` (avoiding `synchronized` carrier pinning pre-JDK 24).
- [ ] Micrometer sends high-cardinality attributes strictly to traces (not metrics) and propagates `ThreadLocal` context across async hops.
- [ ] Ktor uses typed `Plugin` pipelines, owned/reused `HttpClient`, streaming `ByteReadChannel`, and `receiveOrNull`.
- [ ] Arrow-kt uses `Raise<E>` typed errors (zero stack-trace exceptions) and LIFO `Resource` scopes.

### Phase 4: Security, Nullability & Numeric Audit

- [ ] **GATE-2** approved before changing Actuator exposure, auth filters, financial `BigDecimal` math, or fan-out limits.
- [ ] Spring Actuator `EndpointRequest.toAnyEndpoint` gated behind `.hasRole("ENDPOINT_ADMIN")` -- zero `permitAll`.
- [ ] Zero mutation of shared `WebClient.Builder` across unrelated clients.
- [ ] Zero Kotlin `!!` or Ktor `receive(typeInfo)!!`; Java nullability enforced via JSpecify `@Nullable` + `NullAway`.
- [ ] Zero discarded `CompletableFuture` return values.
- [ ] All monetary/exact math uses `BigDecimal.compareTo` and `String` constructors -- zero `BigDecimal.equals` or `new BigDecimal(double)`.
- [ ] Zero unbounded `parMap` fan-out.

### Phase 5: Hygiene + Static Gates / Tests

- [ ] Retry counter tracked (max **3** fix cycles before escalating).
- [ ] **JVM hygiene gate -- Nullability**: Zero `!!`, unchecked Java nulls, or suppressed `NullAway` errors.
- [ ] **JVM hygiene gate -- Immutability**: Immutable `record`/`data class` + `List.copyOf` domain models.
- [ ] **JVM hygiene gate -- Zero-copy**: `ByteReadChannel` streaming and primitive arrays/`MemorySegment` on hot paths over `.toByteArray` / boxed `List<Double>`.
- [ ] **JVM hygiene gate -- Accessibility**: Package-private / `internal` defaults; `public` reserved strictly for exported API contracts.
- [ ] Concurrency, coroutine cancellation (`Resource` LIFO cleanup), and `BigDecimal` scale tests (`1.0` vs `1.00`) pass.

### Phase 6: Ship

- [ ] **GATE-3** approved before deploying or publishing artifacts.
- [ ] Spring AOT/CDS or GraalVM reachability metadata verified (if enabled).
- [ ] Rollback container/version pinned; Pass 2 read-only audit handed off to an independent read-only Pass 2 audit independent read-only Pass 2 audit.
