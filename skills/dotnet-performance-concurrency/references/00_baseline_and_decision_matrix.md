# 00. Performance, Memory & Concurrency Baseline and Decision Matrix (.NET 8--10)

## Contents

1. [`.NET 8 / 9 / 10` Feature & API Baseline](#1-net-8--9--10-feature--api-baseline)
2. [Native AOT & Trimming Compatibility Matrix](#2-native-aot--trimming-compatibility-matrix)
3. [Socratic Architecture Intake (Pre-Optimization Gate)](#3-socratic-architecture-intake-pre-optimization-gate)
4. [Memory, Streaming & Concurrency Decision Matrix](#4-memory-streaming--concurrency-decision-matrix)
5. [Functional Error-Handling & Boundary Note](#5-functional-error-handling--boundary-note)
6. [1-Page MADR ADR & EARS Template](#6-1-page-madr-adr--ears-template)

---

## 1. `.NET 8 / 9 / 10` Feature & API Baseline

Target strictly `net8.0`, `net9.0`, and `net10.0`. Do not adopt post-`.NET 10`
preview TFMs or APIs.

| Capability | `.NET 8` | `.NET 9` | `.NET 10` | Key Operational Note |
| --- | --- | --- | --- | --- |
| `ArrayPool<T>` / `MemoryPool<T>` | Built-in | Built-in | Built-in | Always return in `finally`; pass `clearArray: true` for secrets |
| `System.IO.Pipelines` | Built-in | Built-in | Built-in | Pair `AdvanceTo(buffer.Start, buffer.End)` with `MaxFrameBytes` |
| `System.Threading.Channels` | Built-in | Built-in | Built-in | Use `CreateBounded<T>` with `itemDropped` telemetry |
| `PeriodicTimer(period, TimeProvider)` | Built-in | Built-in | Built-in | Strictly single-waiter; test with `FakeTimeProvider` |
| `SearchValues<char>` / `<byte>` | Built-in | Built-in | Built-in | Cache as `static readonly` fields |
| `SearchValues<string>` (multi-token) | Absent | Built-in | Built-in | SIMD-accelerated literal matching with `StringComparison` |
| `System.Threading.Lock` | Absent | Built-in | Built-in | Dedicated monitor type; never `await` inside `lock (_gate)` |
| `TensorPrimitives` (expanded ops) | Core subset | ~200 span ops | ~200 span ops | Prefer over manual `Avx2`/`AdvSimd` loops |
| `System.Linq.AsyncEnumerable` | Package (`System.Linq.Async`) | Package (`System.Linq.Async`) | Built-in BCL | Drop redundant `System.Linq.Async` on `net10.0` (`CS0121`) |
| `ArgumentOutOfRangeException.ThrowIf*` | Built-in | Built-in | Built-in | Pair entry guards with exit `Debug.Assert` |
| `ObjectDisposedException.ThrowIf` | Built-in | Built-in | Built-in | Use in disposable guards instead of manual `if/throw` |

## 2. Native AOT & Trimming Compatibility Matrix

| Library / API Surface | License | Native AOT | Notes & Required Guards |
| --- | --- | --- | --- |
| `System.Threading.Channels` | MIT (BCL) | `[+]` Full | Zero reflection; safe across all TFMs |
| `System.Threading.Tasks.Dataflow` | MIT (BCL) | `[+]` Full | Keep delegates non-reflective; set explicit `BoundedCapacity` |
| `System.IO.Pipelines` | MIT (BCL) | `[+]` Full | Zero-copy framing; enforce `MaxFrameBytes` |
| `CommunityToolkit.HighPerformance` | MIT | `[+]` Full | `ArrayPoolBufferWriter`, `MemoryOwner`, `SpanOwner`, `StringPool` |
| `CommunityToolkit.Diagnostics` | MIT | `[+]` Full | `Guard` and `ThrowHelper` shrink hot-path IL |
| `Microsoft.IO.RecyclableMemoryStream` | MIT | `[+]` Full | Configure pool caps and `ThrowExceptionOnToArray = true` |
| `Nerdbank.Streams` | MIT | `[+]` Full | `Sequence<T>`, `UsePipe`; secure `MultiplexingStream` externally |
| `TensorPrimitives` / `Vector128`/`256` | MIT (BCL) | `[+]` Full | Always include scalar tail and safe fallback |
| `Sep` (`nietras/Sep`) | MIT | `[+]` Full | Declares `IsTrimmable=true` & `IsAotCompatible=true` |
| `System.Reactive` (`IObservable<T>`) | MIT | `[+]` Core only | **Ban `IQbservable<T>`** (`IL2026`/`IL2060`, `Expression.Compile`) |
| `System.Linq.Async.SourceGenerator` | MIT | `[+]` Full | Compile-time operators for `net8.0`/`net9.0` |
| `R3` (`1.3.1`) | MIT | `[+]` Full | Abstract-class core; zero expression-tree rewriters |
| `Microsoft.VisualStudio.Threading` | MIT | `[+]` Analyzers | Enable `VSTHRD112` and `VSTHRD113` |
| `MathNet.Numerics` (managed) | MIT | `[ ]` Conditional | Pure managed works widely; test trimmed builds; native MKL/OpenBLAS need native binary packaging |

## 3. Socratic Architecture Intake (Pre-Optimization Gate)

Do **not** introduce manual `ArrayPool<T>`, `unsafe` spans, custom `PipeReader`
loops, ISA-specific SIMD kernels, or init-only DOD/SoA structures until these
questions are answered and recorded:

1. **Measured Bottleneck**: Do `BenchmarkDotNet`, `dotnet-counters`, or
   `dotnet-trace` profiles show GC pauses, LOH churn, CPU cache misses, or p99
   latency dominating a self-contained hot path -- or is this ordinary CRUD
   where readable BCL code wins?
2. **Streaming vs. Buffered**: Do you parse incremental network/protocol frames
   requiring `PipeReader`/`IDuplexPipe`, or do `JsonSerializer.DeserializeAsync`
   and `Stream.CopyToAsync` meet the latency budget?
3. **Hard Upper Bounds**: What compile-time or configured ceilings cap every
   loop, batch size, queue depth, frame byte length, and pool retention budget
   so untrusted input cannot trigger OOM or CPU spin?
4. **Overflow & Backpressure Contract**: When a bounded queue saturates, must
   callers backpressure/shed (`Wait` + HTTP `429`/`503`), drop oldest live ticks
   (`DropOldest`), or drop incoming best-effort telemetry (`DropWrite`) -- and
   which counter records drops?
5. **Lifetime & Clearing Policy**: Do pooled buffers ever hold secrets, tokens,
   or PII requiring `clearArray: true` and `CryptographicOperations.ZeroMemory`?
   Do any resources need `IAsyncDisposable` or `SafeHandle`?
6. **Target Runtime & AOT Constraints**: Must the binary publish with
   `<PublishAot>true</PublishAot>` or trimming (`IL2026`/`IL3050`/`IL2060` as
   errors), and which CPU architectures (x64, ARM64, WASM) must SIMD kernels
   support?
7. **Zero-Copy, Immutability & Null-Free Contracts**: Can hot paths stay
   zero-copy (`ReadOnlySpan<T>`, `ReadOnlyMemory<T>`, `ReadOnlySequence<byte>`,
   `IBufferWriter<byte>`, `SearchValues<T>`), immutable (`sealed record`,
   `readonly record struct`, `ImmutableArray<T>`), `internal sealed` by default,
   and free of `null!`, `default!`, and `!.` suppressions?

## 4. Memory, Streaming & Concurrency Decision Matrix

| Option | Apply When | Do NOT Apply When | Key Risk |
| --- | --- | --- | --- |
| Standard BCL (`DeserializeAsync`, `CopyToAsync`, `List<T>`) | Ordinary CRUD APIs & low/medium-volume jobs | Proven GC/LOH/p99 bottleneck on hot path | Higher steady-state allocations at extreme RPS |
| `ArrayPool<T>` / `MemoryOwner<T>` / `ArrayPoolBufferWriter<T>` | Variable or fixed scratch buffers >= KB range on hot paths | Cold paths or code that cannot guarantee `finally`/`using` | Use-after-return corruption; stale secret bytes |
| `RecyclableMemoryStreamManager` | Legacy/SDK APIs requiring a `Stream` without LOH doubling | Pipelines already using `IBufferWriter<byte>` / `PipeWriter` | Unbounded idle RAM if free-pool caps are omitted |
| `PipeReader` / `PipeWriter` | Custom incremental binary/line protocol framing | Standard JSON/HTTP payloads meeting SLA | `AdvanceTo` spin loop or unbounded frame buffer |
| `Nerdbank.Streams` (`Sequence<T>`, `UsePipe`) | Adapting `WebSocket` to `IDuplexPipe` or building pooled sequences | HTTP/2 + gRPC already handles multiplexing and auth | `MultiplexingStream` lacks built-in auth/quotas |
| `Channel.CreateBounded<T>` | In-process async producer/consumer queues or single-writer mailboxes | Distributed durable workflows requiring crash survival | Unbounded growth if `CreateUnbounded` is used |
| `TPL Dataflow` bounded DAG | Multi-stage CPU/IO ETL with parallel transforms and batching | Simple 1-producer/1-consumer queue | Default `BoundedCapacity = -1` disables backpressure |
| `System.Threading.Lock` / `Interlocked` | Multi-field sync invariants (`Lock`) or single-word counters (`Interlocked`) | Async critical sections (use `SemaphoreSlim`) | `await` inside lock; ABA/re-exec side effects in CAS |
| `TensorPrimitives` / `Vector128`/`256` | Measured numeric/byte-scan hotspots over contiguous spans | Small cold arrays where scalar code is clearer | Missing scalar tail; wrong ISA dispatch fallback |
| `MathNet.Numerics` | Dense/sparse linear algebra, decompositions, stats, distributions, interpolation | Simple dot product/sum (use `TensorPrimitives`) | Temporary matrix churn in loops; native provider packaging |
| Init-only DOD / SoA rings | Profile-proven p99 cores (telemetry, codecs, matching) | Ordinary domain CRUD entities | Higher index/lifetime maintenance cost |
| `R3` vs. `System.Reactive` | New push event streams needing `TimeProvider`, `AwaitOperation`, AOT | Existing `System.Reactive` codebase without migration need | Both are push-only (no native backpressure) |

## 5. Functional Error-Handling & Boundary Note

Hot-path and concurrency designs frequently pair cleanly with *Parse, Don't
Validate* boundary structs (`internal readonly record struct` with
`TryParse(ReadOnlySpan<char>, out var)`) so inner loops never re-validate raw
strings or pay exception-throw costs for routine rejected frames. Keep domain
calculations pure with explicit timestamps or `TimeProvider`, and reserve
exceptions for unexpected infrastructure faults or violated internal invariants.

## 6. 1-Page MADR ADR & EARS Template

Use this template before starting any high-complexity optimization:

```markdown
# ADR-NNN: Performance, Memory Bounds & Concurrency Strategy

- **Status**: Proposed (awaiting sign-off)
- **Target Framework**: `.NET 8` | `.NET 9` | `.NET 10`
- **Publish Mode**: JIT | Native AOT (`IsAotCompatible=true`)
- **Workload Profile**: Ordinary CRUD | Streaming Codec | Profile-Proven Hot Path

## Context & Decision Drivers
- Measured baseline (RPS / p99 / GC pause / allocs per op): `<fill>`
- Hard capacity ceilings (max frame, batch, queue, pool free bytes): `<fill>`
- Architecture targets (x64 / ARM64 / WASM): `<fill>`

## Considered Options
1. Standard BCL baseline (lowest complexity)
2. Pooled streaming / bounded queues (`ArrayPool` / `PipeReader` / `Channel`)
3. Specialized kernel (runtime SIMD dispatch / DOD SoA ring / native BLAS)

## Decision & Trade-Offs
- **Chosen Option**: `<option>`
- **Why Not Alternatives**: `<1-2 concise sentences>`
- **Accepted Downsides**: `<trade-off>`

## Requirements (EARS + RFC 2119)
- **REQ-01 (Ubiquitous)**: All hot-path loops, queues, and rented buffers MUST enforce explicit upper bounds.
- **REQ-02 (Unwanted Behavior)**: IF a bounded queue or frame exceeds its ceiling, THEN the boundary MUST shed or abort cleanly and increment a low-cardinality counter.
- **REQ-03 (Ubiquitous)**: Rented `ArrayPool<T>` buffers MUST return in `finally` (with `clearArray: true` when holding secrets or PII).
- **REQ-04 (Where)**: WHERE Native AOT is enabled, CI MUST treat `IL2026`, `IL3050`, and `IL2060` as build errors.

## Sign-Off Gate
- [ ] Baseline profiling evidence recorded.
- [ ] Rollback commit/toggle strategy documented.
```
