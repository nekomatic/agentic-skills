# Temporal Antipatterns: Non-Determinism, PII & Starter Auth Diffs

## Context

This catalog pairs the most frequent Temporal .NET production failures with concise bad-to-good `.NET 8/9/10` hardening diffs.

## 1. Diff: Non-Deterministic APIs Inside `[WorkflowRun]`

```csharp
// [-] BAD: Breaks replay immediately on worker restart or cache eviction!
[Workflow]
internal sealed class BrokenWorkflow
{
    [WorkflowRun]
    public async Task<string> RunAsync(string url)
    {
        var id = Guid.NewGuid();                              // Non-deterministic!
        var now = DateTime.UtcNow;                            // Non-deterministic!
        await Task.Delay(TimeSpan.FromSeconds(5));            // Blocks worker, not durable!
        using var http = new HttpClient();                    // Direct I/O in workflow!
        var body = await http.GetStringAsync(url);
        return $"{id}:{now:O}:{body.Length}";
    }
}

// [+] GOOD: Replay-safe workflow APIs + side effects isolated in [Activity]
[Workflow]
internal sealed class SafeWorkflow
{
    [WorkflowRun]
    public async Task<string> RunAsync(string url)
    {
        var id = Workflow.NewGuid();
        var now = Workflow.UtcNow;
        await Workflow.DelayAsync(TimeSpan.FromSeconds(5));
        var length = await Workflow.ExecuteActivityAsync(
            (FetchActivities act) => act.GetLengthAsync(url),
            new ActivityOptions { StartToCloseTimeout = TimeSpan.FromSeconds(15) });
        return $"{id}:{now:O}:{length}";
    }
}

internal sealed class FetchActivities(HttpClient http)
{
    [Temporalio.Activities.Activity]
    public async Task<int> GetLengthAsync(string url) =>
        (await http.GetStringAsync(url, Temporalio.Activities.ActivityExecutionContext.Current.CancellationToken)).Length;
}
```

## 2. Diff: Plaintext PII / Secrets in Workflow History

Workflow inputs, activity return values, and Signal payloads are stored verbatim in Temporal's event history database.

```csharp
// [-] BAD: Plaintext SSN, bearer token, or card number persisted in history!
public sealed record BadPaymentInput(string CardNumber, string Cvv, string ApiToken);

// [+] GOOD: Pass opaque vault/claim IDs (or encrypt with IPayloadCodec + KMS)
internal sealed record SafePaymentInput(string OrderId, string PaymentMethodTokenRef);
```

## 3. Diff: Unauthenticated Starter Endpoint & Unbounded ID Reuse

```csharp
// [-] BAD: Anonymous endpoint lets anyone launch arbitrary billable workflows
app.MapPost("/workflows/payout", async (PayoutReq req, ITemporalClient client) =>
    await client.StartWorkflowAsync("PayoutWorkflow", [req],
        new WorkflowOptions(id: Guid.NewGuid().ToString(), taskQueue: "payouts")));

// [+] GOOD: Require auth + derive deterministic idempotency workflow ID from business key
app.MapPost("/workflows/payout", async (PayoutReq req, ITemporalClient client) =>
{
    var handle = await client.StartWorkflowAsync(
        "PayoutWorkflow",
        [req],
        new WorkflowOptions(id: $"payout-{req.PayoutId}", taskQueue: "payouts"));
    return Results.Accepted($"/workflows/payout/{handle.Id}");
}).RequireAuthorization("Payouts.Start");
```

## Quick Triage Table

| Symptom | Root Cause | Fix |
| --- | --- | --- |
| `NondeterminismException` after deploy | Modified activity/timer order in-flight | Guard with `Workflow.Patched("id")` |
| `Workflow history size limit exceeded` | Infinite loop without rollover | Check `Workflow.ContinueAsNewSuggested` |
| Duplicate charge on activity retry | Non-idempotent activity side effect | Use business idempotency key per charge |
| Secrets visible in Temporal Web UI | Plaintext args passed to workflow/activity | Pass vault ref or use `IPayloadCodec` |
| Random 500s / hangs under load | `Task.Delay` or `ConfigureAwait(false)` in workflow | Use `Workflow.DelayAsync` & default scheduler |
