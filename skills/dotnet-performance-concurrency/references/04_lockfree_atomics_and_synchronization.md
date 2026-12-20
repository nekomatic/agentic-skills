# 04. Lock-Free Atomics, `Lock`, `TaskCompletionSource`, `PeriodicTimer` & `AsyncLocal`

## Contents

1. [`Interlocked` CAS Loops & Memory Ordering](#1-interlocked-cas-loops--memory-ordering)
2. [`.NET 9+` `System.Threading.Lock` for Multi-Field Invariants](#2-net-9-systemthreadinglock-for-multi-field-invariants)
3. [`TaskCompletionSource<T>` & `SemaphoreSlim` Async Gates](#3-taskcompletionsourcet--semaphoreslim-async-gates)
4. [`PeriodicTimer` & Bounded `Parallel.ForEachAsync`](#4-periodictimer--bounded-parallelforeachasync)
5. [Deterministic Timing Tests with `FakeTimeProvider`](#5-deterministic-timing-tests-with-faketimeprovider)
6. [Immutable `AsyncLocal<T>` Copy-On-Write Scopes](#6-immutable-asynclocalt-copy-on-write-scopes)
7. [Verification Checklist](#7-verification-checklist)

---

## 1. `Interlocked` CAS Loops & Memory Ordering

Use `Interlocked` for single-word atomic updates (counters, state flags,
high-water marks) with zero locks and zero allocations. Keep Compare-And-Swap
(`CompareExchange`) loop bodies strictly **pure and side-effect-free**, because
contention causes retries.

- Use `Volatile.Read` / `Volatile.Write` (or `volatile` fields) for acquire /
  release visibility on cross-thread flags; never poll a plain non-volatile
  `bool` or `int`.
- Remember: `Interlocked` applies to **one** memory location; when updating two
  or more coupled fields together (such as `_count` and `_sum`), use
  `System.Threading.Lock`.

```csharp
internal sealed class HighWaterMark
{
    private long _max;

    internal long Value => Interlocked.Read(ref _max);

    internal void Record(long sample)
    {
        long current = Interlocked.Read(ref _max);
        while (sample > current)
        {
            long observed = Interlocked.CompareExchange(ref _max, sample, current);
            if (observed == current)
            {
                return;
            }
            current = observed;
        }
    }
}
```

## 2. `.NET 9+` `System.Threading.Lock` for Multi-Field Invariants

On `.NET 9` and `.NET 10`, `System.Threading.Lock` replaces `new object()` as
the dedicated mutual-exclusion monitor (faster fast path, explicit `EnterScope()`
or C# 13+ `lock (_gate)` support). **Never** `await`, perform I/O, or invoke
unknown external callbacks while holding a lock.

```csharp
internal sealed class BoundedWindowStats
{
    private readonly Lock _gate = new();
    private long _count;
    private double _sum;

    internal void Add(double value)
    {
        using (_gate.EnterScope())
        {
            _count++;
            _sum += value;
        }
    }

    internal (long Count, double Average) Snapshot()
    {
        using (_gate.EnterScope())
        {
            return (_count, _count == 0 ? 0.0 : _sum / _count);
        }
    }
}
```

On `.NET 8` (where `System.Threading.Lock` is absent), keep a private
`readonly object _gate = new();` with `lock (_gate)`.

## 3. `TaskCompletionSource<T>` & `SemaphoreSlim` Async Gates

### Deadlock-Safe `TaskCompletionSource<T>`

Without `TaskCreationOptions.RunContinuationsAsynchronously`, the awaiting
caller's continuation runs **inline on the thread calling `TrySetResult`**,
risking lock reentrancy deadlocks and hijacking sensitive producer/I/O threads.
Prefer `TrySet*` over throwing `Set*` when multiple threads can race.

```csharp
internal sealed class SingleShotSignal
{
    private readonly TaskCompletionSource<bool> _tcs =
        new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _completed;

    internal Task WaitAsync(CancellationToken ct) => _tcs.Task.WaitAsync(ct);

    internal bool TrySignal() =>
        Interlocked.Exchange(ref _completed, 1) == 0 && _tcs.TrySetResult(true);

    internal bool TryFail(Exception ex) =>
        Interlocked.Exchange(ref _completed, 1) == 0 && _tcs.TrySetException(ex);
}
```

### Bounded Async Concurrency Gate (`SemaphoreSlim`)

Place `await _gate.WaitAsync(ct)` **outside** the `try { ... } finally { _gate.Release(); }`
block so a canceled wait never over-releases the semaphore and triggers
`SemaphoreFullException`. Never call synchronous `SemaphoreSlim.Wait()` inside
async server or UI handlers.

```csharp
internal sealed class ThrottledExecutor : IDisposable
{
    private readonly SemaphoreSlim _gate;

    internal ThrottledExecutor(int maxConcurrency)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxConcurrency);
        _gate = new SemaphoreSlim(maxConcurrency, maxConcurrency);
    }

    internal async Task<TResult> RunAsync<TResult>(
        Func<CancellationToken, Task<TResult>> action,
        CancellationToken ct)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            return await action(ct).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose() => _gate.Dispose();
}
```

## 4. `PeriodicTimer` & Bounded `Parallel.ForEachAsync`

`PeriodicTimer` (with `TimeProvider` overload on `.NET 8+`) is the drift-free
async replacement for `System.Timers.Timer`. It is strictly **single-consumer**:
never invoke `WaitForNextTickAsync` concurrently from two tasks.

Always set `ParallelOptions.MaxDegreeOfParallelism` and forward
`CancellationToken` in `Parallel.ForEachAsync`.

```csharp
internal static class PollingBatchRunner
{
    internal static async Task RunAsync(
        IReadOnlyList<Uri> targets,
        Func<Uri, CancellationToken, ValueTask> probeAsync,
        TimeProvider clock,
        TimeSpan interval,
        int maxConcurrency,
        CancellationToken ct)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxConcurrency);
        using var timer = new PeriodicTimer(interval, clock);
        var options = new ParallelOptions
        {
            MaxDegreeOfParallelism = maxConcurrency,
            CancellationToken = ct
        };

        try
        {
            while (await timer.WaitForNextTickAsync(ct).ConfigureAwait(false))
            {
                await Parallel.ForEachAsync(targets, options, probeAsync).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Normal graceful shutdown.
        }
    }
}
```

## 5. Deterministic Timing Tests with `FakeTimeProvider`

Inject `TimeProvider` into timers, timeouts, and reactive operators so tests
use `Microsoft.Extensions.Time.Testing.FakeTimeProvider` and advance virtual
time instantaneously instead of flaky `Task.Delay` waits.

```csharp
using Microsoft.Extensions.Time.Testing;

internal static class PollingBatchTestShape
{
    internal static async Task AdvancesOnVirtualTickAsync()
    {
        var clock = new FakeTimeProvider();
        using var cts = new CancellationTokenSource();
        int ticks = 0;

        Task run = PollingBatchRunner.RunAsync(
            [new Uri("https://example.invalid")],
            (_, _) => { Interlocked.Increment(ref ticks); return ValueTask.CompletedTask; },
            clock,
            TimeSpan.FromSeconds(10),
            maxConcurrency: 2,
            cts.Token);

        clock.Advance(TimeSpan.FromSeconds(10));
        await Task.Yield();
        await cts.CancelAsync();
        await run;
    }
}
```

## 6. Immutable `AsyncLocal<T>` Copy-On-Write Scopes

`AsyncLocal<T>` flows across `await` and `Task.Run` by copying the **object
reference**, not cloning its graph. Mutating a `List<T>` or mutable DTO stored
in `AsyncLocal<T>` leaks state across sibling concurrent tasks and causes data
races.

Store strictly **immutable** `sealed record` / `readonly record struct` /
`string` / `ImmutableArray<T>` values, and restore the prior value via an
`IDisposable` scope token.

```csharp
using System.Collections.Immutable;

internal sealed record AmbientTraceScope(string CorrelationId, ImmutableArray<string> Tags);

internal static class AmbientTraceContext
{
    private static readonly AsyncLocal<AmbientTraceScope?> s_current = new();

    internal static AmbientTraceScope Current =>
        s_current.Value ?? new AmbientTraceScope(string.Empty, []);

    internal static IDisposable Push(string correlationId, string initialTag)
    {
        AmbientTraceScope? previous = s_current.Value;
        s_current.Value = new AmbientTraceScope(correlationId, [initialTag]);
        return new ScopeHandle(previous);
    }

    internal static IDisposable AddTag(string tag)
    {
        AmbientTraceScope? previous = s_current.Value;
        AmbientTraceScope baseScope = previous ?? new AmbientTraceScope(string.Empty, []);
        s_current.Value = baseScope with { Tags = baseScope.Tags.Add(tag) };
        return new ScopeHandle(previous);
    }

    private sealed class ScopeHandle(AmbientTraceScope? previous) : IDisposable
    {
        public void Dispose() => s_current.Value = previous;
    }
}
```

Prefer explicit method parameters or DI over `AsyncLocal<T>` whenever call
graphs stay simple.

## 7. Verification Checklist

- [ ] CAS retry bodies are pure and side-effect-free; cross-thread flags use `Volatile` or `Interlocked`.
- [ ] Multi-field synchronous invariants use `System.Threading.Lock` (`.NET 9+`) with zero `await`/I/O inside scope.
- [ ] Every `TaskCompletionSource<T>` passes `TaskCreationOptions.RunContinuationsAsynchronously`.
- [ ] `SemaphoreSlim.WaitAsync(ct)` runs strictly outside `try { ... } finally { _gate.Release(); }`.
- [ ] `PeriodicTimer` is single-consumer, disposed via `using`, and accepts an injected `TimeProvider`.
- [ ] `Parallel.ForEachAsync` sets finite `MaxDegreeOfParallelism` and propagates `CancellationToken`.
- [ ] `AsyncLocal<T>` stores immutable records/collections only and restores previous values on `Dispose`.
