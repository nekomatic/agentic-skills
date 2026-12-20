# Java & Kotlin (JVM) Engineering Best Practices

- **Domain**: `multi-language-engineering` (Subject C, Doc 2/4 -- Active for Stage 4 platform-specific skills)
- **Target Scope**: Java 21+ (LTS / Virtual Threads) and Kotlin (JVM / Multiplatform) across Spring Boot, Error Prone, Ktor, and Arrow-kt
- **Side**: Server / Client / Shared Libraries
- **Justification Rubric**: [`../methodology.md`](../../methodology.md)
- **Primary Evidence**: `INV-020/02`: INV-020 Slice 2: Java & Kotlin JVM Idioms (`P01`--`P15`)
- **Upstream Cross-References**: Subject A [`type-systems-inference-and-effects.md`](../../pl/compilers-types-vms/type-systems-inference-and-effects.md), [`bytecode-vms-jit-and-resumable-state-machines.md`](../../pl/compilers-types-vms/bytecode-vms-jit-and-resumable-state-machines.md); Subject B [`numeric-formats-and-hardware-precision.md`](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md)

---

## 1. Context & When to Apply

Modern JVM backends balance two distinct concurrency and ecosystem models: imperative Java 21+ services (`Spring Boot`, `RestClient`, Virtual Threads) enforced by static bug checkers (`Error Prone` + `NullAway`), and coroutine-native Kotlin/Multiplatform services (`Ktor`, `Arrow-kt`). Both inherit classic JVM hazards: reference nullability, boxing/GC overhead, `BigDecimal` scale traps, `ThreadLocal` context loss across async boundaries, and permissive sample security defaults.

Apply this guidance when building or reviewing:
- Spring Boot auto-configurations, Actuator security policies, Micrometer instrumentation, and HTTP clients.
- Java static-analysis gates (`Error Prone`, `NullAway`, `-Werror`) and lock/concurrency idioms on Virtual Threads.
- Kotlin/Ktor servers and clients, streaming I/O (`ByteReadChannel`), and Arrow-kt typed errors / resource scopes.
- JVM numeric, financial (`BigDecimal`), or inference-hosting (`DJL`/`ONNX Runtime`) workloads.

**License & Scope Hygiene**: All four inspected upstream repos (`spring-projects/spring-boot @ 3b8ef95`, `google/error-prone @ 3f8f255`, `ktorio/ktor @ 8e2dd49`, `arrow-kt/arrow @ cf59339`) are **Apache-2.0**. All code snippets below are minimal, **original**, license-clean illustrative examples.

---

## 2. Decision & Justification Matrix ([+] vs. [ ] vs. [-])

| ID | Status | Pattern / Decision | Evidence (`INV-020/02`) | 5-Pillar Rationale Summary |
|---|---|---|---|---|
| `BP-01` | `[+]` | Immutable `record`/`data class`, `sealed interface` ADTs & explicit optionality | Sec 2, `P09` + Subject A | Eliminates mutation races, exhaustive `switch`/`when` catches missing states, and avoids unflagged `!!` / null-forgiving operators. |
| `BP-02` | `[+]` | Non-proxied `@AutoConfiguration(proxyBeanMethods = false)` & conditional wiring | `P01` | Removes CGLIB runtime subclass proxies; improves startup time, GraalVM AOT/CDS compatibility, and override clarity. |
| `BP-03` | `[+]` | Role-gated Spring Actuator security (`.hasRole("ENDPOINT_ADMIN")`) | `P02` | Prevents exposure of `/env`, `/heapdump`, `/beans`, and `/mappings` operational secrets and topology. |
| `BP-04` | `[+]` | Micrometer cardinality split & explicit async context propagation | `P03` | Stops metric explosions by sending high-cardinality tags to traces only; restores `ThreadLocal` context across reactive/async hops. |
| `BP-05` | `[+]` | Error Prone gates (`CheckReturnValue`, `FutureReturnValueIgnored`, `LockNotBeforeTry`) | `P05`, `P06` | Rejects silently dropped exceptions/values and lock leaks at compile time; pairs `ReentrantLock` with Virtual Threads. |
| `BP-06` | `[+]` | JVM numeric safety (`BigDecimal.compareTo`, `String` constructors, literal-precision checks) | `P07` + Subject B | Fixes `1.0 != 1.00` scale bugs and prevents binary `double` literal truncation before `BigDecimal` conversion. |
| `BP-07` | `[+]` | Ktor typed `Plugin` pipelines, owned `HttpClient` & zero-copy `ByteReadChannel` | `P08`, `P09` | Reuses pooled sockets cleanly, avoids full-body `.toByteArray()` heap spikes, and handles empty bodies via `receiveOrNull`. |
| `BP-08` | `[+]` | Arrow-kt `Raise<E>` typed errors & LIFO `Resource` scope | `P10`, `P11` + Subject A | Zero-stack-trace effect-capability error handling and coroutine-cancellation-safe reverse-order cleanup. |
| `BP-09` | `[+]` | Bounded structured parallelism (`parMap(concurrency = N)` & `parMapOrAccumulate`) | `P12` | Caps downstream pressure via `Semaphore(N)`, cancels siblings on failure, and accumulates validation errors cleanly. |
| `CP-01` | `[ ]` | Java 21+ Virtual Threads (JEP 444) vs Kotlin Coroutines vs WebFlux | `P13` | Pick Virtual Threads for imperative Spring, Coroutines for KMP/Ktor greenfield, WebFlux only for full Reactor backpressure. |
| `CP-02` | `[ ]` | JVM boxing, Valhalla & primitive arrays / Panama FFM for numeric hot paths | `P14` + Subject B | Generic `List<Double>` hurts GC/SIMD; drop to primitive arrays, `MemorySegment`, or native bindings for ML/DSP kernels. |
| `AP-01` | `[-]` | Spring Actuator `toAnyEndpoint().permitAll()` & mutating shared `WebClient.Builder` | `P02`, `P04` | Leaks sensitive operational dumps and cross-contaminates headers/base URLs across unrelated HTTP clients. |
| `AP-02` | `[-]` | Ktor `receive(typeInfo)!!`, Kotlin `!!` & unchecked Java nullability | `P09`, `P15` | Turns expected empty/absent payloads into runtime `NullPointerException` crashes. |
| `AP-03` | `[-]` | Discarded `CompletableFuture` returns & `synchronized` blocking pinning | `P05`, `P06`, `P15` | Silently swallows background failures and pins Virtual Thread carrier threads prior to JDK 24 JEP 491. |
| `AP-04` | `[-]` | `BigDecimal.equals`, `new BigDecimal(double)` & unbounded `parMap` fan-out | `P07`, `P12`, `P15` | Causes subtle financial mismatches and overwhelms downstream databases/APIs under spike traffic. |

---

## 3. Recommended Best Practices ([+]) & Conditional Patterns ([ ])

### `BP-01`: Immutable `record`/`data class`, `sealed interface` ADTs & Explicit Optionality `[+]`
- **Evidence**: `INV-020/02` Sec 2, `P09`; Subject A [`type-systems-inference-and-effects.md`](../../pl/compilers-types-vms/type-systems-inference-and-effects.md).
- **Why Best Practice**:
  1. *Correctness*: Java `sealed interface` + `record` (with defensive `List.copyOf`) and Kotlin `sealed interface` + `data class` turn illegal domain states into unrepresentable types verified by exhaustive `switch`/`when`.
  2. *Security*: Eliminates unvalidated mutability and unexpected `NullPointerException` paths (use JSpecify `@Nullable` + `NullAway` on Java; `T` vs `T?` without `!!` on Kotlin).
  3. *Performance*: Immutable DTOs share safely across Virtual Threads and coroutines with zero defensive locking.
  4. *Maintainability*: Matches C# `sealed record` and Rust `enum` modeling across polyglot services.
  5. *Cost/Licensing*: Built directly into Java 21+ and Kotlin language specs.
- **Why Not Alternatives**: Mutable POJOs with nullable fields scatter defensive checks across every layer and break exhaustive compiler checks.

```java
// Original illustrative example: immutable nominal ADT with exhaustive switch (Java 21+)
public sealed interface OrderOutcome permits OrderOutcome.Accepted, OrderOutcome.Rejected {
    record Accepted(String orderId, java.util.List<String> lines) implements OrderOutcome {
        public Accepted { lines = java.util.List.copyOf(lines); }
    }
    record Rejected(String reasonCode) implements OrderOutcome {}
}
```

### `BP-02`: Non-Proxied `@AutoConfiguration(proxyBeanMethods = false)` & Conditional Wiring `[+]`
- **Evidence**: `INV-020/02` `P01` (`spring-projects/spring-boot @ 3b8ef95`, `AutoConfiguration.java`).
- **Why Best Practice**:
  1. *Correctness*: Explicit `@ConditionalOnClass` / `@ConditionalOnMissingBean` lets application beans override defaults predictably without fragile ordering hacks.
  2. *Security*: Reduces dynamic bytecode generation surface.
  3. *Performance*: Eliminates CGLIB runtime subclass proxies, shrinking startup latency and heap overhead.
  4. *Maintainability*: Pairs cleanly with Spring AOT, GraalVM native images, and CDS class-data sharing.
  5. *Cost/Licensing*: Lower container cold-start and memory footprint in cloud deployments (`Apache-2.0`).
- **Why Not Alternatives**: Default `proxyBeanMethods = true` forces runtime CGLIB proxying even when beans never invoke sibling `@Bean` methods directly.

### `BP-03`: Role-Gated Spring Actuator Endpoint Security `[+]`
- **Evidence**: `INV-020/02` `P02` (`spring-projects/spring-boot @ 3b8ef95`, `typical/MySecurityConfiguration.java`).
- **Why Best Practice**:
  1. *Correctness*: Separates unauthenticated liveness/readiness probes (if explicitly exposed) from privileged diagnostic endpoints.
  2. *Security*: Restricting `EndpointRequest.toAnyEndpoint()` to `.hasRole("ENDPOINT_ADMIN")` blocks unauthorized scraping of `/env`, `/heapdump`, `/beans`, and `/mappings`.
  3. *Performance*: Prevents unauthenticated callers from triggering expensive heap-dump or thread-dump DoS endpoints.
  4. *Maintainability*: Centralizes operational authorization in one explicit `SecurityFilterChain`.
  5. *Cost/Licensing*: Prevents incident-response leaks from copied sample configurations.
- **Why Not Alternatives**: Leaving Actuator open or copying `exposeall`'s `.permitAll()` leaks credentials and internal topology (see `AP-01`).

```java
// Original illustrative example: role-gated Spring Actuator security filter chain
@Bean
SecurityFilterChain actuatorChain(HttpSecurity http) throws Exception {
    return http
        .securityMatcher(EndpointRequest.toAnyEndpoint())
        .authorizeHttpRequests(auth -> auth
            .requestMatchers(EndpointRequest.to("health")).permitAll()
            .anyRequest().hasRole("ENDPOINT_ADMIN"))
        .httpBasic(Customizer.withDefaults())
        .build();
}
```

### `BP-04`: Micrometer Cardinality Separation & Explicit Async Context Propagation `[+]`
- **Evidence**: `INV-020/02` `P03` (`spring-projects/spring-boot @ 3b8ef95`, `observability.adoc`).
- **Why Best Practice**:
  1. *Correctness*: Attaching `ThreadLocal` observation context across async/executor hops via `ContextPropagatingTaskDecorator` or `spring.reactor.context-propagation=auto` preserves distributed trace IDs accurately.
  2. *Security*: Keeping user IDs, raw URLs, and request tokens out of metric labels avoids accidental PII sprawl in long-retention metric backends.
  3. *Performance*: Routing **low-cardinality tags** to metrics + traces and **high-cardinality tags** to traces only prevents Prometheus/OTel time-series explosions.
  4. *Maintainability*: Aligns directly with `.NET` `Activity`/OTel cardinality hygiene.
  5. *Cost/Licensing*: Controls observability vendor cardinality billing (`FinOps`).
- **Why Not Alternatives**: Relying on implicit `ThreadLocal` propagation silently severs trace spans across reactive operators and `@Async` pools.

### `BP-05`: Error Prone Compile-Time Gates (`CheckReturnValue`, `FutureReturnValueIgnored`, `LockNotBeforeTry`) `[+]`
- **Evidence**: `INV-020/02` `P05`, `P06` (`google/error-prone @ 3f8f255`, `CheckReturnValue.java`, `FutureReturnValueIgnored.java`, `LockNotBeforeTry.java`).
- **Why Best Practice**:
  1. *Correctness*: `CheckReturnValue` (`ERROR` severity) catches dropped results on immutable/pure types; `FutureReturnValueIgnored` catches fire-and-forget `CompletableFuture`/`ListenableFuture` values that silently swallow exceptions; `LockNotBeforeTry` guarantees `lock.lock()` precedes `try { ... } finally { lock.unlock(); }` with zero throwing expressions in between.
  2. *Security*: Prevents permanently held locks (deadlock DoS) and undetected failed authorization/audit futures.
  3. *Performance*: Zero runtime cost -- enforced entirely inside `javac`.
  4. *Maintainability*: Direct JVM equivalent to Roslyn `NetAnalyzers` + `TreatWarningsAsErrors`.
  5. *Cost/Licensing*: Catches bug classes before code review (`Apache-2.0`).
- **Why Not Alternatives**: Manual code review misses ignored futures and lock-before-try gaps reliably at scale (see `AP-03`).

```java
// Original illustrative example: ReentrantLock immediately before try-finally (Virtual-Thread friendly)
lock.lock();
try {
    return performBlockingIo();
} finally {
    lock.unlock();
}
```

### `BP-06`: JVM Numeric Safety (`BigDecimal.compareTo`, `String` Constructors & Literal Checks) `[+]`
- **Evidence**: `INV-020/02` `P07` (`google/error-prone @ 3f8f255`, `BigDecimalEquals.java`, `FloatingPointLiteralPrecision.java`); Subject B [`numeric-formats-and-hardware-precision.md`](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md).
- **Why Best Practice**:
  1. *Correctness*: `BigDecimal.equals` compares **scale plus value** (`new BigDecimal("1.0").equals(new BigDecimal("1.00")) == false`); always compare numeric equality via `compareTo(...) == 0`. Enable `FloatingPointLiteralPrecision` and `BigDecimalLiteralDouble` to reject lossy binary literals (`new BigDecimal(0.1)`).
  2. *Security*: Prevents billing, tax, and ledger discrepancies that evade casual tests.
  3. *Performance*: Static compile-time check with zero runtime overhead.
  4. *Maintainability*: Aligns JVM decimal hygiene with Subject B precision engineering.
  5. *Cost/Licensing*: Eliminates expensive financial reconciliation bugs.
- **Why Not Alternatives**: `equals` on `BigDecimal` or binary-`double` constructors silently corrupt monetary invariants (see `AP-04`).

### `BP-07`: Ktor Typed `Plugin` Pipelines, Owned `HttpClient` & Zero-Copy `ByteReadChannel` `[+]`
- **Evidence**: `INV-020/02` `P08`, `P09` (`ktorio/ktor @ 8e2dd49`, `ApplicationPlugin.kt`, `HttpClient.kt`, `ApplicationReceiveFunctions.kt`).
- **Why Best Practice**:
  1. *Correctness*: Composable, strongly typed `Plugin<in TPipeline, out TConfiguration, TPlugin>` extensions keyed by `AttributeKey` avoid reflection magic; `receiveOrNull<T>()` handles absent/empty bodies explicitly instead of crashing.
  2. *Security*: Bounding streaming reads from `ByteReadChannel` prevents unbounded request-body OOM DoS.
  3. *Performance*: Reusing a single owned `HttpClient` (closed on shutdown via `client.close()`) preserves connection pools and coroutine contexts; streaming `receiveChannel()` avoids allocating whole-body `ByteArray` buffers.
  4. *Maintainability*: Works identically across JVM, native, and WebAssembly multiplatform targets (mirrors `.NET` `IHttpClientFactory` + `PipeReader`).
  5. *Cost/Licensing*: `Apache-2.0`; dramatically lowers GC pressure on large uploads/downloads.
- **Why Not Alternatives**: Creating an `HttpClient` per request exhausts sockets; calling `receive(typeInfo)` hides an internal `!!` crash (see `AP-02`).

```kotlin
// Original illustrative example: safe optional receive + streaming read in Ktor
suspend fun handleUpload(call: ApplicationCall) {
    val channel: ByteReadChannel = call.receiveChannel()
    processBoundedStream(channel, maxBytes = 4L * 1024 * 1024)
    val meta: UploadMeta? = call.receiveOrNull()
    if (meta == null) {
        call.respond(HttpStatusCode.BadRequest, "Missing metadata")
        return
    }
    call.respond(HttpStatusCode.Accepted)
}
```

### `BP-08`: Arrow-kt Capability-Based `Raise<E>` Typed Errors & LIFO `Resource` Scope `[+]`
- **Evidence**: `INV-020/02` `P10`, `P11` (`arrow-kt/arrow @ cf59339`, `Raise.kt`, `Either.kt`, `Resource.kt`); Subject A [`type-systems-inference-and-effects.md`](../../pl/compilers-types-vms/type-systems-inference-and-effects.md).
- **Why Best Practice**:
  1. *Correctness*: `Raise<E>` brings **Subject A algebraic effect-row discipline** directly to Kotlin: the same `context(Raise<OrderError>)` or `Raise<OrderError>.()` function runs unchanged under `either {}`, `effect {}`, or `recover {}`, exposing failures in signatures without checked-exception lambda friction. `resourceScope` guarantees **reverse-order (LIFO)** `suspend` cleanup on success, exception, or coroutine cancellation (`NonCancellable` context).
  2. *Security*: Prevents leaked sockets/locks/temp files during cancelled requests.
  3. *Performance*: Short-circuiting `raise(err)` avoids JVM stack-trace capture overhead on expected domain errors.
  4. *Maintainability*: Eliminates nested `try-with-resources` pyramids and monad-transformer clutter; matches C# `await using` and Rust `Drop`.
  5. *Cost/Licensing*: Multiplatform `Apache-2.0`; concrete `Either<E, A>` stays reserved for public API boundaries.
- **Why Not Alternatives**: Throwing exceptions for validation/domain control flow pays stack-trace cost and hides failure paths from callers.

```kotlin
// Original illustrative example: Raise<E> typed error + LIFO Resource cleanup
sealed interface DomainError { data object NotFound : DomainError }

suspend fun Raise<DomainError>.loadItem(id: String): Item =
    resourceScope {
        val conn = install({ acquireConn() }) { c, _ -> c.closeSuspend() }
        ensureNotNull(conn.find(id)) { DomainError.NotFound }
    }
```

### `BP-09`: Bounded Structured Parallelism (`parMap(concurrency = N)` & `parMapOrAccumulate`) `[+]`
- **Evidence**: `INV-020/02` `P12` (`arrow-kt/arrow @ cf59339`, `ParMap.kt`).
- **Why Best Practice**:
  1. *Correctness*: Wraps `coroutineScope { map { async { ... } }.awaitAll() }` so sibling coroutines cancel deterministically when one fails; `parMapOrAccumulate` collects *all* logical failures into `Either<NonEmptyList<E>, List<B>>` (or `Either<E, List<B>>` via `flattenOrAccumulate`) instead of stopping at the first error.
  2. *Security*: Built-in `Semaphore(concurrency)` cap protects downstream services and database pools against traffic-amplification DoS.
  3. *Performance*: Tunes throughput without saturating carrier threads or connection pools.
  4. *Maintainability*: Direct Kotlin parallel to `.NET` `Parallel.ForEachAsync` (`MaxDegreeOfParallelism`).
  5. *Cost/Licensing*: Prevents cascading retry storms during batch spikes.
- **Why Not Alternatives**: Calling unbounded `parMap` over large input lists floods downstream APIs (see `AP-04`).

### `CP-01`: Java 21+ Virtual Threads (JEP 444) vs Kotlin Coroutines vs WebFlux `[ ]`
- **Evidence**: `INV-020/02` `P13` (`openjdk.org/jeps/444`, `spring-projects/spring-boot`, `ktorio/ktor`, `arrow-kt/arrow`).
- **Apply Only When**:
  - **Virtual Threads + imperative `RestClient`/Spring MVC**: existing synchronous Java codebases scaling I/O concurrency with simple stack traces (replace `synchronized` around blocking I/O with `ReentrantLock` prior to JDK 24 JEP 491, and limit `ThreadLocal` allocations!).
  - **Kotlin Coroutines (`Ktor`/`Arrow`)**: greenfield Kotlin or multiplatform services wanting explicit `suspend` coloring and low per-task memory.
  - **Reactive WebFlux**: pipelines requiring full Reactor backpressure operators end to end.
- **Do NOT Apply When**: Mixing blocking JDBC calls directly on WebFlux event-loop threads, or holding `synchronized` monitors across network I/O on JDK 21--23 Virtual Threads.
- **Why Conditional (5-Pillar Trade-Off)**: Each model optimizes a different axis (migration cost vs memory/KMP portability vs streaming backpressure).

### `CP-02`: JVM Boxing, Project Valhalla & Numeric Hot-Path Arrays / Panama FFM `[ ]`
- **Evidence**: `INV-020/02` `P14`; Subject B [`numeric-formats-and-hardware-precision.md`](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md).
- **Apply Only When**: Standard business/API workloads may safely use generic collections (`List<Double>`, `Map<Long, Float>`) and Kotlin single-field `value class`. For high-throughput numeric, ML, or DSP inner loops, switch to primitive arrays (`float[]`/`double[]`), `MemorySegment` + Panama FFM (`ONNX Runtime`, `DJL`), or native kernels.
- **Do NOT Apply When**: Feeding large tensor or audio sample arrays through boxed `List<Float>` collections inside GC-sensitive loops.
- **Why Conditional (5-Pillar Trade-Off)**: Until Project Valhalla value classes ship GA, JVM generics box primitives on the heap, trading simplicity for GC pressure and lost SIMD contiguity.

---

## 4. Non-Best-Practices & Anti-Patterns ([-])

### `AP-01`: Spring Actuator `toAnyEndpoint().permitAll()` & Mutating Shared `WebClient.Builder` `[-]`
- **Evidence**: `INV-020/02` `P02`, `P04` (`spring-projects/spring-boot @ 3b8ef95`, `exposeall/MySecurityConfiguration.java`, `rest-client.adoc`).
- **What It Looks Like**: Copying `EndpointRequest.toAnyEndpoint()` paired with `.anyRequest().permitAll()` from the `exposeall` sample, or injecting one `WebClient.Builder` and mutating its headers/filters/base URL across unrelated callers.
- **Why It Is a Bad Practice**: Exposes sensitive runtime state (`/env`, `/heapdump`, `/mappings`) publicly and silently leaks headers/auth filters across unrelated HTTP clients because `WebClient.Builder` is **stateful**.
- **Replace With**: Role-gate Actuator endpoints (`BP-03`), call `.clone()` (or inject a fresh builder) per client, and prefer imperative `RestClient` on non-reactive / Virtual Thread services.

### `AP-02`: Ktor `receive(typeInfo)!!`, Unflagged Kotlin `!!` & Missing Java Nullability Gates `[-]`
- **Evidence**: `INV-020/02` `P09`, `P15` (`ktorio/ktor @ 8e2dd49`, `ApplicationReceiveFunctions.kt` L147).
- **What It Looks Like**: Calling `call.receive(typeInfo)` (which internally executes `receiveNullable(typeInfo)!!`) on optional/empty request bodies, using `!!` in Kotlin handlers, or omitting JSpecify `@Nullable` + `NullAway` on Java.
- **Why It Is a Bad Practice**: Converts routine missing/empty client payloads into unhandled `NullPointerException` 500s.
- **Replace With**: Use `receiveOrNull<T>()` with explicit `400 Bad Request` handling (`BP-07`), safe calls / `requireNotNull` / `Raise<E>` (`BP-08`), and `NullAway` in Java builds.

### `AP-03`: Discarded `CompletableFuture` Returns & `synchronized` Carrier Pinning `[-]`
- **Evidence**: `INV-020/02` `P05`, `P06`, `P15` (`google/error-prone @ 3f8f255`).
- **What It Looks Like**: Firing `CompletableFuture.runAsync(...)` without retaining/handling the returned future, placing throwing statements between `lock.lock()` and `try`, or wrapping blocking HTTP/JDBC calls inside `synchronized` blocks on JDK 21--23 Virtual Threads.
- **Why It Is a Bad Practice**: Discarded futures silently drop exceptions and failure signals; gap expressions leak locks permanently; `synchronized` pins the Virtual Thread carrier thread and collapses scalability.
- **Replace With**: Enable `Error Prone` `FutureReturnValueIgnored`, `CheckReturnValue`, and `LockNotBeforeTry`, and use `ReentrantLock` immediately before `try-finally` (`BP-05`).

### `AP-04`: `BigDecimal.equals`, `new BigDecimal(double)` & Unbounded `parMap` Fan-Out `[-]`
- **Evidence**: `INV-020/02` `P07`, `P12`, `P15` (`google/error-prone`, `arrow-kt/arrow`).
- **What It Looks Like**: Testing money equality with `a.equals(b)`, constructing `new BigDecimal(0.1)`, or calling unbounded `items.parMap { callDb(it) }` on large inputs.
- **Why It Is a Bad Practice**: `1.0.equals(1.00)` evaluates `false`, `new BigDecimal(0.1)` captures binary rounding noise (`0.10000000000000000555...`), and unbounded `parMap` exhausts downstream pools.
- **Replace With**: Use `String` constructors + `compareTo(...) == 0` gated by `Error Prone` (`BP-06`), and always specify `parMap(concurrency = N)` (`BP-09`).

---

## 5. Production Hardening & Review Checklist

- [ ] Domain DTOs and states use immutable `record`/`data class` + `sealed interface` with exhaustive `switch`/`when` and defensive collection copies (`BP-01`).
- [ ] Spring `@Configuration` / `@AutoConfiguration` classes declare `proxyBeanMethods = false` (`BP-02`).
- [ ] Spring Actuator endpoints require `.hasRole("ENDPOINT_ADMIN")` (never `toAnyEndpoint().permitAll()`) and shared `WebClient.Builder` instances are cloned before mutation (`BP-03`, `AP-01`).
- [ ] High-cardinality observability tags attach to traces only, and async/reactive trace propagation is configured explicitly (`BP-04`).
- [ ] Java builds enable `Error Prone` (`CheckReturnValue`, `FutureReturnValueIgnored`, `LockNotBeforeTry`, `BigDecimalEquals`, `FloatingPointLiteralPrecision`) + `NullAway` (`BP-05`, `BP-06`).
- [ ] Blocking I/O on JDK 21--23 Virtual Threads uses `ReentrantLock` immediately before `try-finally` rather than `synchronized` (`BP-05`, `CP-01`, `AP-03`).
- [ ] `BigDecimal` uses `String` constructors and `compareTo(...) == 0` for numeric equality (`BP-06`, `AP-04`).
- [ ] Ktor reuses an owned `HttpClient`, streams large bodies via bounded `ByteReadChannel`, and replaces `!!` / unsafe `receive` with `receiveOrNull` (`BP-07`, `AP-02`).
- [ ] Kotlin domain errors use Arrow `Raise<E>` / `Either`, resources use LIFO `resourceScope`, and parallel fan-out passes explicit `concurrency = N` (`BP-08`, `BP-09`, `AP-04`).
- [ ] Numerical/ML hot paths avoid boxed `List<Double>`/`List<Float>` in favor of primitive arrays or Panama FFM bindings (`CP-02`).

---

## 6. Source Citations

- [`../methodology.md`](../../methodology.md) -- Stage 3 5-Pillar Justification Rubric, classification criteria, and document layout.
- `INV-020/02` (`02-java-and-kotlin-jvm-idioms.md`) -- Attributed patterns `P01`--`P15` (`spring-projects/spring-boot`, `google/error-prone`, `ktorio/ktor`, `arrow-kt/arrow`).
- [`../compilers-types-and-vms/type-systems-inference-and-effects.md`](../../pl/compilers-types-vms/type-systems-inference-and-effects.md) -- Subject A effect-row and nominal ADT principles.
- [`../compilers-types-and-vms/bytecode-vms-jit-and-resumable-state-machines.md`](../../pl/compilers-types-vms/bytecode-vms-jit-and-resumable-state-machines.md) -- Subject A resumable state-machine and continuation lowering.
- [`../hardware-arithmetic/numeric-formats-and-hardware-precision.md`](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md) -- Subject B decimal/binary FP precision invariants.
