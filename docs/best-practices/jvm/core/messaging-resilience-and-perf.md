# JVM Messaging, Resilience, Workflows, Actors & Low-Latency Perf

- **Domain**: `jvm-ecosystem` (Stage 3, Doc 3/4)
- **Stage 4 Skills**: **Deferred** (knowledge + examples only)
- **Target Scope**: Java 21+ / Kotlin JVM reliability and performance (`Kafka`, `Spring Kafka`, `Resilience4j`, `Temporal Java SDK`, `Apache Pekko`, `Agrona`, Project Panama FFM, GraalVM Native Image)
- **Side**: Server / Async Worker / Event Processor / Ultra-Low-Latency Engine
- **Justification Rubric**: [`../methodology.md`](../../methodology.md)
- **Primary Evidence**: `INV-032/01` (`P01`--`P16`; `apache/kafka @ 5e46592`, `spring-projects/spring-kafka @ 5c9c927`, `resilience4j/resilience4j @ 2671d78`, `temporalio/sdk-java @ 6160534`, `apache/pekko @ b5eb0b2`, `aeron-io/agrona @ 3b4a46d`)
- **Cross-Subject Links**:
  - Subject A: [`bytecode-vms-jit-and-resumable-state-machines.md`](../../pl/compilers-types-vms/bytecode-vms-jit-and-resumable-state-machines.md) (replay-safe durable workflows)
  - Subject G: [`solution-backend-arch-eip-cap-and-distributed-tx.md`](../../architecture/solution-and-backend/solution-backend-arch-eip-cap-and-distributed-tx.md) (Outbox, Inbox, Saga, DLQ)
  - Subject I: [`web-apis-and-messaging.md`](../../xstack/databases-web-messaging-di/web-apis-and-messaging.md)

## 1. Context & When to Apply

High-throughput JVM services combine partitioned event streaming (`Kafka`/`Spring Kafka`), composable fault tolerance (`Resilience4j`), crash-proof durable orchestration (`Temporal Java SDK`), message-driven concurrency (`Apache Pekko`), and zero-allocation mechanical sympathy (`Agrona`). All six inspected upstream repositories are **Apache-2.0** (`apache/pekko` includes `COPYING.protobuf`).

## 2. Decision & Justification Matrix ([+] vs. [ ] vs. [-])

| ID | Status | Title | Evidence | 5-Pillar Rationale Summary |
|---|---|---|---|---|
| `BP-01` | `[+]` | Kafka Idempotent Producer (`acks=all` + `max.in.flight` Bound) | `P01` | Prevents duplicate/reordered records across transient broker retries. |
| `BP-02` | `[+]` | Manual Offset Commit, `CooperativeStickyAssignor` & `read_committed` | `P02` | Eliminates lost records and stop-the-world consumer group rebalances. |
| `BP-03` | `[+]` | Spring Kafka `DefaultErrorHandler`, `DeadLetterPublishingRecoverer` & `AckMode` | `P03`, `P04` | Separates transient backoff from poison-message `-dlt` routing and avoids premature commits. |
| `BP-04` | `[+]` | Resilience4j Sliding-Window `CircuitBreaker` (Failure + Slow-Call) | `P06` | Trips on both hard failures and creeping latency degradation with bounded half-open probes. |
| `BP-05` | `[+]` | Bounded `RetryConfig` (`retryExceptions`) & `RateLimiterConfig` Timeouts | `P07`, `P08` | Prevents retry storms on non-idempotent/4xx errors and unbounded caller waits. |
| `BP-06` | `[+]` | Canonical Outer-to-Inner Resilience Decorator Ordering | `P09` | Orders `Retry` -> `CircuitBreaker` -> `RateLimiter` -> `TimeLimiter` -> call cleanly. |
| `BP-07` | `[+]` | Temporal Replay-Safe Workflow Primitives (`Workflow.*`) | `P10` | Preserves deterministic event-history replay across worker restarts and upgrades. |
| `BP-08` | `[+]` | Apache Pekko Typed `Behavior[T]` & Bounded `restartWithBackoff` | `P12` | Enforces typed actor protocols and halts crash loops with `withLimit(...)`. |
| `BP-09` | `[+]` | Agrona `UnsafeBuffer`, Bounded `OneToOneRingBuffer` & Double Cache-Line Padding | `P13`--`P15` | Achieves zero-alloc SPSC messaging without GC pauses or false sharing. |
| `CP-01` | `[ ]` | Project Panama FFM vs. JNI for Native/SIMD Bindings | `P16` | Prefer `java.lang.foreign` (JDK 22--25) for new native bindings; keep JNI only for legacy ABI wrappers. |
| `CP-02` | `[ ]` | GraalVM Native Image Compilation | `P16` | Best for reflection-free stacks (`Quarkus`, `Micronaut`, `kotlinx.serialization`) with reachability metadata. |
| `AP-01` | `[-]` | Kafka `enable.auto.commit=true` With Async Processing | `P05` | Advances offsets on timer ticks before downstream writes complete, silently dropping records. |
| `AP-02` | `[-]` | Wall-Clock, Random, Direct I/O, or Float Branching Inside Temporal Workflows | `P11` | Triggers `NonDeterministicException` on replay (Subject A `INV-019`). |
| `AP-03` | `[-]` | Unbounded Retries, Missing DLTs & Unpadded Shared Ring-Buffer Indices | `P03`, `P07`, `P15` | Causes retry storms, stuck partitions, and severe cross-core false sharing. |

## 3. Recommended Best Practices ([+]) & Conditional Patterns ([ ])

### `BP-01` `[+]`: Kafka Idempotent Producer (`acks=all` + `max.in.flight` Bound)

- **Why Best Practice**: Pairing `acks=all` with `enable.idempotence=true` and `max.in.flight.requests.per.connection <= MAX_IN_FLIGHT_REQUESTS_PER_CONNECTION_FOR_IDEMPOTENCE` (`apache/kafka @ 5e46592`, `ProducerConfig.java`) tracks producer sequence numbers on the broker, preventing both duplicates and batch reordering across retries.
- **Why Not Alternatives**: Disabling idempotence or allowing unbounded in-flight batches causes silent duplication or out-of-order writes on leader failover.

### `BP-02` `[+]`: Manual Offset Commit, `CooperativeStickyAssignor` & `read_committed`

- **Why Best Practice**: Disabling `enable.auto.commit`, adopting `CooperativeStickyAssignor` (removing `RangeAssignor` in one rolling bounce), and setting `isolation.level=read_committed` on transactional topics eliminates stop-the-world rebalances and prevents uncommitted/aborted records from reaching consumers.
- **Why Not Alternatives**: Eager stop-the-world rebalancing stalls entire consumer groups on every rolling pod restart.

### `BP-03` `[+]`: Spring Kafka `DefaultErrorHandler`, `DeadLetterPublishingRecoverer` & Explicit `AckMode`

- **Why Best Practice**: Pairing `DefaultErrorHandler` (`BackOff`) with `DeadLetterPublishingRecoverer` (`cr.topic() + "-dlt"`, preserving original partition and headers; `spring-projects/spring-kafka @ 5c9c927`) prevents one poison message from blocking a partition forever. Use `AckMode.RECORD` for synchronous per-record handlers or `AckMode.MANUAL` / `MANUAL_IMMEDIATE` for async handoffs.
- **Why Not Alternatives**: Infinite retry loops wedge consumer partitions and delay healthy traffic behind one malformed payload (cross-link Subject G [`solution-backend-arch-eip-cap-and-distributed-tx.md`](../../architecture/solution-and-backend/solution-backend-arch-eip-cap-and-distributed-tx.md)).

### `BP-04` `[+]`: Resilience4j Sliding-Window `CircuitBreaker` (Failure + Slow-Call)

- **Why Best Practice**: Configuring both `failureRateThreshold` and `slowCallRateThreshold` on `COUNT_BASED`/`TIME_BASED` sliding windows with bounded `permittedNumberOfCallsInHalfOpenState` probes (`resilience4j/resilience4j @ 2671d78`) protects callers against both hard `5xx` outages and soft latency brownouts.
- **Why Not Alternatives**: Failure-rate-only breakers remain closed during hanging downstream timeouts, exhausting caller thread pools.

### `BP-05` `[+]`: Bounded `RetryConfig` (`retryExceptions`) & `RateLimiterConfig` Timeouts

- **Why Best Practice**: Capping `maxAttempts` (default `3`), applying backoff/jitter via `IntervalBiFunction`, allowlisting `retryExceptions`, and bounding `RateLimiterConfig` `limitRefreshPeriod`/`timeoutDuration` prevents retry storms and indefinite caller blocking.
- **Why Not Alternatives**: Retrying `4xx` or non-idempotent mutations amplifies incidents and corrupts state.

### `BP-06` `[+]`: Canonical Outer-to-Inner Resilience Decorator Ordering

- **Why Best Practice**: Compose decorators from outer to inner as: **`Retry` -> `CircuitBreaker` -> `RateLimiter` -> `TimeLimiter` -> downstream call** (matching `.NET` `Polly` v8 `ResiliencePipeline`). Each retry attempt respects the open breaker, rate budget, and per-attempt timeout.
- **Why Not Alternatives**: Putting `CircuitBreaker` outside `Retry` counts every transient retry inside the breaker decision inconsistently and lets retries hammer a failing dependency before tripping.

```java
// Original illustrative Resilience4j config: bounded breaker + filtered retry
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

### `BP-07` `[+]`: Temporal Replay-Safe Workflow Primitives (`Workflow.*`)

- **Why Best Practice**: Inside Temporal workflows (`temporalio/sdk-java @ 6160534`), route **all** nondeterministic operations through `Workflow.currentTimeMillis()`, `Workflow.sleep(...)`, `Workflow.randomUUID()`, `Workflow.newRandom()`, and `Workflow.newActivityStub(...)`. This enforces the replay-determinism contract from Subject A [`bytecode-vms-jit-and-resumable-state-machines.md`](../../pl/compilers-types-vms/bytecode-vms-jit-and-resumable-state-machines.md).
- **Why Not Alternatives**: Direct JDK clocks, RNGs, I/O, or host-dependent float branches diverge on replay and halt workflow execution.

### `BP-08` `[+]`: Apache Pekko Typed `Behavior[T]` & Bounded `restartWithBackoff`

- **Why Best Practice**: Typed actors (`apache/pekko @ b5eb0b2`, `Behavior.scala`) enforce message contracts at compile time, while pairing `SupervisorStrategy.restartWithBackoff(...)` with `.withLimit(maxNrOfRetries, withinTimeRange)` terminates runaway crash loops deterministically.
- **Why Not Alternatives**: Untyped actors hide protocol mismatches until runtime; unbounded restart loops burn CPU and log storage indefinitely.

### `BP-09` `[+]`: Agrona `UnsafeBuffer`, Bounded `OneToOneRingBuffer` & Double Cache-Line Padding

- **Why Best Practice**: Re-wrapping existing heap arrays or direct off-heap `ByteBuffer`s via `UnsafeBuffer` (`aeron-io/agrona @ 3b4a46d`), draining SPSC `OneToOneRingBuffer.read(handler, messageCountLimit)` with bounded batch counts, and padding head/tail/correlation indices by **`2 * CACHE_LINE_LENGTH`** eliminates GC churn and x86/ARM prefetcher false sharing on ultra-low-latency paths.
- **Why Not Alternatives**: Per-message wrapper allocations and unpadded shared indices cause stop-the-world GC spikes and cache-line bouncing across CPU cores.

### `CP-01` `[ ]`: Project Panama FFM vs. JNI for Native/SIMD Bindings

- **Apply Only When**: Targeting JDK 22--25+ to call native C/SIMD libraries via `java.lang.foreign` (safer memory lifecycle, no hand-written C glue).
- **Do NOT Apply When**: Maintaining legacy JDK 17-only runtimes that still require JNI.
- **Why Conditional**: Superior safety and maintainability on modern JDKs; gated by runtime version floor.

### `CP-02` `[ ]`: GraalVM Native Image Compilation

- **Apply Only When**: Packaging reflection-free JVM stacks (`Quarkus`, `Micronaut`, `kotlinx.serialization`) with explicit reachability metadata where cold-start latency or memory footprint dominates.
- **Do NOT Apply When**: Relying on heavy dynamic runtime reflection or lacking CI coverage for native-image tests.
- **Why Conditional**: Trades build time and reflection constraints for fast startup and smaller RSS.

## 4. Non-Best-Practices & Anti-Patterns ([-])

### `AP-01` `[-]`: Kafka `enable.auto.commit=true` With Async Processing

- **What It Looks Like**: Leaving `enable.auto.commit=true` while handing consumed records off to async worker pools.
- **Why It Is a Bad Practice**: `INV-032/01` (`P05`) notes offsets advance on timer ticks regardless of whether processing succeeded, silently dropping in-flight or failed records during restarts.
- **Replace With**: Manual offset commit (`AckMode.RECORD` / `MANUAL` / `MANUAL_IMMEDIATE`) after durable completion (`BP-02`, `BP-03`).

### `AP-02` `[-]`: Direct Wall-Clock, Random, I/O, or Float Branching in Temporal Workflows

- **What It Looks Like**: Calling `System.currentTimeMillis()`, `UUID.randomUUID()`, HTTP/DB clients, or FMA/float comparisons inside Temporal workflow methods.
- **Why It Is a Bad Practice**: `INV-032/01` (`P11`) and Subject A (`INV-019`) show this breaks event-history replay and triggers `NonDeterministicException`.
- **Replace With**: `Workflow.*` primitives and recorded Activities (`BP-07`).

### `AP-03` `[-]`: Unbounded Retries, Missing DLTs & Unpadded Ring-Buffer Indices

- **What It Looks Like**: Retrying every exception indefinitely with zero backoff/DLT, or sharing unpadded producer/consumer indices across threads.
- **Why It Is a Bad Practice**: Amplifies outages via retry storms, stalls Kafka partitions on poison pills, and collapses low-latency throughput via false sharing (`INV-032/01` `P03`, `P07`, `P15`).
- **Replace With**: `DefaultErrorHandler` + `-dlt` (`BP-03`), bounded `RetryConfig` (`BP-05`), and `2 * CACHE_LINE_LENGTH` padding (`BP-09`).

## 5. Production Hardening & Review Checklist

- [ ] Kafka producers set `acks=all`, `enable.idempotence=true`, and bounded `max.in.flight` (`BP-01`).
- [ ] Kafka consumers disable `enable.auto.commit`, use `CooperativeStickyAssignor`, and set `read_committed` on transactional topics (`BP-02`, `AP-01`).
- [ ] Spring Kafka uses `DefaultErrorHandler` + `DeadLetterPublishingRecoverer` (`-dlt`) and explicit `AckMode` (`BP-03`).
- [ ] Resilience4j configures failure + slow-call windows, bounded retries with `retryExceptions`, and canonical decorator order (`BP-04`--`BP-06`).
- [ ] Temporal workflows use strictly `Workflow.*` primitives with zero direct clocks/RNG/IO/float branches (`BP-07`, `AP-02`).
- [ ] Pekko actors use typed `Behavior[T]` and `restartWithBackoff(...).withLimit(...)` (`BP-08`).
- [ ] Agrona hot paths reuse `UnsafeBuffer`, bound `read(..., limit)`, and pad indices by `2 * CACHE_LINE_LENGTH` (`BP-09`).
- [ ] Native bindings evaluate Panama FFM on JDK 22+ and Native Image only with verified reachability metadata (`CP-01`, `CP-02`).

## 6. Source Citations

- [`../methodology.md`](../../methodology.md) -- Stage 3 justification rubric and formatting contract.
- `INV-032/01` (`01-messaging-resilience-and-perf.md`) -- Primary static analysis (`P01`--`P16`) and comparison matrix.
- [`../compilers-types-and-vms/bytecode-vms-jit-and-resumable-state-machines.md`](../../pl/compilers-types-vms/bytecode-vms-jit-and-resumable-state-machines.md) -- Subject A replay-determinism contract.
- [`../solution-and-backend-architecture/solution-backend-arch-eip-cap-and-distributed-tx.md`](../../architecture/solution-and-backend/solution-backend-arch-eip-cap-and-distributed-tx.md) -- Subject G Outbox, Inbox, Saga, and DLQ patterns.
- [`../databases-web-messaging-and-di/web-apis-and-messaging.md`](../../xstack/databases-web-messaging-di/web-apis-and-messaging.md) -- Subject I cross-stack messaging gaps.
