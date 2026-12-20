# Durable Task Orchestrators, Entities & External Events

## Context

`microsoft/durabletask-dotnet` (`main @ 8d908b3`, MIT) uses the `[DurableTask]` Roslyn source generator to emit strongly typed client/orchestrator extension methods for `TaskOrchestrator<TInput, TOutput>`, `TaskActivity<TInput, TOutput>`, and `TaskEntity<TState>`. Upstream samples inspected: `samples/AzureFunctionsApp/ApprovalOrchestrator.cs`, `Entities/Counter.cs`, and `samples/EventsSample/`.

## 1. Human-Approval Orchestrator with Durable Timeout

Race `WaitForExternalEvent<T>` against `CreateTimer(...)` using a linked `CancellationTokenSource` so the orchestration never hangs indefinitely waiting for human input.

```csharp
using Microsoft.DurableTask;
using Microsoft.Extensions.Logging;

internal sealed record ApprovalRequest(string RequestId, string ApproverRole);
internal sealed record ApprovalDecision(bool Approved, string ActorId);

[DurableTask(nameof(ApprovalOrchestrator))]
public sealed class ApprovalOrchestrator : TaskOrchestrator<ApprovalRequest, string>
{
    public override async Task<string> RunAsync(TaskOrchestrationContext context, ApprovalRequest input)
    {
        var logger = context.CreateReplaySafeLogger<ApprovalOrchestrator>();
        logger.LogInformation("Waiting for approval on {RequestId}", input.RequestId);

        using var timeoutCts = new CancellationTokenSource();
        var deadline = context.CurrentUtcDateTime.AddHours(24);
        var timeoutTask = context.CreateTimer(deadline, timeoutCts.Token);
        var approvalTask = context.WaitForExternalEvent<ApprovalDecision>("ApprovalEvent");

        var winner = await Task.WhenAny(approvalTask, timeoutTask);
        if (winner == approvalTask)
        {
            timeoutCts.Cancel(); // Cancel unused timer so orchestration completes immediately!
            var decision = await approvalTask;
            return decision.Approved ? $"Approved:{decision.ActorId}" : $"Rejected:{decision.ActorId}";
        }

        return "TimedOut";
    }
}
```

## 2. Fan-Out / Fan-In Activity Calls

Launch independent activities concurrently into a list, await `Task.WhenAll`, and aggregate deterministically in the orchestrator.

```csharp
using Microsoft.DurableTask;

[DurableTask(nameof(ValidateItemActivity))]
public sealed class ValidateItemActivity : TaskActivity<string, bool>
{
    public override Task<bool> RunAsync(TaskActivityContext context, string itemId) =>
        Task.FromResult(!string.IsNullOrWhiteSpace(itemId));
}

[DurableTask(nameof(BatchValidationOrchestrator))]
public sealed class BatchValidationOrchestrator : TaskOrchestrator<string[], int>
{
    public override async Task<int> RunAsync(TaskOrchestrationContext context, string[] itemIds)
    {
        var tasks = new List<Task<bool>>(itemIds.Length);
        foreach (var id in itemIds)
            tasks.Add(context.CallActivityAsync<bool>(nameof(ValidateItemActivity), id));

        bool[] results = await Task.WhenAll(tasks);
        return results.Count(static ok => ok);
    }
}
```

## 3. Stateful Durable Entity (`TaskEntity<TState>`)

Durable entities serialize operations per entity ID automatically -- ideal for counters, reservations, or small per-tenant aggregates.

```csharp
using Microsoft.DurableTask.Entities;

public sealed class CounterEntity : TaskEntity<int>
{
    public void Add(int amount) => State += amount;
    public void Reset() => State = 0;
    public int Get() => State;
}
```

## Checklist

- `[+]` Cancel the losing `timeoutCts` after `Task.WhenAny(eventTask, timerTask)` completes; otherwise the orchestration stays alive until the timer fires.
- `[+]` Use `AddAllGeneratedTasks` on `builder.Services.AddDurableTaskWorker(...)` so source-generated wrappers stay in sync automatically.
- `[-]` Do not call `DateTime.UtcNow` or `Task.Delay` inside `RunAsync`; always use `context.CurrentUtcDateTime` and `context.CreateTimer`.
