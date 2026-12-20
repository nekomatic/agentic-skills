# Java 21+ ADTs, Spring Boot AutoConfiguration, and Actuator Security

## ADTs, Spring Boot, and Actuator

## 01. Java ADTs, Spring Boot Auto-Config & Actuator Security

### Contents

- [1. `sealed interface` + `record` Algebraic Data Types](#1-sealed-interface--record-algebraic-data-types)
- [2. Spring Boot Auto-Configuration Hygiene](#2-spring-boot-auto-configuration-hygiene)
- [3. Actuator Security & Least-Privilege Endpoints](#3-actuator-security--least-privilege-endpoints)
- [4. Micrometer Cardinality & Context Propagation](#4-micrometer-cardinality--context-propagation)
- [5. Checklist](#5-checklist)

### 1. `sealed interface` + `record` Algebraic Data Types

Model domain states and error outcomes with Java 21+ `sealed interface` plus
immutable `record` variants, handled via exhaustive `switch` expressions with
record deconstruction patterns. Avoid mutable JavaBeans for value objects and
command payloads.

### 2. Spring Boot Auto-Configuration Hygiene

- Annotate configuration classes with `@AutoConfiguration(proxyBeanMethods = false)`
 to skip CGLIB subclass proxy generation, reducing startup latency and memory
 (and easing AOT / GraalVM native-image builds).
- Avoid mutating shared `WebClient.Builder` beans in place across callers; call
 `.clone` before attaching per-client base URLs, headers, or filters.

### 3. Actuator Security & Least-Privilege Endpoints

| Exposure Pattern | Verdict | Risk |
| --- | --- | --- |
| Health/readiness public, admin endpoints `hasRole("ENDPOINT_ADMIN")` | `[+]` | Minimal attack surface |
| Separate management port on internal network + mTLS/RBAC | `[+]` | Defense in depth |
| `management.endpoints.web.exposure.include=*` + `.permitAll` | `[-]` | Leaks `/env`, `/heapdump`, `/beans`, secrets! |

### 4. Micrometer Cardinality & Context Propagation

- Keep metric tags **low-cardinality** (HTTP route template, status class,
 method). Never put `user_id`, `order_id`, or raw request paths in metric tags
 (OOMs TSDB backends!).
- Propagate tracing/MDC context explicitly across thread pools and async hops
 using `ContextPropagatingTaskDecorator` / Micrometer `ContextSnapshot`.

### 5. Checklist

- `[+]` `sealed interface` + `record` + exhaustive `switch` for domain models.
- `[+]` `proxyBeanMethods = false` and `.clone` on shared `WebClient.Builder`.
- `[+]` Actuator endpoints locked down; low-cardinality tags + explicit trace propagation.

## Spring and Error Prone Quick Reference

## Java 21+, Spring Boot, Error Prone & Virtual Threads

### 1. ADTs, Spring AutoConfiguration & Actuator Security

- Use `sealed interface` + `record` (with defensive `List.copyOf`) for exhaustive `switch` ADTs; enable JSpecify `@Nullable` + `NullAway`.
- Annotate auto-configs with `@AutoConfiguration(proxyBeanMethods = false)` to eliminate CGLIB subclass proxies and improve startup/AOT/CDS compatibility.
- Lock down Spring Actuator with `.hasRole("ENDPOINT_ADMIN")` -- **never** expose `/env`, `/heapdump`, `/beans`, or `/mappings` via `permitAll`.
- Never mutate a shared `WebClient.Builder` in place (clone or scope per client bean).

### 2. Observability & Error Prone Gates

- Split cardinality: keep metrics low-cardinality and push user/request IDs to traces only.
- Restore `ThreadLocal` context across async/reactive hops with `ContextPropagatingTaskDecorator`.
- Enable Error Prone checks: `CheckReturnValue`, `FutureReturnValueIgnored`, `LockNotBeforeTry`, `BigDecimalEquals`, `FloatingPointLiteralPrecision`.
- Never discard `CompletableFuture` return values; use `ReentrantLock` instead of `synchronized` around blocking calls on Virtual Threads (prior to JDK 24 JEP 491).

### 3. Numeric Safety & Concurrency Selection ()

- Compare `BigDecimal` values with **`compareTo` == 0** (never `equals`, which treats `1.0 != 1.00`), and construct from `String` (never `double`).
- Pick **Virtual Threads (JEP 444)** for imperative Spring, **Kotlin Coroutines** for KMP/Ktor greenfield, and **WebFlux** only for end-to-end Reactor backpressure.
- For ML/DSP hot paths, drop from boxed `List<Double>` to primitive arrays, Panama FFM `MemorySegment`, or native bindings.

## JVM Core Style Rules

## Java 21+ & Kotlin (JVM) Style & Hygiene Rules

Companion reference for `jvm-java-kotlin-style`. Original minimal Java/Kotlin
examples derived from `Apache-2.0` upstreams (`spring-boot`, `error-prone`,
`ktor`, `arrow`).

### Contents

- [1. Immutable ADTs & Null Safety](#1-immutable-adts--null-safety)
- [2. Spring Boot, Actuator & Micrometer](#2-spring-boot-actuator--micrometer)
- [3. Error Prone, Virtual Threads & `BigDecimal`](#3-error-prone-virtual-threads--bigdecimal)
- [4. Ktor Streaming & Arrow-kt Structured Concurrency](#4-ktor-streaming--arrow-kt-structured-concurrency)
- [5. Review Checklist](#5-review-checklist)

---

### 1. Immutable ADTs & Null Safety

- Prefer Java `sealed interface` + `record` (defensive `List.copyOf` in compact
 constructors) and Kotlin `sealed interface` + `data class`.
- Ban Kotlin `!!` on network/JSON/DB values; handle absent bodies explicitly.
- On Java, pair JSpecify `@Nullable` with `NullAway` so dereference hazards
 fail compilation.

```java
public sealed interface PaymentResult permits PaymentResult.Approved, PaymentResult.Declined {
    record Approved(String receiptId, java.util.List<String> tags) implements PaymentResult {
        public Approved {
            tags = java.util.List.copyOf(tags);
        }
    }
    record Declined(String reasonCode) implements PaymentResult {}
}
```

---

### 2. Spring Boot, Actuator & Micrometer

- Always annotate auto-configurations with
 `@AutoConfiguration(proxyBeanMethods = false)` and explicit `@ConditionalOn*`
 guards for faster startup and GraalVM AOT/CDS compatibility.
- Restrict Actuator management endpoints to dedicated admin roles
 (`.hasRole("ENDPOINT_ADMIN")`); never expose `/env` or `/heapdump` publicly.
- Call `.clone` before customizing a shared `WebClient.Builder`.
- Keep high-cardinality identifiers (`userId`, `requestId`) on distributed
 traces, not Micrometer metric tags, and propagate context explicitly across
 async hops.

---

### 3. Error Prone, Virtual Threads & `BigDecimal`

- Enable Error Prone checks `CheckReturnValue`, `FutureReturnValueIgnored`, and
 `LockNotBeforeTry` under `-Werror`.
- On Java 21--23 Virtual Threads, use `ReentrantLock` for I/O-spanning guards
 to avoid pinning carrier threads:

```java
private final java.util.concurrent.locks.ReentrantLock gate = new java.util.concurrent.locks.ReentrantLock();

void runSafely(Runnable work) {
    gate.lock();
    try {
        work.run();
    } finally {
        gate.unlock();
    }
}
```

- Always construct `BigDecimal` from `String` (never `double`) and compare
 numeric equality via `a.compareTo(b) == 0`.

---

### 4. Ktor Streaming & Arrow-kt Structured Concurrency

- Reuse one owned `HttpClient` per service lifecycle, stream large payloads
 with `ByteReadChannel`, and decode optional bodies with `receiveOrNull`.
- Use Arrow-kt `Raise<E>` for domain errors without exception stack traces,
 `Resource` scopes for LIFO cancellation-safe cleanup, and
 `parMap(concurrency = N)` to bound downstream fan-out.

```kotlin
suspend fun fetchOptional(client: io.ktor.client.HttpClient, url: String): String? =
    client.get(url).takeIf { it.status.value in 200..299 }?.bodyAsText()
```

---

### 5. Review Checklist

- `[ ]` Immutable `record` (`List.copyOf`) / `data class` + `sealed interface` ADTs.
- `[ ]` Zero Kotlin `!!` on external payloads; Java JSpecify + `NullAway` enabled.
- `[ ]` `@AutoConfiguration(proxyBeanMethods = false)`; Actuator role-gated.
- `[ ]` Shared `WebClient.Builder` cloned before mutation; low-cardinality metrics.
- `[ ]` Error Prone `CheckReturnValue`, `FutureReturnValueIgnored`, `LockNotBeforeTry`.
- `[ ]` `ReentrantLock` on Virtual Threads (JDK 21--23); `BigDecimal` via `String` + `compareTo`.
- `[ ]` Owned Ktor `HttpClient` + `ByteReadChannel`; bounded Arrow `parMap(concurrency = N)`.
