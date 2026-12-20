# Schedulers: `NCrontab`, `Quartz.NET` v4 & Licensing Matrix (.NET 8--10)

## Contents

- [1. `NCrontab` UTC Parsing & Validation](#1-ncrontab-utc-parsing--validation)
- [2. `Quartz.NET` v4 Hosting & Stateful Job Safety](#2-quartznet-v4-hosting--stateful-job-safety)
- [3. `Quartz.Analyzers` & Testing](#3-quartzanalyzers--testing)
- [4. Factual Scheduler Licensing Matrix](#4-factual-scheduler-licensing-matrix)
- [5. When to Graduate to Durable Workflows](#5-when-to-graduate-to-durable-workflows)

## 1. `NCrontab` UTC Parsing & Validation

`NCrontab` is a lightweight, zero-dependency cron expression parser supporting
standard 5-field (`minute hour dom month dow`) and optional 6-field
(`IncludingSeconds = true`) expressions. Always evaluate in **UTC** to prevent
DST skipped/doubled fires, parse once and reuse `CrontabSchedule`, and validate
expressions at startup or config save time.

```csharp
using NCrontab;

internal static class CronScheduleValidator
{
    internal static bool TryParseUtc(
        string expression,
        bool includeSeconds,
        out CrontabSchedule? schedule,
        out string error)
    {
        try
        {
            var options = new CrontabSchedule.ParseOptions
            {
                IncludingSeconds = includeSeconds
            };
            schedule = CrontabSchedule.Parse(expression, options);
            DateTime next = schedule.GetNextOccurrence(DateTime.UtcNow);
            if (next == default)
            {
                schedule = null;
                error = "Cron expression produces no future occurrence.";
                return false;
            }

            error = string.Empty;
            return true;
        }
        catch (CrontabException ex)
        {
            schedule = null;
            error = ex.Message;
            return false;
        }
    }
}
```

## 2. `Quartz.NET` v4 Hosting & Stateful Job Safety

`Quartz.NET` v4 (`Apache-2.0`) provides clustered, persistent job scheduling
with modern `.NET 8--10` DI integration and `System.Threading.Lock` support.

- Set `WaitForJobsToComplete = true` on `QuartzHostedServiceOptions` and align
  it with `HostOptions.ShutdownTimeout`.
- **Always** pair `[PersistJobDataAfterExecution]` with
  `[DisallowConcurrentExecution]` so overlapping fires never corrupt
  `JobDataMap`.
- Default concrete job classes to `internal sealed`.

```csharp
using Quartz;

[DisallowConcurrentExecution]
[PersistJobDataAfterExecution]
internal sealed class IncrementalSyncJob : IJob
{
    public Task Execute(IJobExecutionContext context)
    {
        CancellationToken ct = context.CancellationToken;
        ct.ThrowIfCancellationRequested();
        long cursor = context.MergedJobDataMap.GetLong("cursor");
        context.JobDetail.JobDataMap.Put("cursor", cursor + 1);
        return Task.CompletedTask;
    }
}
```

## 3. `Quartz.Analyzers` & Testing

- Enable `Quartz.Analyzers` to catch invalid cron literals and dropped
  `CancellationToken` arguments at compile time (`CronLiteralAnalyzer`,
  `CancellationTokenAnalyzer`).
- Unit-test cron scheduling across month-end, leap-year, year-end, and DST
  boundaries using `FakeTimeProvider` or injected clocks.

## 4. Factual Scheduler Licensing Matrix

Verify licensing obligations with legal before adding scheduler packages:

| Library | License | Commercial / Copyleft Notes |
| --- | --- | --- |
| `PeriodicTimer` + `NCrontab` | MIT / BCL | Permissive; single-node in-process only |
| `Quartz.NET` v4 | Apache-2.0 | Permissive; supports persistent clustering |
| `Hangfire` | LGPL-3.0 / Pro | Copyleft core obligations; Pro add-ons require commercial license |
| `TickerQ` | Commercial (`5.x+`) | Commercial EULA terms above community limits |

## 5. When to Graduate to Durable Workflows

Do **not** force multi-day sagas, human approvals, or compensating transactions
into in-process `PeriodicTimer` loops or bare cron tables. Graduate to a
dedicated durable workflow engine (`Temporal`, `DurableTask`, or `Elsa`) when
execution state must survive restarts, deployments, and multi-day waits.
