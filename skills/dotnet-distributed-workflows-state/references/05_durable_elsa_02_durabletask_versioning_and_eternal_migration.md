# Durable Task Versioning & Eternal Orchestration Migration

## Context

`microsoft/durabletask-dotnet` (`main @ 8d908b3`, MIT) supports three complementary versioning patterns inspected in `samples/ActivityVersioningSample/Program.cs`, `samples/WorkerVersioningSample/Program.cs`, and `samples/EternalOrchestrationVersionMigrationSample/Program.cs`:
1. **Per-orchestrator / per-activity versioning** via `[DurableTask("Name", Version = "1")]`.
2. **Worker-level strict versioning** via `UseVersioning(...)` + client `UseDefaultVersion(...)`.
3. **Eternal orchestration migration** via `ContinueAsNewOptions.NewVersion`.

## 1. Per-Orchestrator & Per-Activity Versioning

Multiple versions of the same logical task coexist in one worker process. Plain `CallActivityAsync("ShippingQuote",...)` inherits the orchestration's version automatically, while generated helpers like `CallShippingQuoteV1Async(...)` explicitly pin a version.

```csharp
using Microsoft.DurableTask;

[DurableTask("CheckoutWorkflow", Version = "1")]
public sealed class CheckoutWorkflowV1 : TaskOrchestrator<int, string>
{
    public override async Task<string> RunAsync(TaskOrchestrationContext context, int count)
    {
        var quote = await context.CallActivityAsync<string>("ShippingQuote", count);
        return $"v1->{quote}";
    }
}

[DurableTask("CheckoutWorkflow", Version = "2")]
public sealed class CheckoutWorkflowV2 : TaskOrchestrator<int, string>
{
    public override async Task<string> RunAsync(TaskOrchestrationContext context, int count)
    {
        var quote = await context.CallActivityAsync<string>("ShippingQuote", count);
        return $"v2->{quote}";
    }
}

[DurableTask("ShippingQuote", Version = "1")]
public sealed class ShippingQuoteV1 : TaskActivity<int, string>
{
    public override Task<string> RunAsync(TaskActivityContext context, int count) =>
        Task.FromResult($"flat:${10}");
}

[DurableTask("ShippingQuote", Version = "2")]
public sealed class ShippingQuoteV2 : TaskActivity<int, string>
{
    public override Task<string> RunAsync(TaskActivityContext context, int count) =>
        Task.FromResult($"tiered:${count * 2}");
}
```

## 2. Worker-Level Strict Deployment Versioning

Pin each deployed worker revision to one version string so old workers finish draining v1 instances while new workers handle v2 instances safely (`samples/WorkerVersioningSample/Program.cs`).

```csharp
using Microsoft.DurableTask.Client;
using Microsoft.DurableTask.Client.AzureManaged;
using Microsoft.DurableTask.Worker;
using Microsoft.DurableTask.Worker.AzureManaged;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

internal static class WorkerVersioningSetup
{
    public static void Configure(HostApplicationBuilder builder, string connectionString, string workerVersion)
    {
        builder.Services.AddDurableTaskWorker(wb =>
        {
            wb.AddTasks(tasks => tasks.AddAllGeneratedTasks());
            wb.UseVersioning(new DurableTaskWorkerOptions.VersioningOptions
            {
                Version = workerVersion,
                DefaultVersion = workerVersion,
                MatchStrategy = DurableTaskWorkerOptions.VersionMatchStrategy.Strict,
                FailureStrategy = DurableTaskWorkerOptions.VersionFailureStrategy.Reject
            });
            wb.UseDurableTaskScheduler(connectionString);
        });

        builder.Services.AddDurableTaskClient(cb =>
        {
            cb.UseDurableTaskScheduler(connectionString);
            cb.UseDefaultVersion(workerVersion);
        });
    }
}
```

## 3. Eternal Orchestration Migration (`ContinueAsNewOptions.NewVersion`)

The safest moment to upgrade an eternal orchestration is at `ContinueAsNew`, when the old event history resets completely (`samples/EternalOrchestrationVersionMigrationSample/Program.cs`).

```csharp
using Microsoft.DurableTask;

internal sealed record MigrationInput(int Cursor);

[DurableTask("EternalPoller", Version = "1")]
public sealed class EternalPollerV1 : TaskOrchestrator<MigrationInput, string>
{
    public override Task<string> RunAsync(TaskOrchestrationContext context, MigrationInput input)
    {
        // Reset history AND hand off to version "2" atomically:
        context.ContinueAsNew(
            newInput: input,
            preserveUnprocessedEvents: true,
            newVersion: "2");
        return Task.FromResult("migrating");
    }
}
```

> **Note**: Verify the exact `ContinueAsNew` / `ContinueAsNewOptions` overload matching your pinned `Microsoft.DurableTask.Abstractions` package version.

## Checklist

- `[+]` Prefer `MatchStrategy = Strict` + `FailureStrategy = Reject` during blue/green rolling worker deployments.
- `[+]` Always pass `preserveUnprocessedEvents: true` when migrating eternal orchestrators receiving external events.
- `[-]` Never mutate in-place orchestration logic of an existing `Version` tag while older instances remain active.
