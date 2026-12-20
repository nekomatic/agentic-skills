# 03. Bounded `Channels`, TPL Dataflow Meshes & Backpressure Drain

## Contents

1. [`BoundedChannelFullMode` Selection Matrix](#1-boundedchannelfullmode-selection-matrix)
2. [Bounded Channel with `itemDropped` Telemetry & Shedding](#2-bounded-channel-with-itemdropped-telemetry--shedding)
3. [Local Single-Writer Mailbox Actor (`StreamMailbox<T>`)](#3-local-single-writer-mailbox-actor-streammailboxt)
4. [Safe `IObservable<T>` -> Bounded `Channel<T>` -> `IAsyncEnumerable<T>` Bridge](#4-safe-iobservablet---bounded-channelt---iasyncenumerablet-bridge)
5. [Bounded TPL Dataflow Meshes (`Transform`, `Batch`, `Action`, `Broadcast`)](#5-bounded-tpl-dataflow-meshes-transform-batch-action-broadcast)
6. [End-to-End Backpressure & Graceful Shutdown Drain](#6-end-to-end-backpressure--graceful-shutdown-drain)
7. [Verification Checklist](#7-verification-checklist)

---

## 1. `BoundedChannelFullMode` Selection Matrix

Never use `Channel.CreateUnbounded<T>` on network-facing or bursty paths. Pick
an explicit capacity, overflow mode, and set `AllowSynchronousContinuations = false`
so slow consumers never hijack producer threads or re-enter locks.

| `BoundedChannelFullMode` | Behavior When Full | Best Fit | Risk |
| --- | --- | --- | --- |
| `Wait` (default) | Suspends `WriteAsync` until capacity frees | Durable jobs, billing, commands | Stalls upstream caller without short write deadline |
| `DropOldest` | Evicts oldest queued item, inserts new | Live dashboards, sensor gauges | Silent loss unless `itemDropped` counter wired |
| `DropNewest` | Evicts newest queued item, inserts new | Rate-capped audit streams | Confusing semantics if uninstrumented |
| `DropWrite` | Drops incoming item, returns `true` | Best-effort metrics/traces | Silent loss without `itemDropped` counter |

## 2. Bounded Channel with `itemDropped` Telemetry & Shedding

```csharp
using System.Diagnostics.Metrics;
using System.Threading.Channels;

internal sealed record TelemetryEvent(string Name, double Value, DateTimeOffset Timestamp);

internal sealed class TelemetryQueue
{
    private static readonly Meter Meter = new("App.TelemetryQueue", "1.0.0");
    private static readonly Counter<long> DroppedCounter =
        Meter.CreateCounter<long>("telemetry.queue.dropped", description: "Items evicted under backpressure");

    private readonly Channel<TelemetryEvent> _channel;

    internal TelemetryQueue(int capacity = 2048)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        var options = new BoundedChannelOptions(capacity)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = false,
            AllowSynchronousContinuations = false
        };

        _channel = Channel.CreateBounded<TelemetryEvent>(
            options,
            itemDropped: static _ => DroppedCounter.Add(1));
    }

    internal ChannelWriter<TelemetryEvent> Writer => _channel.Writer;
    internal ChannelReader<TelemetryEvent> Reader => _channel.Reader;
}
```

For critical ingress using `BoundedChannelFullMode.Wait`, pair `TryWrite` fast
path with a short linked timeout `CancellationTokenSource` (`cts.CancelAfter`)
so saturated queues shed quickly (HTTP `429` or `503`) rather than piling up
request tasks. Never emit PII or secrets inside `itemDropped` callbacks;
increment a low-cardinality counter only.

## 3. Local Single-Writer Mailbox Actor (`StreamMailbox<T>`)

gRPC `IServerStreamWriter<T>`, `ClientWebSocket`, and certain TCP/SignalR sinks
allow **only one concurrent write at a time**. A bounded `Channel<T>` with
`SingleReader = true` serializes concurrent fan-in producers without locks or
external actor frameworks.

```csharp
using System.Threading.Channels;

internal sealed class StreamMailbox<T> : IAsyncDisposable
{
    private readonly Channel<T> _channel;
    private readonly Func<T, CancellationToken, ValueTask> _writer;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _pumpTask;

    internal StreamMailbox(
        int capacity,
        Func<T, CancellationToken, ValueTask> writer,
        BoundedChannelFullMode fullMode = BoundedChannelFullMode.Wait)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        _writer = writer;
        _channel = Channel.CreateBounded<T>(new BoundedChannelOptions(capacity)
        {
            FullMode = fullMode,
            SingleReader = true,
            SingleWriter = false,
            AllowSynchronousContinuations = false
        });
        _pumpTask = Task.Run(PumpAsync);
    }

    internal ValueTask EnqueueAsync(T message, CancellationToken ct) =>
        _channel.Writer.WriteAsync(message, ct);

    internal bool TryEnqueue(T message) =>
        _channel.Writer.TryWrite(message);

    private async Task PumpAsync()
    {
        try
        {
            await foreach (T item in _channel.Reader.ReadAllAsync(_cts.Token).ConfigureAwait(false))
            {
                await _writer(item, _cts.Token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (_cts.IsCancellationRequested)
        {
            // Normal shutdown cancellation.
        }
        catch (Exception ex)
        {
            // Fail waiting producers immediately instead of deadlocking on Wait.
            _channel.Writer.TryComplete(ex);
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        _channel.Writer.TryComplete();
        try
        {
            await _pumpTask.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            await _cts.CancelAsync().ConfigureAwait(false);
            try { await _pumpTask.ConfigureAwait(false); } catch { /* surfaced by host */ }
        }
        finally
        {
            _cts.Dispose();
        }
    }
}
```

## 4. Safe `IObservable<T>` -> Bounded `Channel<T>` -> `IAsyncEnumerable<T>` Bridge

`IObservable<T>.OnNext` is synchronous and push-only; it cannot `await` backpressure.
Always bridge observables to `IAsyncEnumerable<T>` through a non-blocking
bounded channel (`DropOldest`, `DropNewest`, or `DropWrite`), never unbounded
`ToAsyncEnumerable`.

```csharp
using System.Runtime.CompilerServices;
using System.Threading.Channels;

internal static class ObservableChannelExtensions
{
    internal static async IAsyncEnumerable<T> ToBoundedAsyncEnumerable<T>(
        this IObservable<T> source,
        int capacity,
        BoundedChannelFullMode fullMode = BoundedChannelFullMode.DropOldest,
        Action<T>? onDropped = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);

        if (fullMode == BoundedChannelFullMode.Wait)
        {
            throw new ArgumentException(
                "Push-only IObservable cannot await Wait mode safely; use DropOldest/DropNewest/DropWrite.",
                nameof(fullMode));
        }

        var channel = Channel.CreateBounded<T>(
            new BoundedChannelOptions(capacity)
            {
                FullMode = fullMode,
                SingleReader = true,
                SingleWriter = false,
                AllowSynchronousContinuations = false
            },
            itemDropped: onDropped);

        using IDisposable subscription = source.Subscribe(
            onNext: item => channel.Writer.TryWrite(item),
            onError: ex => channel.Writer.TryComplete(ex),
            onCompleted: () => channel.Writer.TryComplete());

        await foreach (T item in channel.Reader.ReadAllAsync(cancellationToken).ConfigureAwait(false))
        {
            yield return item;
        }
    }
}
```

## 5. Bounded TPL Dataflow Meshes (`Transform`, `Batch`, `Action`, `Broadcast`)

In `System.Threading.Tasks.Dataflow`, the default `BoundedCapacity` is **`-1`
(unbounded)**. Enforce four invariants on every DAG:

1. Set finite `BoundedCapacity` on **every** block in the mesh, not just ingress.
2. Link stages with `new DataflowLinkOptions { PropagateCompletion = true }`.
3. Terminate filtered `LinkTo(target, predicate)` branches with a dead-letter
   sink or `DataflowBlock.NullTarget<T>()` so unmatched items never stall the
   upstream block forever.
4. Feed blocks with `await block.SendAsync(item, ct)` (checking its `bool`
   return), never fire-and-forget `block.Post(item)` when losslessness matters.
5. `BroadcastBlock<T>` retains **only the latest** value and defaults its clone
   function to identity (`x => x`). Only pass immutable records through it; use
   per-consumer bounded `Channel<T>` instances when every subscriber needs every
   event.

```csharp
using System.Threading.Tasks.Dataflow;

internal sealed record RawRecord(string Id, string Payload);
internal sealed record ParsedRecord(string Id, int Length);

internal static class BoundedDataflowMesh
{
    internal static async Task RunAsync(
        IAsyncEnumerable<RawRecord> input,
        Func<ParsedRecord[], CancellationToken, Task> persistBatchAsync,
        TimeProvider clock,
        CancellationToken ct)
    {
        var parse = new TransformBlock<RawRecord, ParsedRecord>(
            static raw => new ParsedRecord(raw.Id, raw.Payload.Length),
            new ExecutionDataflowBlockOptions
            {
                BoundedCapacity = 128,
                MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount),
                CancellationToken = ct
            });

        var batch = new BatchBlock<ParsedRecord>(
            batchSize: 50,
            new GroupingDataflowBlockOptions
            {
                BoundedCapacity = 200,
                CancellationToken = ct
            });

        var sink = new ActionBlock<ParsedRecord[]>(
            items => persistBatchAsync(items, ct),
            new ExecutionDataflowBlockOptions
            {
                BoundedCapacity = 4,
                MaxDegreeOfParallelism = 1,
                CancellationToken = ct
            });

        var linkOptions = new DataflowLinkOptions { PropagateCompletion = true };
        parse.LinkTo(batch, linkOptions, static r => r.Length > 0);
        parse.LinkTo(DataflowBlock.NullTarget<ParsedRecord>());
        batch.LinkTo(sink, linkOptions);

        using var flushTimer = new PeriodicTimer(TimeSpan.FromSeconds(2), clock);
        using var timerCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        Task flushTask = Task.Run(async () =>
        {
            while (await flushTimer.WaitForNextTickAsync(timerCts.Token).ConfigureAwait(false))
            {
                batch.TriggerBatch();
            }
        }, timerCts.Token);

        try
        {
            await foreach (RawRecord raw in input.WithCancellation(ct).ConfigureAwait(false))
            {
                if (!await parse.SendAsync(raw, ct).ConfigureAwait(false))
                {
                    throw new InvalidOperationException("Pipeline rejected item before EOF.");
                }
            }
        }
        finally
        {
            await timerCts.CancelAsync().ConfigureAwait(false);
            try { await flushTask.ConfigureAwait(false); } catch (OperationCanceledException) { }
            parse.Complete();
        }

        await sink.Completion.ConfigureAwait(false);
    }
}
```

## 6. End-to-End Backpressure & Graceful Shutdown Drain

In-process queues work only as part of a closed loop:

1. **Upstream flow control**: HTTP/2 window, gRPC credits, or broker
   `PrefetchCount` aligned with in-process channel capacity.
2. **Ingress shedding**: `TryWrite` or `WriteAsync` with a short linked timeout;
   return HTTP `429`/`503` with `Retry-After` when saturated.
3. **Worker isolation**: per-item `try/catch` inside `ExecuteAsync` so a single
   poison message never terminates the drain loop; use
   `IServiceScopeFactory.CreateAsyncScope()` for scoped dependencies.
4. **Graceful `SIGTERM` drain**: do **not** pass `stoppingToken` directly into
   `ReadAllAsync` when you want already-accepted items to finish draining. Call
   `queue.Writer.TryComplete()` first, allow draining under a dedicated
   `drainCts` tied to `HostOptions.ShutdownTimeout` (container grace period
   minus safety margin), and cancel only when the budget expires.

## 7. Verification Checklist

- [ ] Zero `Channel.CreateUnbounded<T>` on network-facing or bursty paths.
- [ ] `AllowSynchronousContinuations = false` set on every bounded channel by default.
- [ ] Lossy channels (`DropOldest`, `DropNewest`, `DropWrite`) attach `itemDropped` low-cardinality counters.
- [ ] Producers call `Writer.TryComplete(error)` inside `finally` so readers never hang indefinitely.
- [ ] Every TPL Dataflow block specifies finite `BoundedCapacity` and uses `SendAsync` + `PropagateCompletion = true`.
- [ ] Filtered Dataflow links end with `DataflowBlock.NullTarget<T>()` (or explicit dead-letter block).
- [ ] `BroadcastBlock<T>` carries strictly immutable values only.
- [ ] Hosted workers stop ingress, complete the writer, and drain within `HostOptions.ShutdownTimeout`.
