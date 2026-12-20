# Kafka, Spring Kafka, and Resilience4j Reliability

## Messaging and Resilience Overview

## Kafka, Resilience4j, Temporal, Apache Pekko & Agrona

Source basis: (`apache/kafka @ 5e46592`, `spring-kafka @ 5c9c927`, `resilience4j @ 2671d78`, `temporalio/sdk-java @ 6160534`, `apache/pekko @ b5eb0b2`, `aeron-io/agrona @ 3b4a46d`, all `Apache-2.0`; `pekko` includes `COPYING.protobuf`).

### Kafka & Spring Kafka

- **Idempotent producer**: Set `acks=all`, `enable.idempotence=true`, and bound `max.in.flight.requests.per.connection <= MAX_IN_FLIGHT_REQUESTS_PER_CONNECTION_FOR_IDEMPOTENCE` to prevent duplicates and reordering on retries.
- **Consumer offsets & rebalance**: Disable `enable.auto.commit`, adopt `CooperativeStickyAssignor` (avoid eager stop-the-world rebalances), and use `isolation.level=read_committed` on transactional topics.
- **Anti-pattern**: Leaving `enable.auto.commit=true` with async worker pools advances offsets on timer ticks before processing finishes, silently dropping records.
- **Spring Kafka DLT & AckMode**: Combine `DefaultErrorHandler` (`BackOff`) with `DeadLetterPublishingRecoverer` (routing poison pills to `<topic>-dlt` with original headers). Use `AckMode.RECORD` for synchronous handlers or `AckMode.MANUAL` / `MANUAL_IMMEDIATE` for async handoffs.

### Resilience4j Decorator Ordering

- Configure `CircuitBreakerConfig` with both `failureRateThreshold` and `slowCallRateThreshold` on sliding windows plus bounded `permittedNumberOfCallsInHalfOpenState`.
- Cap `RetryConfig` `maxAttempts` (default `3`), add jittered backoff, and allowlist `retryExceptions` (never retry `4xx` or non-idempotent mutations).
- Bound `RateLimiterConfig` `limitRefreshPeriod` and `timeoutDuration`.
- **Canonical outer-to-inner order**: **`Retry` -> `CircuitBreaker` -> `RateLimiter` -> `TimeLimiter` -> downstream call** (each retry respects the open breaker, rate budget, and per-attempt timeout).

### Temporal Workflows & Apache Pekko Actors

- **Temporal replay determinism**: Route every nondeterministic action through `Workflow.currentTimeMillis`, `Workflow.sleep(...)`, `Workflow.randomUUID`, `Workflow.newRandom`, and `Workflow.newActivityStub(...)` (cross-link Subject A ).
- **Anti-pattern**: Calling `System.currentTimeMillis`, `UUID.randomUUID`, direct I/O, or host-dependent float branching inside workflow methods triggers `NonDeterministicException` on replay.
- **Apache Pekko typed actors**: Use typed `Behavior[T]` protocols and bound `SupervisorStrategy.restartWithBackoff(...)` with `.withLimit(maxNrOfRetries, withinTimeRange)` to halt runaway crash loops.

### Agrona Low-Latency & Native Notes

- Re-wrap existing heap arrays or direct off-heap `ByteBuffer`s via `UnsafeBuffer` to avoid per-message allocations.
- Drain SPSC `OneToOneRingBuffer.read(handler, messageCountLimit)` with bounded batch counts.
- Pad shared producer/consumer indices by **`2 * CACHE_LINE_LENGTH`** to eliminate x86/ARM false sharing.
- **Conditional runtime choices**: Prefer Project Panama FFM (`java.lang.foreign`, JDK 22--25+) over JNI for new native bindings; target GraalVM Native Image on reflection-free stacks (`Quarkus`, `Micronaut`, `kotlinx.serialization`) with verified reachability metadata.

## Kafka and Spring Kafka Reliability

## `Kafka` & `Spring Kafka` Reliability

Distilled from cross-source engineering best practices and official documentation.

### Idempotent Producer

- Set `acks=all`, `enable.idempotence=true`, and `max.in.flight.requests.per.connection <= MAX_IN_FLIGHT_REQUESTS_PER_CONNECTION_FOR_IDEMPOTENCE` (`5`).
- Broker sequence numbers eliminate duplicates and batch reordering across leader-failover retries.

### Consumer Group & Offset Discipline

- **Disable `enable.auto.commit`** (`false`). Auto-commit advances offsets on timer ticks before async writes finish, silently dropping records on crashes.
- Use **`CooperativeStickyAssignor`** (eliminates stop-the-world group rebalances during rolling pod deploys).
- Set **`isolation.level=read_committed`** on transactional topics so aborted/uncommitted records never leak downstream.

### `Spring Kafka`: Error Handler, DLT & `AckMode`

- Pair `DefaultErrorHandler` (bounded `BackOff`) with **`DeadLetterPublishingRecoverer`** (`cr.topic + "-dlt"`, preserving original partition and headers) so one poison message never blocks a partition indefinitely.
- Use `AckMode.RECORD` for synchronous per-record handlers and `AckMode.MANUAL` / `MANUAL_IMMEDIATE` for async handoffs.

## Resilience4j Decorator Ordering

## `Resilience4j`: Circuit Breakers, Retries & Decorator Ordering

Distilled from cross-source engineering best practices and official documentation.

### Canonical Outer-to-Inner Decorator Order

```text
Retry -> CircuitBreaker -> RateLimiter -> TimeLimiter -> downstream call
```

Matches `.NET` `Polly` v8 `ResiliencePipeline`. Each retry respects the open breaker, rate budget, and per-attempt timeout. Never wrap `CircuitBreaker` outside `Retry` (miscounts transient retries and hammers failing dependencies).

### Sliding-Window `CircuitBreaker` & Bounded `RetryConfig`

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

- Always configure **both** `failureRateThreshold` and `slowCallRateThreshold` (failure-only breakers stay closed during hanging latency brownouts).
- Allowlist `retryExceptions` (never retry `4xx` or non-idempotent mutations), add backoff/jitter via `IntervalBiFunction`, and bound `RateLimiterConfig` `timeoutDuration`.

## Quick Reference Summary

## JVM Messaging, Resilience, Workflows, Actors & Low-Latency Perf

### 1. Kafka, Spring Kafka & Resilience4j

- **Kafka**: Set `acks=all`, `enable.idempotence=true`, bounded `max.in.flight.requests.per.connection`, manual offset commits (`enable.auto.commit=false`), `CooperativeStickyAssignor`, and `read_committed`.
- **Spring Kafka**: Pair `DefaultErrorHandler` + `DeadLetterPublishingRecoverer` (`-dlt`) + explicit `AckMode.RECORD`/`MANUAL`.
- **Resilience4j**: Configure sliding-window `CircuitBreaker` (failure + slow-call rates), bounded `RetryConfig` (`retryExceptions` only), and `RateLimiterConfig` timeouts. Order decorators outer-to-inner: `Retry -> CircuitBreaker -> RateLimiter -> TimeLimiter -> call`.

### 2. Temporal, Apache Pekko, Agrona & Native (--,)

- **Temporal Java SDK**: Use `Workflow.*` replay-safe APIs exclusively -- **never** read wall-clock time, random, direct I/O, or branch on floats inside workflow code.
- **Apache Pekko**: Use typed `Behavior[T]` actors with bounded `restartWithBackoff(...).withLimit(...)`.
- **Agrona**: Use `UnsafeBuffer`, bounded `OneToOneRingBuffer`, and double cache-line padding for zero-alloc SPSC messaging without GC pauses or false sharing.
- **Native**: Prefer Project Panama FFM (`java.lang.foreign`) over JNI for new bindings; target GraalVM Native Image on reflection-free stacks.
