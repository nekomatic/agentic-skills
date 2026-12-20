# Deterministic Replay, Patching & ContinueAsNew

## Context

Temporal reconstructs workflow state by **replaying** event history from the beginning after worker restarts or cache evictions. Any non-deterministic call (`DateTime.UtcNow`, `Guid.NewGuid`, `Random.Shared`, unordered dictionary iteration, or changing activity call order without patching) triggers a non-determinism error and halts workflow progress.

## 1. Replay-Safe Primitives Inside `[WorkflowRun]`

| Forbidden Call | Replay-Safe Temporal Replacement |
| --- | --- |
| `DateTime.UtcNow` / `DateTimeOffset.UtcNow` | `Workflow.UtcNow` |
| `Guid.NewGuid` | `Workflow.NewGuid` |
| `Random.Shared` / `new Random` | `Workflow.Random` |
| `Task.Delay(...)` | `Workflow.DelayAsync(...)` |
| `ILogger` injected directly | `Workflow.Logger` (suppressed on replay) |
| `Task.Run(...)` / `ConfigureAwait(false)` | Default workflow task scheduler (`Workflow.RunTaskAsync`) |

```csharp
using Microsoft.Extensions.Logging;
using Temporalio.Workflows;

[Workflow]
internal sealed class DeterministicInvoiceWorkflow
{
    [WorkflowRun]
    public async Task<string> RunAsync(string tenantId)
    {
        var invoiceId = Workflow.NewGuid();
        var issuedAt = Workflow.UtcNow;
        var jitterMs = Workflow.Random.Next(100, 500);

        Workflow.Logger.LogInformation(
            "Issuing invoice {InvoiceId} for tenant {TenantId} at {IssuedAt:O}",
            invoiceId, tenantId, issuedAt);

        await Workflow.DelayAsync(TimeSpan.FromMilliseconds(jitterMs));
        return $"{invoiceId}:{issuedAt:yyyyMMdd}";
    }
}
```

## 2. Safe In-Flight Versioning with `Workflow.Patched`

Never reorder, insert, or remove activity/timer calls in an already-deployed workflow without guarding the new branch using `Workflow.Patched("id")`. Once all old runs finish, switch to `Workflow.DeprecatePatch("id")`, and in a subsequent deploy remove the old branch entirely.

```csharp
using Temporalio.Workflows;

[Workflow]
internal sealed class BillingCycleWorkflow
{
    [WorkflowRun]
    public async Task<string> RunAsync(string accountId)
    {
        if (Workflow.Patched("add-tax-calculation-v2"))
        {
            await Workflow.ExecuteActivityAsync(
                (BillingActivities act) => act.CalculateTaxAsync(accountId),
                new ActivityOptions { StartToCloseTimeout = TimeSpan.FromSeconds(20) });
        }

        return await Workflow.ExecuteActivityAsync(
            (BillingActivities act) => act.SendInvoiceAsync(accountId),
            new ActivityOptions { StartToCloseTimeout = TimeSpan.FromSeconds(30) });
    }
}

internal sealed class BillingActivities
{
    [Temporalio.Activities.Activity]
    public Task CalculateTaxAsync(string accountId) => Task.CompletedTask;

    [Temporalio.Activities.Activity]
    public Task<string> SendInvoiceAsync(string accountId) => Task.FromResult($"sent:{accountId}");
}
```

## 3. Bounded History with `ContinueAsNewAsync`

Long-running polling or subscription workflows accumulate events continuously. Roll over to a fresh run before history grows large (`Workflow.ContinueAsNewSuggested` is built into the SDK!).

```csharp
using Temporalio.Workflows;

internal sealed record PollerState(string Cursor, int IterationsSinceRollover);

[Workflow]
internal sealed class CursorPollerWorkflow
{
    [WorkflowRun]
    public async Task RunAsync(PollerState state)
    {
        var cursor = state.Cursor;
        var count = state.IterationsSinceRollover;

        while (!Workflow.ContinueAsNewSuggested && count < 500)
        {
            await Workflow.DelayAsync(TimeSpan.FromMinutes(1));
            cursor = $"cursor-{count + 1}";
            count++;
        }

        // Wait for all pending Signal/Update handlers to finish before rolling over:
        await Workflow.WaitConditionAsync(() => Workflow.AllHandlersFinished);
        throw Workflow.CreateContinueAsNewException(
            (CursorPollerWorkflow wf) => wf.RunAsync(new PollerState(cursor, 0)));
    }
}
```

## Checklist

- `[+]` Check `Workflow.ContinueAsNewSuggested` in loops and drain `Workflow.AllHandlersFinished` before throwing `CreateContinueAsNewException`.
- `[+]` Test old JSON event histories against new workflow code using `WorkflowReplayer` in CI before shipping changes.
- `[-]` Never pass `ConfigureAwait(false)` inside workflow code -- continuations must stay on Temporal's deterministic `TaskScheduler`.
