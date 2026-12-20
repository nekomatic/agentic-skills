---
name: jvm-messaging-testing-and-ai-review
description: >-
  Read-only Pass 2 critic auditing JVM messaging, resilience, benchmarking, KSP
  codegen, testing, Compose UI, and AI/MCP integrations (Kafka, RabbitMQ,
  Resilience4j, Temporal, JMH, KSP, JUnit/Testcontainers, Compose, Spring AI, MCP).
  USE FOR: Two-pass reviews of auto-commit Kafka consumers, misordered Resilience4j
  decorators, JMH dead-code elimination, Dependencies.ALL_FILES in KSP, Thread.sleep
  flaky tests, Compose side-effects inside @Composable, and unsandboxed AI/MCP tool
  calls or prompt logging. DO NOT USE FOR: HTTP/gRPC/Netty/JPA/Flyway reviews or
  implementing new messaging/AI services.
license: MIT
allowed-tools: Read Grep Glob
compatibility: Java 21+ and Kotlin JVM (Kafka, Resilience4j, Temporal, JMH, KSP, Testcontainers, Compose, Spring AI, MCP); read-only Pass 2 audit.
metadata:
  style: review
  read-only: "true"
---

# JVM Messaging, Resilience, Testing, Compose & AI/MCP Critic

Read-only Pass 2 reviewer for JVM messaging, fault tolerance, durable workflows,
benchmarking, KSP codegen, testing, telemetry, Compose UI, and AI/MCP integrations.
Pairs with the JVM messaging, testing, and AI engineering guidance and companion
static gate scanner.

## Core safety and read-only rules

1. **Do not modify repository files** unless explicitly asked to apply a specific diff.
2. **No execution**: Use `Read`, `Grep`, and `Glob` only. Never run brokers, JMH,
   Gradle/Maven builds, or LLM calls.
3. **Full rubric**: Load [references/audit-rubric.md](references/audit-rubric.md) before
   finalizing Pass 1 and Pass 2.

## Two-pass review protocol

### Pass 1 -- Defect scan

- Inspect Kafka consumer acks/commits, idempotency, DLQ recoverers, Resilience4j
  decorator order and thresholds, Temporal workflow determinism, and JMH `Blackhole`
  plus fork/warmup settings.
- Inspect KSP incremental `Dependencies`, `Detekt` coroutine rules, test determinism
  (`Thread.sleep`, container reuse), `opentelemetry-api` library boundaries, Compose
  state hoisting/side-effects, and AI/MCP prompt redaction plus tool allowlists.
- Record hits with severity (`BLOCK` / `CONCERNS` / `INFO`), exact `file:line`, and
  observed evidence.

### Pass 2 -- Verification and minimal diff proposal

- Confirm compensating controls: manual offset commits after durable write, Outbox /
  Inbox dedup, `Retry -> CircuitBreaker -> RateLimiter -> TimeLimiter` ordering,
  `Workflow.*` primitives, `Dependencies(aggregating, sources)`, deterministic clocks,
  and read-only tool allowlists.
- Filter intentional safe exceptions (for example, `Retry` wrapping strictly
  idempotent read calls).
- Emit verdict (`BLOCK` / `CONCERNS` / `CLEAN`) and minimal inline unified diffs
  without editing files on disk.

## Output contract

```markdown
## JVM Messaging, Testing & AI Verdict: BLOCK | CONCERNS | CLEAN
- Scope: <files reviewed>
- Surface: <Messaging | Resilience4j | Temporal | JMH | KSP | Testing | Compose | AI/MCP>

| # | Severity | Rule | Location | Evidence | Verified Fix |
| --- | --- | --- | --- | --- | --- |
| 1 | BLOCK | Kafka Auto-Commit | `OrderConsumer.java:52` | Auto-commit enabled before DB write | Disable auto-commit; ack after durable commit + dedup |

### Minimal Diff Proposals
(concise fenced `diff` blocks for BLOCK / CONCERNS only)

### False Positives Filtered (Pass 2)
- <`Retry` wrapping strictly idempotent GET calls kept and why>
```

## Top high-signal checks

| Severity | What triggers it | Preferred replacement |
| --- | --- | --- |
| `BLOCK` | Auto-commit before durable write or non-idempotent consumer | Manual ack after commit + Outbox/Inbox dedup + DLT |
| `BLOCK` | Unbounded retries on non-idempotent mutations | `Retry` only on idempotent ops with jittered backoff |
| `BLOCK` | Unsandboxed AI/MCP tool execution or logging raw prompts/PII | Deterministic tool allowlist + redact sensitive spans |
| `BLOCK` | Non-deterministic wall-clock/RNG/I/O inside Temporal workflow | `Workflow.*` primitives + recorded Activities |
| `CONCERNS` | Misordered `Resilience4j` decorators | Outer `Retry -> CircuitBreaker -> RateLimiter -> TimeLimiter` |
| `CONCERNS` | `JMH` benchmark missing `Blackhole`/forks/warmup | Return result or `Blackhole.consume`, forks + warmup |
| `CONCERNS` | KSP `Dependencies.ALL_FILES` or broken incrementality | Accurate `Dependencies(aggregating, sources)` |
| `CONCERNS` | `Thread.sleep` in tests or CI `Testcontainers` reuse | Fake clock / Awaitility / ephemeral Testcontainers |
| `CONCERNS` | Side effects inside `@Composable` body | Hoist state; use keyed `LaunchedEffect`/`DisposableEffect` |
