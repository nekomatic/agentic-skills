# 07. Async Streams (`IAsyncEnumerable`), Rx.NET, Ix.NET & Cysharp R3

## Contents

1. [Choosing Between `IAsyncEnumerable`, Rx.NET, Ix.NET & R3](#1-choosing-between-iasyncenumerable-rxnet-ixnet--r3)
2. [`IAsyncEnumerable<T>` & `.NET 10` BCL `System.Linq.AsyncEnumerable`](#2-iasyncenumerablet--net-10-bcl-systemlinqasyncenumerable)
3. [`System.Reactive` (Rx.NET): Shaping, Schedulers & `ADR 0004`/`0008`](#3-systemreactive-rxnet-shaping-schedulers--adr-00040008)
4. [`Cysharp R3` (`1.3.1`): `Observable<T>`, `OnErrorResume` & `AwaitOperation`](#4-cysharp-r3-131-observablet-onerrorresume--awaitoperation)
5. [`R3` Scheduling (`TimeProvider`/`FrameProvider`), `ReactiveProperty` & `DisposableBag`](#5-r3-scheduling-timeproviderframeprovider-reactiveproperty--disposablebag)
6. [`R3` `ObservableTracker` & Concurrent `OnNext` Safety](#6-r3-observabletracker--concurrent-onnext-safety)
7. [Rx.NET -> R3 Operator & Error Migration Matrix](#7-rxnet---r3-operator--error-migration-matrix)
8. [Verification Checklist](#8-verification-checklist)

---

## 1. Choosing Between `IAsyncEnumerable`, Rx.NET, Ix.NET & R3

| Library / Type | Model | Backpressure | Native AOT | Best Fit |
| --- | --- | --- | --- | --- |
| `IAsyncEnumerable<T>` (BCL) | Pull | Native (consumer drives `MoveNextAsync`) | `[+]` Full | Streaming DB/HTTP/SSE/queue reads |
| `Ix.NET` (`System.Linq.Async`) | Pull | Native | `[+]` (with source gen) | Async LINQ on `net8.0`/`net9.0`; `Buffer(count, timeSpan)` |
| `System.Reactive` (Rx.NET) | Push | **None** (pair w/ bounded `Channel`) | `[+]` Core only (**ban `IQbservable`**) | Existing `IObservable<T>` codebases |
| `R3` (`1.3.1`) | Push | **None** (pair w/ bounded `Channel`) | `[+]` Full | New push event pipelines, UI MVVM, `TimeProvider` tests |

## 2. `IAsyncEnumerable<T>` & `.NET 10` BCL `System.Linq.AsyncEnumerable`

`.NET 10` includes `System.Linq.AsyncEnumerable` directly in the BCL:

| Capability | `.NET 10` BCL | `Ix.NET` / `System.Linq.Async` | Recommendation |
| --- | --- | --- | --- |
| `Where`, `Select`, `Take`, `ToListAsync` | `[+]` Built-in | Duplicates BCL | Use `.NET 10` BCL on `net10.0` |
| `Buffer(count, timeSpan)` | Absent | `[+]` Available | Use `Ix.NET` or `PeriodicTimer` + bounded batch |
| `net8.0` / `net9.0` async LINQ | Absent | `[+]` Available | Use `System.Linq.Async` (+ source generator for AOT) |

- When upgrading `net8.0`/`net9.0` projects to `net10.0`, remove redundant
  `System.Linq.Async` package references to avoid `CS0121` ambiguous extension
  calls (use `extern alias` only during staged migrations).
- Always annotate async iterators with `[EnumeratorCancellation] CancellationToken ct`
  and consume with `.WithCancellation(ct)`.
- Always cap batch lists by **both** item count and elapsed time.

## 3. `System.Reactive` (Rx.NET): Shaping, Schedulers & `ADR 0004`/`0008`

### Core Grammar & Encapsulation

- Grammar: `OnNext* (OnError | OnCompleted)?`.
- Keep `Subject<T>` `private readonly` and expose `IObservable<T>` via
  `.AsObservable()` so external callers cannot forge terminal signals.
- Always dispose subscriptions using `using` or `CompositeDisposable`, and pass
  an explicit `onError` callback to every `Subscribe(...)`.
- Avoid `Distinct()` on infinite streams (unbounded `HashSet<T>` OOM); prefer
  `DistinctUntilChanged()`.

### Burst Shaping Matrix

| Operator | Behavior | Memory Bounded? | Best Use |
| --- | --- | --- | --- |
| `Throttle(dueTime)` | Emits last value after quiet gap (debounce) | Yes (1 item) | Search-as-you-type |
| `Sample(interval)` | Emits latest value every tick | Yes (1 item) | Live metrics under flood |
| `Buffer(timeSpan, count, scheduler)` | Emits batch on time **or** count | **Yes (both required!)** | Batched DB/API writes |
| `Window(timeSpan, count, scheduler)` | Emits inner `IObservable<T>` | Yes (when drained) | Streaming sub-aggregations |
| `Switch()` | Cancels prior inner stream on new event | Yes | Latest-wins async calls |

Inject `IScheduler` (using `TestScheduler` in unit tests) for deterministic
time-based tests. Prefer `TaskPoolScheduler.Default` over `NewThreadScheduler`
on servers.

### `ADR 0004` (`OnError`-to-`throw`) & `ADR 0008` (`IQbservable<T>` AOT)

- **`ADR 0004`**: Awaiting an `IObservable<T>` rethrows the `Exception` passed to
  `OnError`. Never reuse a cached singleton `Exception` in `Observable.Throw` --
  every repeated `await` appends duplicate stack frames. Wrap construction in
  `Observable.Defer(() => Observable.Throw<T>(new InvalidOperationException("...")))`.
- **`ADR 0008`**: `IQbservable<T>` builds LINQ expression trees and calls
  `Expression.Compile()` at runtime (`IL2026`/`IL2060`). **Ban `IQbservable<T>`
  and `Qbservable.Provider` in Native AOT and trimmed binaries**; use direct
  `IObservable<T>` operators or `IAsyncEnumerable<T>`.

### Safe SSE / Pull Bridge

Never call `IObservable<T>.ToAsyncEnumerable()` on SSE, gRPC, or worker paths
(uses an unbounded `ConcurrentQueue<T>`). Route through a bounded `Channel<T>`
with `FullMode.DropOldest` or `DropWrite` and drop telemetry (see
`03_channels_dataflow_and_backpressure.md`).

## 4. `Cysharp R3` (`1.3.1`): `Observable<T>`, `OnErrorResume` & `AwaitOperation`

`R3` replaces `IObservable<T>`/`IObserver<T>` interfaces with abstract base
classes (`Observable<T>`, `Observer<T>`), removes `IScheduler`, and decouples
errors from termination: `(OnNext | OnErrorResume)* OnCompleted(Result)?`.

- Exceptions in upstream operators invoke `OnErrorResume(Exception)` while
  keeping the stream **alive**.
- Register `ObservableSystem.RegisterUnhandledExceptionHandler(...)` once at
  startup so unexpected callback exceptions are never silently dropped.
- Insert `.OnErrorResumeAsFailure()` before `.Catch(...)` only when classic
  Rx stop-on-first-error semantics are desired.

### `AwaitOperation` Concurrency Modes

Use `SubscribeAwait`, `SelectAwait`, or `WhereAwait` instead of `async void`
lambdas inside `Subscribe(...)`:

| `AwaitOperation` | Behavior When New Value Arrives In-Flight | Best Fit |
| --- | --- | --- |
| `Sequential` (default) | Queues values; executes one at a time | Ordered updates (watch queue growth!) |
| `Drop` | Ignores new values while busy | Cooldown / duplicate submit guard |
| `Switch` | Cancels prior `CancellationToken`, starts latest | Search-as-you-type, latest-wins queries |
| `Parallel` | Runs concurrently (unbounded unless gated) | Independent notifications |
| `SequentialParallel` | Starts concurrently, emits in order | Ordered parallel transforms |
| `ThrottleFirstLast` | Runs first, buffers latest while busy, runs next | High-frequency UI/status sync |

Set `cancelOnCompleted: true` so disposing a subscription immediately cancels
in-flight async work.

```csharp
using R3;

internal sealed class R3SearchController(
    Func<string, CancellationToken, Task<string[]>> searchAsync,
    Action<string[]> render)
{
    internal IDisposable Bind(Observable<string> queries, TimeProvider clock) =>
        queries
            .Prepend(string.Empty)
            .Debounce(TimeSpan.FromMilliseconds(250), clock)
            .DistinctUntilChanged()
            .SubscribeAwait(
                async (query, ct) =>
                {
                    if (string.IsNullOrWhiteSpace(query))
                    {
                        render([]);
                        return;
                    }
                    string[] hits = await searchAsync(query, ct).ConfigureAwait(false);
                    render(hits);
                },
                AwaitOperation.Switch,
                configureAwait: false,
                cancelOnCompleted: true);
}
```

## 5. `R3` Scheduling (`TimeProvider`/`FrameProvider`), `ReactiveProperty` & `DisposableBag`

- **Wall-clock scheduling**: inject `TimeProvider` into `Debounce`,
  `ThrottleFirst`, `ThrottleLast`, `Delay`, `Interval`, `Timer`, and `Chunk`.
  Test instantaneously using `Microsoft.Extensions.Time.Testing.FakeTimeProvider`
  (zero `Task.Delay`).
- **Frame-clock scheduling**: use `FrameProvider` (`EveryUpdate`, `DelayFrame`,
  `DebounceFrame`) in UI/game render loops.
- **Reactive state holders**:
  - `ReactiveProperty<T>`: single-threaded internal state (expose publicly as
    `ReadOnlyReactiveProperty<T>`).
  - `SynchronizedReactiveProperty<T>`: lock-protected `.Value` writes across
    multiple threads (external lock/CAS still needed for RMW transitions).
  - `BindableReactiveProperty<T>`: implements `INotifyPropertyChanged` for MVVM.
- **`DisposableBag`**: mutable `struct` for zero-heap-allocation subscription
  grouping. **Never** mark a `DisposableBag` field as `readonly` (defensive
  copies silently lose tracked disposables).

```csharp
using R3;

internal sealed class StatusViewModel : IDisposable
{
    private readonly ReactiveProperty<int> _count = new(0);
    private DisposableBag _bag;

    internal ReadOnlyReactiveProperty<int> Count => _count;
    internal BindableReactiveProperty<string> Label { get; } = new("Count: 0");

    internal StatusViewModel(Observable<Unit> ticks)
    {
        _count.AddTo(ref _bag);
        Label.AddTo(ref _bag);
        _count.Select(c => $"Count: {c}")
            .Subscribe(text => Label.Value = text)
            .AddTo(ref _bag);
        ticks.Subscribe(_ => _count.Value++)
            .AddTo(ref _bag);
    }

    public void Dispose() => _bag.Dispose();
}
```

## 6. `R3` `ObservableTracker` & Concurrent `OnNext` Safety

- **`ObservableTracker`**: enable `ObservableTracker.EnableTracking = true` (and
  `EnableStackTrace = true` only in tests/diagnostics, **not** high-throughput
  production) to assert zero leaked subscriptions between test start and end.
- **Concurrent producers**: `R3` operators do **not** lock internally. Insert
  `.Synchronize()` (or `.ObserveOnThreadPool()`) immediately after any
  `Subject<T>` or event source driven by multiple threads.

## 7. Rx.NET -> R3 Operator & Error Migration Matrix

| `System.Reactive` (Rx.NET) | `R3` (`1.3.1`) | Behavioral Note |
| --- | --- | --- |
| `IObservable<T>` / `IObserver<T>` | `Observable<T>` / `Observer<T>` | Abstract classes (not interfaces) |
| `OnError(Exception)` | `OnErrorResume(Exception)` + `OnCompleted(Result)` | Non-terminating default; add `OnErrorResumeAsFailure()` for Rx behavior |
| `Throttle(TimeSpan)` | `Debounce(TimeSpan, TimeProvider)` | Wait for quiet window (watch naming reversal!) |
| `Sample(TimeSpan)` | `ThrottleLast(TimeSpan, TimeProvider)` | Emit latest value at window end |
| `StartWith(val)` | `Prepend(val)` | Matches LINQ `Prepend` |
| `IScheduler` | `TimeProvider` / `FrameProvider` | Zero-allocation BCL clock abstractions |
| `Buffer(count)` | `Chunk(count)` | Matches `Enumerable.Chunk` |
| `CompositeDisposable` | `DisposableBag` | Mutable value type (never `readonly`) |
| `FromEventPattern` | `FromEvent` / `FromEventHandler` | Zero-reflection overloads |
| `SelectMany` for async `Task` | `SelectAwait` / `SubscribeAwait` | Explicit `AwaitOperation` concurrency control |
| `TestScheduler` | `FakeTimeProvider` | Instant virtual-time unit tests |

Note: `R3` intentionally omits `Retry` and `IQbservable<T>`; handle retries
explicitly inside async delegates with resilience policies such as `Polly`.

## 8. Verification Checklist

- [ ] On `net10.0`, redundant `System.Linq.Async` references removed in favor of BCL `System.Linq.AsyncEnumerable`.
- [ ] Zero `IObservable<T>.ToAsyncEnumerable()` bridges on SSE/API/worker paths.
- [ ] Every Rx.NET `Buffer`/`Window` specifies **both** time window and max count.
- [ ] `Observable.Throw` wrapped in `Observable.Defer` when awaited repeatedly (`ADR 0004`).
- [ ] Zero `IQbservable<T>` usage in trimmed or Native AOT binaries (`ADR 0008`).
- [ ] `R3` apps register `ObservableSystem.RegisterUnhandledExceptionHandler`, use `SubscribeAwait` (no `async void`), inject `TimeProvider`, keep `DisposableBag` non-`readonly`, and add `.Synchronize()` after multi-thread sources.
- [ ] `ObservableTracker.EnableTracking` passes with zero leaks in automated tests.
