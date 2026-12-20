// Licensed under the MIT License. Original .NET 8-10 example skeleton.

using System.Threading.Channels;

namespace Example.Perf.ChannelsWorker;

internal sealed class BatchWorkerService : IAsyncDisposable
{
    private readonly BoundedWorkQueue _queue;
    private readonly TimeProvider _timeProvider;
    private readonly Func<IReadOnlyList<WorkItem>, CancellationToken, Task> _flushBatchAsync;
    private readonly int _maxBatchSize;
    private readonly TimeSpan _flushInterval;
    private readonly CancellationTokenSource _drainCts = new();
    private Task? _runTask;
    private int _stopped;

    internal BatchWorkerService(
        BoundedWorkQueue queue,
        TimeProvider timeProvider,
        Func<IReadOnlyList<WorkItem>, CancellationToken, Task> flushBatchAsync,
        int maxBatchSize,
        TimeSpan flushInterval)
    {
        ArgumentNullException.ThrowIfNull(queue);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(flushBatchAsync);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxBatchSize);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(flushInterval, TimeSpan.Zero);

        _queue = queue;
        _timeProvider = timeProvider;
        _flushBatchAsync = flushBatchAsync;
        _maxBatchSize = maxBatchSize;
        _flushInterval = flushInterval;
    }

    internal void Start()
    {
        if (_runTask is not null)
        {
            throw new InvalidOperationException("Worker is already running.");
        }

        _runTask = Task.Run(() => ConsumeLoopAsync(_drainCts.Token));
    }

    internal async Task StopAndDrainAsync(TimeSpan drainBudget, CancellationToken ct)
    {
        if (Interlocked.Exchange(ref _stopped, 1) != 0)
        {
            return;
        }

        _queue.CompleteWriter();
        Task? pending = _runTask;
        if (pending is null)
        {
            return;
        }

        using var budgetCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        budgetCts.CancelAfter(drainBudget);
        try
        {
            await pending.WaitAsync(budgetCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            await _drainCts.CancelAsync().ConfigureAwait(false);
            try { await pending.ConfigureAwait(false); } catch (OperationCanceledException) { }
        }
    }

    private async Task ConsumeLoopAsync(CancellationToken ct)
    {
        var batch = new List<WorkItem>(_maxBatchSize);
        using var timer = new PeriodicTimer(_flushInterval, _timeProvider);
        ChannelReader<WorkItem> reader = _queue.Reader;

        Task<bool> readWaitTask = reader.WaitToReadAsync(ct).AsTask();
        Task<bool> tickWaitTask = timer.WaitForNextTickAsync(ct).AsTask();

        try
        {
            while (true)
            {
                Task completed = await Task.WhenAny(readWaitTask, tickWaitTask).ConfigureAwait(false);

                if (completed == readWaitTask)
                {
                    if (!await readWaitTask.ConfigureAwait(false))
                    {
                        break;
                    }

                    while (batch.Count < _maxBatchSize && reader.TryRead(out WorkItem? item))
                    {
                        batch.Add(item);
                    }

                    if (batch.Count >= _maxBatchSize)
                    {
                        await FlushSafeAsync(batch, ct).ConfigureAwait(false);
                    }

                    readWaitTask = reader.WaitToReadAsync(ct).AsTask();
                }
                else
                {
                    _ = await tickWaitTask.ConfigureAwait(false);
                    if (batch.Count > 0)
                    {
                        await FlushSafeAsync(batch, ct).ConfigureAwait(false);
                    }

                    tickWaitTask = timer.WaitForNextTickAsync(ct).AsTask();
                }
            }

            if (batch.Count > 0)
            {
                await FlushSafeAsync(batch, ct).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Normal graceful drain cutoff.
        }
    }

    private async Task FlushSafeAsync(List<WorkItem> batch, CancellationToken ct)
    {
        try
        {
            await _flushBatchAsync(batch, ct).ConfigureAwait(false);
        }
        finally
        {
            batch.Clear();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await StopAndDrainAsync(TimeSpan.FromSeconds(5), CancellationToken.None).ConfigureAwait(false);
        _drainCts.Dispose();
    }
}
