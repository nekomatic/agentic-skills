# Architecture Decisions, Style Rules, and Delivery Checklists

## Decision Matrix

## JVM Messaging, Testing, Codegen & AI/MCP Decision Matrix

Use after gathering answers to Questions 1--6.

| Option | Apply When | Do NOT Apply When | Key Risk | Trade-Off |
| --- | --- | --- | --- | --- |
| **`Kafka` Idempotent + Manual Commit + DLQ** | Durable event streaming needing replay & poison-pill isolation | Auto-committing offsets before side effects complete | Duplicate/lost messages on rebalance or crash | High throughput; configure `read_committed` + `DeadLetterPublishingRecoverer` |
| **`Resilience4j` Ordered Decorators** | Outbound RPC/HTTP resilience with explicit timeout/retry/bulkhead | Retrying non-idempotent mutations blindly | Wrong decorator order amplifies retry storms | Composable policies; verify outer-to-inner stack |
| **`Temporal` Deterministic Workflows** | Long-running sagas, retries, and durable timers | Calling `System.currentTimeMillis`, random, or I/O in workflow code | Non-deterministic replay crashes active executions | Durable state; isolate side effects in activities |
| **`Apache Pekko` / `Agrona` SPSC** | Concurrent actors (`Pekko` typed `Behavior[T]`) or ultra-low-latency rings (`Agrona`) | Unbounded supervision restarts or sharing non-thread-safe buffers | False sharing without cache-line padding | Deterministic isolation / zero-copy speed |
| **`KSP` (Isolating) + `KotlinPoet`** | Incremental Kotlin compile-time code generation | Using `Dependencies.ALL_FILES` or raw string concatenation | Full-module rebuilds on any edit | Fast incremental builds & valid syntax |
| **`NullAway` (JSpecify) + `Detekt` Coroutines** | Java null-safety (`@NullMarked`) and structured Kotlin coroutines | Ignoring `GlobalScope` or hardcoded `Dispatchers.IO` | Leaked coroutines & flaky async tests | Fast CI safety gates |
| **`JUnit 5` `@ExtendWith` + `Testcontainers`** | Composable lifecycle hooks against real ephemeral DB/broker engines | Reusing mutable containers inside CI pipelines | Cross-test state bleed under reuse | Real engine parity; local-only reuse |
| **`opentelemetry-api` (Libs Only)** | Shared JVM libraries emitting traces/metrics/logs/baggage | Pulling `opentelemetry-sdk` / OTLP exporters into libraries | Dependency clashes & forced exporter cost | Clean host-controlled telemetry |
| **`Compose Multiplatform` (`shared/` + Signing)** | Cross-platform desktop/mobile UI sharing Kotlin state | Deferring macOS signing/notarization until release week | Release blocked on installer/entitlement setup | Single UI codebase; early CI packaging |
| **`Spring AI` `ChatClient` + `MCP Java SDK`** | Observable LLM apps (`ObservationRegistry`, advisors) & MCP servers | Unpinned dynamic MCP SDK versions or stateful sticky servers | Transitional `server` vs `modern/server` API churn | Clean streaming/stateless scaling |

### Anti-Patterns to Reject Explicitly in ADR

- `[-]` `Kafka` auto-commit, missing DLQ, or unbounded `max.in.flight` retries.
- `[-]` Calling wall-clock, random, I/O, or float branching inside `Temporal` workflow replay paths.
- `[-]` `KSP` `Dependencies.ALL_FILES` or raw string-concatenated codegen.
- `[-]` `GlobalScope.launch`/`async`, hardcoded `Dispatchers.IO`/`Default`, or CI container reuse.
- `[-]` Bundling `opentelemetry-sdk`/exporters inside reusable JVM libraries or unpinned `MCP Java SDK` versions.

## Style Rules

## JVM Messaging, Resilience, Testing, KSP, Compose & AI/MCP Style Rules

Companion reference for `jvm-messaging-testing-and-ai-style`. Original minimal
illustrations across permissive OSS JVM stacks.

### Contents

- [1. Kafka, Resilience4j, Temporal & Low-Latency Perf](#1-kafka-resilience4j-temporal--low-latency-perf)
- [2. KSP, `KotlinPoet`, `NullAway` & `Detekt`](#2-ksp-kotlinpoet-nullaway--detekt)
- [3. JUnit 5, `Testcontainers` & OpenTelemetry](#3-junit-5-testcontainers--opentelemetry)
- [4. Compose Multiplatform, `Spring AI` & MCP Java SDK](#4-compose-multiplatform-spring-ai--mcp-java-sdk)
- [5. Review Checklist](#5-review-checklist)

---

### 1. Kafka, Resilience4j, Temporal & Low-Latency Perf

- **Kafka**: `acks=all`, `enable.idempotence=true`, bounded
 `max.in.flight.requests.per.connection`, manual offset commits,
 `CooperativeStickyAssignor`, and `isolation.level=read_committed`.
- **Spring Kafka**: pair `DefaultErrorHandler` (`BackOff`) with
 `DeadLetterPublishingRecoverer` (`-dlt`) and explicit `AckMode`.
- **Resilience4j**: order outer-to-inner as `Retry -> CircuitBreaker ->
 RateLimiter -> TimeLimiter -> call`.

```java
CircuitBreakerConfig cbCfg = CircuitBreakerConfig.custom()
    .failureRateThreshold(50f)
    .slowCallRateThreshold(50f)
    .slowCallDurationThreshold(Duration.ofSeconds(2))
    .permittedNumberOfCallsInHalfOpenState(5)
    .build();

RetryConfig retryCfg = RetryConfig.custom()
    .maxAttempts(3)
    .retryExceptions(IOException.class, TimeoutException.class)
    .build();
```

- **Temporal**: stick strictly to `Workflow.*` replay-safe primitives.
- **Pekko / Agrona**: typed `Behavior[T]` + bounded `restartWithBackoff`;
 double cache-line padding on shared ring-buffer indices.

---

### 2. KSP, `KotlinPoet`, `NullAway` & `Detekt`

- KSP processors pass `Dependencies(aggregating = false, sourceFile)` for
 isolating incremental rebuilds; never `Dependencies.ALL_FILES`.
- Emit generated Kotlin files via `KotlinPoet` builders rather than raw string
 concatenation.
- Enable `NullAway` JSpecify mode (`@NullMarked` + `@Nullable`) and `Detekt`
 `GlobalCoroutineUsage` + `InjectDispatcher`.

---

### 3. JUnit 5, `Testcontainers` & OpenTelemetry

- Compose JUnit 5 behavior via `@ExtendWith` callbacks instead of deep
 abstract base classes.
- Run integration tests against real engines with `Testcontainers` (keep
 container reuse off in shared CI).
- Shared libraries depend strictly on `opentelemetry-api`, never
 `opentelemetry-sdk`.

---

### 4. Compose Multiplatform, `Spring AI` & MCP Java SDK

- Place composables, state holders, and resources inside `shared/`; keep
 platform apps thin and automate desktop signing/notarization early in CI.
- Build `Spring AI` `ChatClient` with `ObservationRegistry` and
 `defaultAdvisors`; choose `call` vs `stream` intentionally.
- On `MCP Java SDK`, use `McpServer.async` for streaming or `sync` for
 stateless horizontal scaling, and pin versions across the transitional
 `server` / `modern/server` packages.

---

### 5. Review Checklist

- `[ ]` Kafka idempotent producer, manual commit, `CooperativeStickyAssignor`, `-dlt`.
- `[ ]` Resilience4j order: `Retry -> CircuitBreaker -> RateLimiter -> TimeLimiter`.
- `[ ]` Temporal workflows use only replay-safe `Workflow.*` calls.
- `[ ]` KSP uses `aggregating = false` + `KotlinPoet` (no `ALL_FILES`).
- `[ ]` `NullAway` JSpecify + `Detekt` coroutine rules active (no `GlobalScope`).
- `[ ]` JUnit 5 `@ExtendWith`, ephemeral `Testcontainers` in CI, `opentelemetry-api` only in libs.
- `[ ]` Compose UI in `shared/`; `Spring AI` `ChatClient` observed with `defaultAdvisors`.

## Phase Exit Checklists

## Phase Checklists: JVM Messaging, Resilience, Perf, KSP, Testing, Compose & AI/MCP Pipeline

`Reference (`messaging-resilience-and-perf.md`, `ksp-testing-compose-and-ai-mcp.md`)

### Contents

- [Phase 1: Frame](#phase-1-frame)
- [Phase 2: Reliability, Telemetry & Platform Gate](#phase-2-reliability-telemetry--platform-gate)
- [Phase 3: Messaging / Codegen / AI Build](#phase-3-messaging--codegen--ai-build)
- [Phase 4: Replay, Scope & Decorator Audit](#phase-4-replay-scope--decorator-audit)
- [Phase 5: Hygiene + Testcontainers / Replay Tests](#phase-5-hygiene--testcontainers--replay-tests)
- [Phase 6: Ship](#phase-6-ship)

### Phase 1: Frame

- [ ] Event/concurrency tool matched: `Kafka`/`Spring Kafka` (event log) vs. `Temporal` (durable workflow) vs. `Apache Pekko` (typed actors) vs. `Agrona` (SPSC zero-alloc).
- [ ] Native/AOT requirement evaluated: `Project Panama FFM` (JDK 22--25) vs. `JNI` legacy wrapper; `GraalVM Native Image` fit.
- [ ] `Compose Multiplatform` `shared/` module layout separated from thin `desktopApp`/`androidApp`/`iosApp` shells (`KSP ).
- [ ] `MCP Java SDK` transport selected: `McpServer.async` streamable vs. `McpServer.sync` stateless (`KSP ).

### Phase 2: Reliability, Telemetry & Platform Gate

- [ ] **GATE-1** approved before adopting `Panama FFM`/`JNI`, `GraalVM Native`, or transitional `MCP Java SDK` packages.
- [ ] `MCP Java SDK` version pinned explicitly after reviewing `server` vs. `modern/server` surface (`KSP ).
- [ ] Shared libraries depend strictly on `opentelemetry-api` (zero `opentelemetry-sdk` lock-in) (`KSP).
- [ ] Native desktop signing/notarization wired early into CI for `Compose Multiplatform` (`KSP ).

### Phase 3: Messaging / Codegen / AI Build

- [ ] Kafka producer sets `acks=all`, `enable.idempotence=true`, bounded `max.in.flight.requests.per.connection`.
- [ ] Kafka consumer disables `enable.auto.commit`, uses `CooperativeStickyAssignor` and `isolation.level=read_committed`.
- [ ] Spring Kafka pairs `DefaultErrorHandler` (`BackOff`) + `DeadLetterPublishingRecoverer` (`-dlt`) + explicit `AckMode`.
- [ ] Resilience4j sets both `failureRateThreshold` and `slowCallRateThreshold`, bounded `maxAttempts`, `retryExceptions`, `RateLimiterConfig` timeouts, and canonical order **`Retry -> CircuitBreaker -> RateLimiter -> TimeLimiter`**.
- [ ] Temporal workflows use `Workflow.*` replay-safe primitives exclusively.
- [ ] Apache Pekko uses typed `Behavior[T]` + bounded `restartWithBackoff` (`withLimit`).
- [ ] Agrona uses `UnsafeBuffer`, bounded `OneToOneRingBuffer`, and double cache-line padding.
- [ ] KSP uses `CodeGenerator.createNewFile` with `Dependencies(aggregating = false, sourceFile)` (isolating) and `KotlinPoet` builders (`KSP).
- [ ] `NullAway` JSpecify mode (`@NullMarked` + `@Nullable`) and `Detekt` `GlobalCoroutineUsage`/`InjectDispatcher` active (`KSP).
- [ ] `JUnit 5` composes `@ExtendWith` callbacks; `Spring AI` wires `ChatClient` with `ObservationRegistry`, explicit `call`/`stream`, and `defaultAdvisors` (`KSP).

### Phase 4: Replay, Scope & Decorator Audit

- [ ] **GATE-2** approved before changing Temporal replay logic, Resilience4j ordering/retries, or DLT routing.
- [ ] Zero `enable.auto.commit=true` with async Kafka processing.
- [ ] Zero wall-clock, random, direct I/O, or float branching inside Temporal workflows.
- [ ] Zero unbounded retries, missing `-dlt` handlers, or unpadded shared ring-buffer indices.
- [ ] Zero `Dependencies.ALL_FILES` in incremental KSP processors (`KSP ).
- [ ] Zero `GlobalScope.launch`/`async`, zero hardcoded `Dispatchers.IO`/`Default`, and zero raw string-concatenated codegen (`KSP).
- [ ] `Testcontainers` reuse disabled in shared CI isolation (`KSP ).

### Phase 5: Hygiene + Testcontainers / Replay Tests

- [ ] Retry counter tracked (max **3** fix cycles before escalating).
- [ ] JVM hygiene confirmed: immutable messages/ADTs, zero `!!`, zero-copy `UnsafeBuffer`/streaming, narrow visibility.
- [ ] Ephemeral `Testcontainers` integration tests pass against real DB/broker engines (`KSP ).
- [ ] `runTest` coroutine tests pass with injected dispatchers; Temporal event-history replay tests pass.
- [ ] MCP `async` streamable / `sync` stateless transport smoke tests pass.

### Phase 6: Ship

- [ ] **GATE-3** approved before deploying workers, publishing libraries, or releasing signed installers.
- [ ] `Compose` macOS signing/notarization and native installer artifacts verified.
- [ ] `-dlt` monitoring, breaker-open alerts, and rollback version pinned.
