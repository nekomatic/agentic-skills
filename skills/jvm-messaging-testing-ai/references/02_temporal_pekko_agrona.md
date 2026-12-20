# Temporal Workflows, Apache Pekko Actors, and Agrona Low-Latency Buffers

## Temporal Java Replay Determinism

## `Temporal` Java SDK: Replay-Safe Determinism

Distilled from cross-source engineering best practices and official documentation.

### Mandatory `Workflow.*` Primitives

Route **every** nondeterministic operation inside Temporal workflow code through SDK helpers:
- Time: `Workflow.currentTimeMillis` (never `System.currentTimeMillis` / `Instant.now`)
- Sleep: `Workflow.sleep(...)` (never `Thread.sleep(...)`)
- RNG / IDs: `Workflow.randomUUID`, `Workflow.newRandom` (never `UUID.randomUUID` / `Math.random`)
- External I/O & side effects: `Workflow.newActivityStub(...)` (never direct HTTP, DB, or file calls)

### Replay Hazards

- Calling JDK clocks, RNGs, direct I/O, or host-dependent FMA/floating-point comparisons inside workflow branches diverges during event-history replay and throws **`NonDeterministicException`**.
- Execute floating-point scoring inside recorded **Activities** and branch exclusively on bit-exact integers or fixed-point values inside workflows.

## Apache Pekko Typed Actors

## `Apache Pekko`: Typed Actors & Bounded Supervision

Distilled from cross-source engineering best practices and official documentation.

### Typed `Behavior` Protocols

- Prefer `pekko.actor.typed` `Behavior` over untyped classic actors so invalid message types fail at compile time instead of becoming dead-letter runtime bugs.
- Keep actor state strictly encapsulated inside message-handling transitions with zero shared mutable references across actor boundaries.

### Bounded `restartWithBackoff` Supervision

- Wrap fallible child actors with `SupervisorStrategy.restartWithBackoff(minBackoff, maxBackoff, randomFactor)` **and** `.withLimit(maxNrOfRetries, withinTimeRange)`.
- Unbounded restart loops burn CPU and flood log backends endlessly during permanent downstream outages.
- Separate blocking JDBC/HTTP calls onto a dedicated pinned/blocking dispatcher so default actor worker threads never starve.

## Agrona Zero-Copy, Panama FFM, and GraalVM

## `Agrona` Low-Latency, Panama FFM & GraalVM Native

Distilled from cross-source engineering best practices and official documentation.

### Zero-Alloc `Agrona` Hot Paths

- Reuse existing heap `byte[]` or direct off-heap `ByteBuffer` memory via **`UnsafeBuffer`** (eliminates per-message wrapper allocation and GC pauses).
- Drain SPSC **`OneToOneRingBuffer.read(handler, messageCountLimit)`** with explicit bounded batch counts.
- Pad shared producer/consumer head, tail, and correlation indices by **`2 * CACHE_LINE_LENGTH`** (128 bytes on x86/ARM) to defeat adjacent cache-line prefetcher **false sharing**.

### Conditional Runtimes

| Choice | Use When | Avoid When |
| --- | --- | --- |
| **Project Panama FFM (`java.lang.foreign`)** | JDK 22--25+ calling native C/SIMD libraries cleanly | Legacy JDK 17-only deployments (keep JNI) |
| **GraalVM Native Image** | Reflection-free stacks (`Quarkus`, `Micronaut`, `kotlinx.serialization`) with verified reachability metadata | Heavy dynamic reflection or missing native-image CI test coverage |
