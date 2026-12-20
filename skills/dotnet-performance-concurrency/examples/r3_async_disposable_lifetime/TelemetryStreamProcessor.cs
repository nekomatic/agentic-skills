// Licensed under the MIT License. Original .NET 8-10 example skeleton.

using System.Diagnostics.Metrics;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using R3;

namespace Example.Perf.R3Lifetimes;

internal sealed class TelemetryStreamProcessor : IAsyncDisposable, IDisposable
{
    private readonly Meter _meter = new("Example.Perf.R3Lifetimes", "1.0.0");
    private readonly Counter<long> _droppedSnapshots;
    private readonly TimeProvider _timeProvider;
    private readonly UnmanagedBufferHandle _scratchHandle;
    private readonly Subject<StreamSnapshot> _incoming = new();
    private readonly Channel<StreamSnapshot> _outbound;
    // Non-readonly mutable struct field so AddTo(ref _bag) tracks disposables in place.
    private DisposableBag _subscriptions;
    private int _disposed;

    internal TelemetryStreamProcessor(
        TimeProvider timeProvider,
        int channelCapacity,
        int nativeScratchBytes,
        Func<StreamSnapshot, CancellationToken, ValueTask> persistLatestAsync)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(channelCapacity);
        ArgumentNullException.ThrowIfNull(persistLatestAsync);

        _droppedSnapshots = _meter.CreateCounter<long>(
            "telemetry.snapshots.dropped",
            description: "Snapshots evicted due to slow downstream reader");
        _timeProvider = timeProvider;
        _scratchHandle = new UnmanagedBufferHandle(nativeScratchBytes);
        _outbound = Channel.CreateBounded<StreamSnapshot>(
            new BoundedChannelOptions(channelCapacity)
            {
                FullMode = BoundedChannelFullMode.DropOldest,
                SingleReader = true,
                SingleWriter = false,
                AllowSynchronousContinuations = false
            },
            itemDropped: _ => _droppedSnapshots.Add(1));

        _incoming
            .Synchronize()
            .Debounce(TimeSpan.FromMilliseconds(200), _timeProvider)
            .SubscribeAwait(
                async (snapshot, ct) =>
                {
                    _scratchHandle.WithNativeLease(static (_, _) => { });
                    await persistLatestAsync(snapshot, ct).ConfigureAwait(false);
                    _outbound.Writer.TryWrite(snapshot);
                },
                AwaitOperation.Switch,
                configureAwait: false,
                cancelOnCompleted: true)
            .AddTo(ref _subscriptions);

        _incoming.AddTo(ref _subscriptions);
    }

    internal void Publish(long sequence, string key, double value)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        _incoming.OnNext(new StreamSnapshot
        {
            Sequence = sequence,
            Key = key,
            Value = value,
            CapturedUtc = _timeProvider.GetUtcNow()
        });
    }

    internal async IAsyncEnumerable<StreamSnapshot> ReadSnapshotsAsync(
        [EnumeratorCancellation] CancellationToken ct)
    {
        await foreach (StreamSnapshot item in _outbound.Reader.ReadAllAsync(ct).ConfigureAwait(false))
        {
            yield return item;
        }
    }

    public ValueTask DisposeAsync()
    {
        DisposeCore();
        return ValueTask.CompletedTask;
    }

    public void Dispose() => DisposeCore();

    private void DisposeCore()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _incoming.OnCompleted();
        _subscriptions.Dispose();
        _outbound.Writer.TryComplete();
        _scratchHandle.Dispose();
        _meter.Dispose();
    }
}
