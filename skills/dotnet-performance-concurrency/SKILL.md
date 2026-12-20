---
name: dotnet-performance-concurrency
description: >-
  Engineer zero-copy memory pooling, System.IO.Pipelines framing, bounded Channels
  and TPL Dataflow backpressure, lock-free atomics, CPU SIMD, Math.NET Numerics,
  deterministic resource lifetimes, and reactive streams on .NET 8, .NET 9, and
  .NET 10. USE FOR: ArrayPool, MemoryOwner, SpanOwner, RecyclableMemoryStreamManager,
  PipeReader, StringPool, SearchValues, Channel.CreateBounded, TransformBlock,
  Interlocked CAS, System.Threading.Lock, TaskCompletionSource, SemaphoreSlim,
  PeriodicTimer, Parallel.ForEachAsync, AsyncLocal, Vector128/256/512,
  TensorPrimitives, MathNet.Numerics, IDisposable, IAsyncDisposable, SafeHandle,
  AsyncLazy, Rx.NET, Ix.NET, Cysharp R3, TigerStyle bounds, and Native AOT tuning.
  DO NOT USE FOR: post-.NET 10 previews, ASP.NET Core middleware or Minimal API
  routing, EF Core query tuning, distributed actor clusters, or read-only PR audits.
license: MIT
compatibility: ".NET 8, .NET 9, .NET 10 (C# 12-14)"
metadata:
  style: tech
  domain: performance-concurrency
  target-tfm: net8.0-net10.0
---

# Performance, Memory & Concurrency Collective Engineering Reference (.NET 8--10)

This skill consolidates the memory pooling, zero-copy streaming, bounded queue
backpressure, lock-free concurrency, CPU SIMD, numerical computing, resource
lifetime, reactive stream, and Native AOT performance guidance needed to build
and harden production `.NET 8`, `.NET 9`, and `.NET 10` workloads.

## Version & API Boundary

- **Target frameworks**: `net8.0`, `net9.0`, and `net10.0` exclusively. Reject
  post-`.NET 10` preview TFMs and APIs.
- **Version-gated platform APIs**:
  - `ArrayPool<T>`, `MemoryPool<T>`, `System.IO.Pipelines`,
    `System.Threading.Channels`, `PeriodicTimer(period, TimeProvider)`,
    `SearchValues<char>` / `SearchValues<byte>`, `Parallel.ForEachAsync`,
    `ArgumentOutOfRangeException.ThrowIf*`, and `ObjectDisposedException.ThrowIf`:
    `.NET 8+`.
  - `System.Threading.Lock`, `TensorPrimitives` expanded math operations, and
    `SearchValues<string>` multi-token scanning: `.NET 9+`.
  - `System.Linq.AsyncEnumerable` built-in BCL async LINQ operators: `.NET 10+`
    (remove redundant `System.Linq.Async` packages on `net10.0` to avoid `CS0121`
    ambiguity).
- **Pinned third-party library lines**:
  - `CommunityToolkit.HighPerformance` & `CommunityToolkit.Diagnostics` (MIT):
    `ArrayPoolBufferWriter<T>`, `MemoryBufferWriter<T>`, `MemoryOwner<T>`,
    `SpanOwner<T>`, bounded `StringPool`, `Guard`, and `ThrowHelper`.
  - `Microsoft.IO.RecyclableMemoryStream` (MIT): pooled block-chain `Stream` with
    explicit free-pool byte caps.
  - `Nerdbank.Streams` (MIT): `Sequence<T>`, `SequenceTextReader`,
    `BufferTextWriter`, and WebSocket `UsePipe`.
  - `System.Reactive` (Rx.NET, MIT) & `System.Interactive.Async` (Ix.NET, MIT):
    avoid `IQbservable<T>` under Native AOT and avoid unbounded
    `IObservable<T>.ToAsyncEnumerable`.
  - `R3` (`1.3.1`, MIT): `Observable<T>`, `OnErrorResume`, `AwaitOperation`,
    `TimeProvider`/`FrameProvider`, `DisposableBag`, and `ObservableTracker`.
  - `Microsoft.VisualStudio.Threading` (MIT): `AsyncLazy<T>.DisposeValueAsync`
    and `VSTHRD112`/`VSTHRD113` analyzers.
  - `MathNet.Numerics` (MIT): managed linear algebra, decompositions, statistics,
    distributions, interpolation, and FFT; treat native MKL/OpenBLAS providers as
    conditional deployment dependencies.
- **C# design hygiene**: Default concrete types to `internal sealed` (reserving
  `public` for exported APIs). Prefer immutable DTOs (`sealed record`,
  `readonly record struct`, `required init`), explicit `CancellationToken`
  propagation, and zero unflagged `null!`, `default!`, or `!.` suppressions.

Read [00_baseline_and_decision_matrix.md](references/00_baseline_and_decision_matrix.md)
for the complete version matrix, Socratic architecture intake, ADR template, and
Native AOT compatibility table.

## How to Use This Skill

1. Confirm the target TFM (`net8.0`, `net9.0`, or `net10.0`), deployment model
   (JIT vs. Native AOT), and **measured baseline** (`BenchmarkDotNet`,
   `dotnet-counters`, or `dotnet-trace`) before adding manual pooling, SIMD, or
   data-oriented complexity.
2. Open the **single most specific** reference file from the **Capability
   Index** below. Do not bulk-read every reference into context at once.
3. For end-to-end wiring shapes, inspect the matching folder under
   [examples/README.md](examples/README.md).
4. Before completing any hot-path, concurrency, pooling, or lifetime change,
   walk the **Pre-Flight Checklist** at the end of this file.

## Mental Model (7 Invariants)

1. **Measure before optimizing.** Ordinary CRUD workloads belong on clear BCL
   APIs (`JsonSerializer.DeserializeAsync`, `Stream.CopyToAsync`). Introduce
   `ArrayPool<T>`, `PipeReader`, `Vector128`/`256`, or init-only SoA rings only
   after profiling identifies an allocation, LOH, cache, or p99 bottleneck.
2. **Bound every resource and check every count.** Every queue
   (`Channel.CreateBounded<T>`), TPL Dataflow block (`BoundedCapacity`), batch,
   loop, and frame buffer requires an explicit upper bound, `checked(...)` size
   arithmetic, and paired entry/exit assertions.
3. **Pooled memory owns a strict lifetime.** Return `ArrayPool<T>` buffers in
   `finally` (with `clearArray: true` for secrets or PII), track exact logical
   length via `MemoryOwner<T>`/`ArrayPoolBufferWriter<T>`, and never let pooled
   `Span<T>`, `Memory<T>`, or `ReadOnlySequence<byte>` escape past `Dispose`.
4. **Never stall or hijack producer threads.** Set
   `AllowSynchronousContinuations = false` on bounded channels, pass
   `TaskCreationOptions.RunContinuationsAsynchronously` to every
   `TaskCompletionSource<T>`, never `await` inside `System.Threading.Lock`, and
   never use `Channel.CreateUnbounded<T>` for network-facing ingress.
5. **Keep ambient and reactive state deterministic.** Store strictly immutable
   records inside `AsyncLocal<T>`, inject `TimeProvider` (tested with
   `FakeTimeProvider`) into `PeriodicTimer` and `R3`, serialize multi-thread
   `R3` producers with `.Synchronize()`, and bridge push `IObservable<T>` to
   pull `IAsyncEnumerable<T>` exclusively through a bounded `Channel<T>`.
6. **Own disposal explicitly.** Use minimal `sealed` `IDisposable` (no
   finalizer) for managed-only owners, `Dispose(bool)` only for unsealed base
   classes, `IAsyncDisposable` + `await using` + `CreateAsyncScope` for async
   cleanup, and `SafeHandle` with paired `DangerousAddRef`/`DangerousRelease`
   for raw OS handles. Never manually dispose DI-resolved services.
7. **Prefer portable, AOT-safe primitives first.** Reach for `SearchValues<T>`,
   `TensorPrimitives`, `[LoggerMessage]`, and `IObservable<T>`/`R3` before
   custom ISA intrinsics. Ban `string.Intern` on dynamic input, `IQbservable<T>`
   in trimmed/AOT apps, and unguarded `stackalloc` lengths.

## Capability Index

References are grouped by category prefix (`00_` baseline through `09_`
diagnostics and anti-patterns). Start with one file; load a companion only when
a task crosses boundaries.

### Baseline & Architecture (`00_`)
- [00_baseline_and_decision_matrix.md](references/00_baseline_and_decision_matrix.md): `.NET 8/9/10` feature and Native AOT matrix, package pins, Socratic intake questions, trade-off matrix, and ADR/EARS template.

### Zero-Copy Memory & Streaming (`01_`--`02_`)
- [01_pooling_span_and_recyclable_streams.md](references/01_pooling_span_and_recyclable_streams.md): `Span<T>`, `Memory<T>`, `ArrayPool<T>`, `ArrayPoolBufferWriter<T>`, `MemoryBufferWriter<T>`, `MemoryOwner<T>`, `SpanOwner<T>`, `RecyclableMemoryStreamManager` options/events, zero-copy gRPC `Marshaller`, `MemoryMarshal.Cast`, and fixed SoA rings.
- [02_pipelines_pipereader_and_stringpool.md](references/02_pipelines_pipereader_and_stringpool.md): `System.IO.Pipelines` `PipeReader`/`PipeWriter` framing, `ReadOnlySequence<byte>`, `AdvanceTo(consumed, examined)`, backpressure thresholds, `Nerdbank.Streams` (`Sequence<T>`, `UsePipe`, `MultiplexingStream`), bounded `StringPool`, `SearchValues<T>`, and `[LoggerMessage]`.

### Queues, Backpressure & Concurrency (`03_`--`04_`)
- [03_channels_dataflow_and_backpressure.md](references/03_channels_dataflow_and_backpressure.md): `Channel.CreateBounded<T>` full modes, `itemDropped` telemetry, local mailbox actors, Rx-to-Channel-to-`IAsyncEnumerable` bridge, bounded TPL Dataflow meshes (`TransformBlock`, `BatchBlock`, `ActionBlock`, `BroadcastBlock`, `NullTarget<T>`), and graceful `BackgroundService` shutdown drain.
- [04_lockfree_atomics_and_synchronization.md](references/04_lockfree_atomics_and_synchronization.md): `Interlocked` CAS loops, memory barriers/`Volatile`, `.NET 9+` `System.Threading.Lock`, `TaskCompletionSource` (`RunContinuationsAsynchronously`), `SemaphoreSlim`, `PeriodicTimer` + `FakeTimeProvider`, `Parallel.ForEachAsync`, and immutable `AsyncLocal<T>` scopes.

### SIMD, Numerics & Lifetimes (`05_`--`06_`)
- [05_simd_vector_tensorprimitives_and_mathnet.md](references/05_simd_vector_tensorprimitives_and_mathnet.md): `TensorPrimitives`, `Vector128`/`Vector256`/`Vector512` portable loops, runtime ISA dispatch and `[SkipLocalsInit]` padding invariants, plus `MathNet.Numerics` linear algebra, decompositions, statistics, distributions, interpolation, RNGs, in-place reuse, and native provider caveats.
- [06_resource_lifetimes_disposable_and_safehandle.md](references/06_resource_lifetimes_disposable_and_safehandle.md): Minimal `sealed` `IDisposable`, unsealed `Dispose(bool)`, dual `IAsyncDisposable`/`IDisposable` with `await using`, `SafeHandle` with balanced `DangerousAddRef`/`DangerousRelease`, `AsyncLazy<T>` sentinel disposal, `VSTHRD112`/`VSTHRD113`, and DI ownership boundaries.

### Reactive Streams, TigerStyle & Optimization Pipeline (`07_`--`08_`)
- [07_async_streams_rx_ix_and_r3.md](references/07_async_streams_rx_ix_and_r3.md): `IAsyncEnumerable<T>` and `.NET 10` `System.Linq.AsyncEnumerable`, Rx.NET (`Throttle`/`Sample`/`Buffer`/`Switch`, `IScheduler`, `ADR 0004`, `ADR 0008`), Ix.NET interop, and Cysharp `R3` (`Observable<T>`, `OnErrorResume`, `AwaitOperation`, `TimeProvider`/`FrameProvider`, `ReactiveProperty`, `DisposableBag`, `ObservableTracker`, `Synchronize`, and Rx.NET-to-R3 migration diffs).
- [08_tigerstyle_bounds_dod_and_pipeline.md](references/08_tigerstyle_bounds_dod_and_pipeline.md): Normative TigerStyle / NASA Power of Ten C# rules, `Guard`/`ThrowHelper`, `checked` math, DOD/SoA conditional criteria, and the gated 6-phase optimization pipeline with stop-gates, 3-cycle retry cap, and rollback protocol.

### Diagnostics, Native AOT & Anti-Patterns (`09_`)
- [09_diagnostics_aot_and_antipatterns.md](references/09_diagnostics_aot_and_antipatterns.md): Native AOT readiness matrix, compiler/analyzer diagnostics, consolidated triage tables, and minimal Bad-to-Good hardening diffs for leaks, OOMs, deadlocks, races, and framing bugs.

## Pre-Flight Checklist

- [ ] Target TFM is strictly `net8.0`, `net9.0`, or `net10.0` (zero post-`.NET 10` previews).
- [ ] Hotspot optimization is backed by measured baseline evidence (`BenchmarkDotNet`, `dotnet-counters`, or `dotnet-trace`).
- [ ] Every `ArrayPool<T>.Shared.Rent` returns inside `finally` (with `clearArray: true` for secrets or PII), and zero pooled slices escape `Dispose`.
- [ ] `RecyclableMemoryStreamManager` sets `MaximumBufferSize`, `MaximumSmallPoolFreeBytes`, `MaximumLargePoolFreeBytes`, and `ThrowExceptionOnToArray = true`.
- [ ] Every `PipeReader` loop checks `result.IsCanceled`, `buffer.Length > MaxFrameBytes`, calls `AdvanceTo(buffer.Start, buffer.End)`, and calls `CompleteAsync` in `finally`.
- [ ] Every `Channel` uses `CreateBounded<T>` with explicit `FullMode`, `AllowSynchronousContinuations = false`, and drop telemetry; every TPL Dataflow block sets explicit `BoundedCapacity` and `NullTarget<T>` fallback for filtered links.
- [ ] Every `TaskCompletionSource<T>` passes `TaskCreationOptions.RunContinuationsAsynchronously`, and `SemaphoreSlim.Release` sits in `finally` outside acquisition.
- [ ] `AsyncLocal<T>` holds strictly immutable records; `PeriodicTimer` and `R3` time operators accept injectable `TimeProvider`.
- [ ] `SafeHandle` subclasses implement `ReleaseHandle` and pair `DangerousAddRef` with `DangerousRelease` in `finally`; async disposables use `await using` and `CreateAsyncScope`.
- [ ] `string.Intern` is absent on dynamic input; `IObservable<T>.ToAsyncEnumerable` and `IQbservable<T>` are absent from streaming and AOT paths.
- [ ] Dynamic-length `stackalloc`, unguarded `(byte)char` truncation, `DateTime.Now`, and avoidable hot-path `.ToArray()`/`.Substring()` copies are eliminated.
- [ ] All code defaults concrete types to `internal sealed`, uses immutable DTOs, propagates `CancellationToken`, and contains zero unflagged `null!`/`default!`/`!.`.

## Where to Look Inside This Skill

The skill is self-contained -- `references/` explains the *why* and `examples/`
shows the *how*:

- `references/` -- capability-indexed deep dives (`00_` through `09_`). Load the
  single file matching your task before editing.
- [examples/README.md](examples/README.md) -- index of four original MIT
  `.NET 8--10` source skeletons (not full buildable solutions):
  - `examples/pipelines_arraypool_parser/` -- `PipeReader` framing,
    `SearchValues<byte>`, `ArrayPool<byte>` `try/finally` writer, immutable
    `FrameRecord`.
  - `examples/channels_backpressure_worker/` -- `Channel.CreateBounded<T>`,
    `BoundedChannelFullMode.Wait`, drop telemetry, `PeriodicTimer` batch flush,
    graceful `CancellationToken` drain.
  - `examples/simd_vector_accumulate/` -- `TensorPrimitives` and portable
    `Vector<float>` accumulation with scalar tail and bounds guards.
  - `examples/r3_async_disposable_lifetime/` -- `R3` `Debounce` +
    `SubscribeAwait` (`AwaitOperation.Switch`), `TimeProvider`,
    `DisposableBag`, `SafeHandle` lease balance, `IAsyncDisposable` +
    `IDisposable`, and bounded `IAsyncEnumerable` bridge.
