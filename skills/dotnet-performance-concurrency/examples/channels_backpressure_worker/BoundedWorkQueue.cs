// Licensed under the MIT License. Original .NET 8-10 example skeleton.

using System.Diagnostics.Metrics;
using System.Threading.Channels;

namespace Example.Perf.ChannelsWorker;

internal sealed class BoundedWorkQueue : IDisposable
{
    private readonly Meter _meter = new("Example.Perf.ChannelsWorker", "1.0.0");
    private readonly Counter<long> _droppedCounter;
    private readonly Counter<long> _shedCounter;
    private readonly Channel<WorkItem> _channel;
    private int _disposed;

    internal BoundedWorkQueue(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        _droppedCounter = _meter.CreateCounter<long>(
            "work.queue.dropped",
            description: "Items evicted when bounded channel reaches capacity");
        _shedCounter = _meter.CreateCounter<long>(
            "work.queue.shed",
            description: "Ingress items rejected after enqueue timeout");

        var options = new BoundedChannelOptions(capacity)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = false,
            AllowSynchronousContinuations = false
        };

        _channel = Channel.CreateBounded<WorkItem>(
            options,
            itemDropped: _ => _droppedCounter.Add(1));
    }

    internal ChannelReader<WorkItem> Reader => _channel.Reader;

    internal async ValueTask<bool> TryEnqueueWithDeadlineAsync(
        WorkItem item,
        TimeSpan deadline,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(item);
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);

        if (_channel.Writer.TryWrite(item))
        {
            return true;
        }

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(deadline);

        try
        {
            await _channel.Writer.WriteAsync(item, timeoutCts.Token).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            _shedCounter.Add(1);
            return false;
        }
        catch (ChannelClosedException)
        {
            _shedCounter.Add(1);
            return false;
        }
    }

    internal void CompleteWriter(Exception? error = null) => _channel.Writer.TryComplete(error);

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _channel.Writer.TryComplete();
        _meter.Dispose();
    }
}
