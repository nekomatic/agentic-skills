# `DurableJobsMigration` and Replay-Safety Diagnostics

> **Upstream attribution**: Patterns distilled from `dotnet/orleans` (MIT, `main @ 5fed23e`): `samples/DurableJobsMigration/DurableJobsMigration/MigrationGrain.cs` and `docs/site/src/content/docs/diagnostics/snippets/durable-tasks/Orleans0200.cs`..`Orleans0225.cs`. Target frameworks capped at `.NET 8/9/10`.

## Contents

- [When to Apply](#when-to-apply)
- [1. `DurableJobsMigration` Handler with Idempotent Receipts](#1-durablejobsmigration-handler-with-idempotent-receipts)
- [2. `ORLEANS0200`-`ORLEANS0225` Durable-Task Analyzer Reference](#2-orleans0200-orleans0225-durable-task-analyzer-reference)
- [3. Replay-Safe `DurableGrain` Code Pattern](#3-replay-safe-durablegrain-code-pattern)
- [4. Bad-to-Good Hardening Diff](#4-bad-to-good-hardening-diff)
- [Checklist](#checklist)

## When to Apply

Use this reference when scheduling durable one-shot or migrated jobs via `ILocalDurableJobManager` / `IDurableJobHandler`, designing idempotent job execution across shard migrations and retries, or fixing `ORLEANS0200`-`ORLEANS0228` compiler diagnostics in `DurableGrain` classes.

## 1. `DurableJobsMigration` Handler with Idempotent Receipts

Because durable jobs retry on failure (`context.DequeueCount > 1`) and may migrate between shards, persist an external idempotent receipt keyed by `context.Job.Id` and honor `attemptCancellationToken`.

```csharp
using Azure.Storage.Blobs;
using Orleans;
using Orleans.Durable.Jobs;

public interface IMigrationJobGrain : IGrainWithStringKey
{
    Task<DurableJob> ScheduleAsync(string jobName, DateTimeOffset dueTime);
}

internal sealed class MigrationJobGrain(
    ILocalDurableJobManager jobs,
    BlobContainerClient receiptContainer)
    : Grain, IMigrationJobGrain, IDurableJobHandler
{
    public Task<DurableJob> ScheduleAsync(string jobName, DateTimeOffset dueTime) =>
        jobs.ScheduleJobAsync(
            new ScheduleJobRequest
            {
                Target = this.GetGrainId(),
                JobName = jobName,
                DueTime = dueTime
            },
            CancellationToken.None);

    public async Task ExecuteJobAsync(IJobRunContext context, CancellationToken attemptCancellationToken)
    {
        var receiptBlob = receiptContainer.GetBlobClient($"receipts/{context.Job.Id}");
        var receiptPayload = $"{context.Job.ShardId}|{context.DequeueCount}";

        // Overwriting the same receipt key keeps retries idempotent across shard migrations.
        await receiptBlob.UploadAsync(
            BinaryData.FromString(receiptPayload),
            overwrite: true,
            cancellationToken: attemptCancellationToken);
    }
}
```

## 2. `ORLEANS0200`-`ORLEANS0225` Durable-Task Analyzer Reference

| Code | Root Cause | Canonical Fix |
| --- | --- | --- |
| `ORLEANS0200` | Mutating `IDurableValue<T>` directly inside a `DurableTask` body (runs again on replay) | Wrap mutation inside `DurableTask.RunInline(...)` |
| `ORLEANS0201` | Calling `Guid.NewGuid` or `DateTimeOffset.UtcNow` inside a `DurableTask` body | Use `DurableTask.Current.UtcNow` and record generated IDs in `RunInline` |
| `ORLEANS0204` | Assigning captured local variables inside `RunInline` (skipped on replay) | Return the value from `RunInline( =>...)` instead of mutating outer locals |
| `ORLEANS0205` | Creating a `DurableTask` definition and discarding it without `await` or `ScheduleAsync` | Always `await...WithId(...)` or `ScheduleAsync` |
| `ORLEANS0210` | Using `Task.WhenAll` over `DurableTask` lambdas (causes separate sequential journal writes) | Use `DurableTask.WhenAll(...)` with one `.WithId(...)` to commit in one write |
| `ORLEANS0215` | Calling `ILogger.Log*` directly inside a `DurableTask` body (logs duplicate on replay) | Guard with replay-safe logger / `RunInline` logging pattern |
| `ORLEANS0220` | Omitting `.WithId(...)` inside conditional branches (auto-IDs shift across branches) | Supply explicit, stable `.WithId("...")` names on every child |
| `ORLEANS0225` | Polling `await job.IsCompletedAsync` in a loop inside a `DurableTask` body (`NotSupportedException`) | Simply `await job;` directly; runtime resumes when complete |

## 3. Replay-Safe `DurableGrain` Code Pattern

```csharp
using Orleans;
using Orleans.Durable.Journaling;
using Orleans.Durable.Tasks;

internal sealed class SafePaymentGrain : DurableGrain
{
    private readonly IDurableValue<int> _attemptCount;

    public SafePaymentGrain()
    {
        _attemptCount = StateManager.GetOrAddValue<int>("attempts");
    }

    public async DurableTask<string> AuthorizeAsync(string[] items)
    {
        // ORLEANS0200 + ORLEANS0201 + ORLEANS0204 fix: return deterministic recorded values from RunInline.
        var (attempt, idempotencyKey) = await DurableTask.RunInline(() =>
        {
            var next = ++_attemptCount.Value;
            return (next, $"{this.GetPrimaryKeyString()}-{next}");
        }).WithId("init-attempt");

        // ORLEANS0210 fix: single batched journal commit via DurableTask.WhenAll.
        var checks = await DurableTask.WhenAll(
            items.Select(item => CheckItemAsync(item)))
            .WithId("checks");

        return checks.All(ok => ok) ? $"ok:{idempotencyKey}:{attempt}" : $"denied:{idempotencyKey}";
    }

    private static DurableTask<bool> CheckItemAsync(string item) =>
        DurableTask.FromResult(!string.IsNullOrWhiteSpace(item));
}
```

## 4. Bad-to-Good Hardening Diff

```csharp
// BAD: Triggers ORLEANS0201, ORLEANS0210, and ORLEANS0225 simultaneously.
var key = Guid.NewGuid().ToString("N"); // Changes on replay!
var results = await Task.WhenAll(items.Select(async i => await CheckItemAsync(i).WithId($"c-{i}")));
var handle = await ExportAsync().WithId("export").ScheduleAsync();
while (!await handle.IsCompletedAsync()) { await DurableTask.Delay(TimeSpan.FromMinutes(1)).WithId("wait"); }

// GOOD: Recorded key via RunInline, DurableTask.WhenAll, direct await on scheduled handle.
var keyGood = await DurableTask.RunInline(() => Guid.NewGuid().ToString("N")).WithId("key");
var resultsGood = await DurableTask.WhenAll(items.Select(CheckItemAsync)).WithId("checks");
var exported = await ExportAsync().WithId("export").ScheduleAsync();
await exported;
```

## Checklist

- [ ] `IDurableJobHandler.ExecuteJobAsync` is idempotent across retries (`DequeueCount > 1`) and shard migrations.
- [ ] `attemptCancellationToken` is forwarded to every outbound SDK/HTTP/storage call inside job handlers.
- [ ] Zero `#pragma warning disable ORLEANS02xx` suppressions in production `DurableGrain` code.
- [ ] Every fan-out uses `DurableTask.WhenAll` (not `Task.WhenAll`) and every conditional child carries an explicit `.WithId(...)`.
