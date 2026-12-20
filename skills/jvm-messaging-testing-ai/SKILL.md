---
name: jvm-messaging-testing-ai
description: >-
  JVM event streaming, resilience, durable workflows, actors, ultra-low-latency
  buffers, incremental codegen, static analyzers, testing, OpenTelemetry, Compose
  Multiplatform desktop UI, Spring AI, and MCP Java SDK. USE FOR: Kafka idempotent
  producers and CooperativeStickyAssignor, Spring Kafka DLT, Resilience4j decorator
  order, Temporal replay determinism, Pekko typed actors, Agrona ring buffers, KSP
  Dependencies, KotlinPoet, NullAway JSpecify, Detekt coroutines, Testcontainers,
  opentelemetry-api, Compose signing, Spring AI ChatClient, and MCP server
  transports. DO NOT USE FOR: OAuth2/gRPC/Netty/JPA/Flyway/Jackson stacks, Gradle
  audits, or IntelliJ plugin development.
license: MIT
compatibility: Java 21+ and Kotlin 2.x on JVM; static reference and original examples (no broker, container, or LLM execution here).
metadata:
  style: tech
---

# JVM Messaging, Resilience, Testing, Compose UI & AI/MCP

This skill unifies reliable JVM messaging (`Kafka`, `Spring Kafka`), fault tolerance
(`Resilience4j`), durable workflows (`Temporal Java SDK`), typed actors (`Apache Pekko`),
ultra-low-latency memory (`Agrona`), incremental codegen (`KSP`, `KotlinPoet`), static
analysis (`NullAway`, `Detekt`), testing (`JUnit 5`, `Kotest`, `MockK`, `Testcontainers`),
telemetry (`OpenTelemetry API`), cross-platform desktop UI (`Compose Multiplatform`),
and AI integration (`Spring AI`, `MCP Java SDK`).

## How to use this skill

1. Identify the active subsystem: messaging/resilience, durable workflows/actors,
   low-latency buffers, build-time codegen/analyzers, tests/telemetry, desktop UI, or
   AI/MCP transports.
2. Read the **Core invariants** below before changing offset commits, retry ordering,
   workflow determinism, KSP `Dependencies`, container reuse, or telemetry exports.
3. Open only the single matching reference file from the **Capability index**.
4. Inspect the matching folder under `examples/` to see how contracts wire together.
5. Complete the **Pre-flight checklist** before declaring work ready.

## Boundaries and verification discipline

- **Static-only examples**: Files under `examples/` are minimal original integration
  skeletons, not runnable services. Never claim broker delivery, Temporal replay pass,
  Testcontainers execution, or LLM/MCP behavior without running real tests in the host
  project.
- **Pin transitional SDK surfaces**: Verify `MCP Java SDK` coordinates explicitly
  across `server` and `modern/server` package transitions before adding dependencies.
- **No sensitive prompt logging**: Keep PII and raw user prompts out of telemetry spans
  and logs; enforce deterministic allowlists on AI/MCP tool handlers.

## Mental model -- six invariants you must hold

1. **At-least-once Kafka with explicit failure routing.** Producers enable `acks=all`,
   `enable.idempotence=true`, and bounded `max.in.flight.requests.per.connection`.
   Consumers disable `enable.auto.commit` when doing async work, use
   `CooperativeStickyAssignor`, read `read_committed` on transactional topics, and pair
   `DefaultErrorHandler` with `DeadLetterPublishingRecoverer` (`-dlt`).
2. **Outer-to-inner Resilience4j decorator order.** Compose decorators as
   `Retry -> CircuitBreaker -> RateLimiter -> TimeLimiter -> call`. Configure both
   failure-rate and slow-call sliding windows, allowlist `retryExceptions` (never retry
   `4xx` or non-idempotent writes), and bound `RateLimiterConfig` wait timeouts.
3. **Strict Temporal workflow determinism.** Route all clocks, randomness, sleeps, and
   external I/O through `Workflow.*` primitives and recorded Activities. Never branch
   on wall-clock time, `UUID.randomUUID()`, direct I/O, or unconstrained floating-point
   math inside workflow code. Guard incompatible changes with `Workflow.getVersion`.
4. **Incremental KSP and structured concurrency analyzers.** Declare isolating or
   aggregating `Dependencies(aggregating = false/true, sources...)` in KSP -- never
   `Dependencies.ALL_FILES`. Emit Kotlin code via `KotlinPoet` builders. Enforce
   `NullAway` JSpecify `@NullMarked` on Java and `Detekt` `GlobalCoroutineUsage` +
   `InjectDispatcher` on Kotlin.
5. **Ephemeral CI tests and API-only library telemetry.** Compose JUnit 5 callbacks
   with `@ExtendWith`, run real engines via ephemeral `Testcontainers` (restrict
   `withReuse(true)` to local dev only), and depend solely on `opentelemetry-api` in
   shared libraries (leaving SDK and exporters to host applications).
6. **Cache-sympathetic buffers and observable AI boundaries.** Pad shared `Agrona`
   ring-buffer indices by `2 * CACHE_LINE_LENGTH` and bound `read(..., limit)`. Wire
   `ObservationRegistry` and centralized `defaultAdvisors` into `Spring AI` `ChatClient`.
   Keep `Compose Multiplatform` UI/state inside `shared/` and wire signing/notarization
   early in CI.

## Capability index

### Messaging, Resilience, Workflows, Actors, and Low Latency

- [01_kafka_resilience4j.md](references/01_kafka_resilience4j.md): Kafka idempotent
  producers, manual commits, `CooperativeStickyAssignor`, `read_committed`, Spring
  Kafka `DefaultErrorHandler` + `-dlt`, and Resilience4j decorator ordering.
- [02_temporal_pekko_agrona.md](references/02_temporal_pekko_agrona.md): Temporal Java
  replay determinism, Apache Pekko typed `Behavior` + bounded `restartWithBackoff`,
  Agrona `UnsafeBuffer` / padded `OneToOneRingBuffer`, Panama FFM, and GraalVM notes.

### Codegen, Static Analysis, Testing, and Observability

- [03_ksp_kotlinpoet_analyzers.md](references/03_ksp_kotlinpoet_analyzers.md):
  Incremental KSP `Dependencies`, `KotlinPoet` code generation, `NullAway` JSpecify
  mode, and `Detekt` coroutine rules.
- [04_testing_junit5_kotest_otel.md](references/04_testing_junit5_kotest_otel.md):
  JUnit 5 `@ExtendWith`, ephemeral vs reusable `Testcontainers`, `opentelemetry-api`
  separation, `Kotest` specs, `MockK` `coEvery`, `Turbine`, and `Kover` coverage gates.

### Desktop UI, AI/MCP, Architecture, and Checklists

- [05_compose_spring_ai_mcp.md](references/05_compose_spring_ai_mcp.md): Compose
  Multiplatform `shared/` isolation and native signing/notarization, `Spring AI`
  `ChatClient` + `ObservationRegistry` + `defaultAdvisors`, and `MCP Java SDK`
  streamable vs stateless server transports.
- [06_architecture_style_checklists.md](references/06_architecture_style_checklists.md):
  Architecture decision matrix, RFC 2119 style rules, and 6-phase delivery checklists.

## Common replacement table

| Preferred baseline | Avoid |
| --- | --- |
| `acks=all` + `enable.idempotence=true` | Non-idempotent producer retries |
| Manual commit + `CooperativeStickyAssignor` | `enable.auto.commit=true` with async work |
| `DefaultErrorHandler` + `-dlt` recoverer | Infinite retries blocking a partition |
| `Retry -> CircuitBreaker -> RateLimiter -> TimeLimiter` | `CircuitBreaker` outside `Retry` |
| `Workflow.*` replay-safe primitives | Wall-clock / RNG / FP branch inside workflow |
| `Dependencies(aggregating = false, file)` + `KotlinPoet` | `Dependencies.ALL_FILES` / string concat codegen |
| `NullAway` JSpecify + `InjectDispatcher` | `GlobalScope.launch` / hardcoded `Dispatchers.IO` |
| `@ExtendWith` + ephemeral `Testcontainers` | Deep base test classes / CI container reuse |
| `opentelemetry-api` only in libraries | Bundling `opentelemetry-sdk` in libraries |
| `ChatClient` + `ObservationRegistry` + `defaultAdvisors` | Unobserved ad-hoc prompt assembly |

## Pre-flight checklist before declaring work done

- [ ] Kafka producers enable `acks=all` and idempotence; consumers disable
      auto-commit, use `CooperativeStickyAssignor`, and route poison pills to `-dlt`.
- [ ] Resilience4j orders `Retry -> CircuitBreaker -> RateLimiter -> TimeLimiter`, sets
      slow-call thresholds, and allowlists retryable exceptions.
- [ ] Temporal workflows use only `Workflow.*` deterministic APIs and version changes
      with `Workflow.getVersion`.
- [ ] Pekko actors declare bounded `restartWithBackoff(...).withLimit(...)`; Agrona ring
      buffers pad shared indices by `2 * CACHE_LINE_LENGTH`.
- [ ] KSP processors pass accurate `Dependencies(aggregating, sources)` (zero
      `ALL_FILES`) and emit code via `KotlinPoet`.
- [ ] Java enforces `NullAway` JSpecify mode; Kotlin enables `Detekt`
      `GlobalCoroutineUsage` and `InjectDispatcher`.
- [ ] CI `Testcontainers` are strictly ephemeral; shared libraries depend solely on
      `opentelemetry-api`.
- [ ] Compose Multiplatform isolates UI/state in `shared/` with desktop signing planned
      early in CI.
- [ ] `Spring AI` `ChatClient` wires `ObservationRegistry` and `defaultAdvisors`; MCP
      Java SDK version and transport mode are explicitly pinned.
- [ ] Architecture intakes use [assets/adr-template.md](assets/adr-template.md);
      automated checks and reviews hand off to the companion gate scanner and read-only
      review workflow.

## Conventions used across this skill

- "DLT" = dead-letter topic (`<topic>-dlt`) populated by `DeadLetterPublishingRecoverer`.
- "SPSC" = single-producer, single-consumer lock-free ring buffer.
- "KSP" = Kotlin Symbol Processing (K2-compatible incremental code generator).
- "MCP" = Model Context Protocol (Java SDK streamable async vs stateless sync).
- Default visibility to package-private (Java) or `internal` (Kotlin).

## Where to look inside this skill

- `references/` -- six capability-indexed deep dives across messaging, workflows,
  low-latency buffers, KSP/analyzers, testing/OTel, Compose UI, AI/MCP, and checklists.
- `assets/adr-template.md` -- 1-page MADR ADR + EARS intake template.
- `examples/kafka_resilience4j_consumer/` -- idempotent Kafka producer/consumer config
  with `-dlt` recoverer and ordered Resilience4j decorator stack.
- `examples/temporal_agrona_workers/` -- replay-safe Temporal workflow skeleton and
  bounded Agrona `OneToOneRingBuffer` wrapper.
- `examples/ksp_spring_ai_mcp/` -- isolating KSP `SymbolProcessor` using `KotlinPoet`,
  observed `Spring AI` `ChatClient`, and pinned stateless MCP server skeleton.
