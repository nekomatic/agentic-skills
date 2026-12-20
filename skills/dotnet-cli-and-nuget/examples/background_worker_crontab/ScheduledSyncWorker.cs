using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NCrontab;

namespace Example.CronWorker;

internal sealed class ScheduledSyncWorker(
    ILogger<ScheduledSyncWorker> logger,
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider) : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(15);
    private readonly CrontabSchedule _schedule = CrontabSchedule.Parse("*/5 * * * *");

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        DateTime nextRunUtc = _schedule.GetNextOccurrence(timeProvider.GetUtcNow().UtcDateTime);
        using var timer = new PeriodicTimer(PollInterval, timeProvider);

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
            {
                DateTime nowUtc = timeProvider.GetUtcNow().UtcDateTime;
                if (nowUtc < nextRunUtc)
                {
                    continue;
                }

                try
                {
                    await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
                    await RunCycleAsync(scope.ServiceProvider, stoppingToken).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Scheduled sync cycle failed.");
                }
                finally
                {
                    nextRunUtc = _schedule.GetNextOccurrence(timeProvider.GetUtcNow().UtcDateTime);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            logger.LogInformation("Scheduled sync worker drained cleanly.");
        }
    }

    private static Task RunCycleAsync(IServiceProvider scopedProvider, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        _ = scopedProvider;
        return Task.CompletedTask;
    }
}
