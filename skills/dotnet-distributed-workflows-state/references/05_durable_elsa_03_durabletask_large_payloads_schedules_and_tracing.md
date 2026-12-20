# Durable Task Large Payloads, Schedules & Replay-Safe Logging

## Context

`microsoft/durabletask-dotnet` (`main @ 8d908b3`, MIT) ships production-grade operational patterns demonstrated in `samples/LargePayloadConsoleApp/Program.cs`, `samples/ScheduleWebApp/`, `samples/DistributedTracingSample/`, and `samples/ReplaySafeLoggerFactorySample/Program.cs`.

## 1. Large Payload Externalization (Azure Blob Store)

Register the externalized payload store **once** on `IServiceCollection` with explicit `ThresholdBytes` and `MaxPayloadBytes`, then opt both client and worker into `UseExternalizedPayloads`. Oversized payloads above `MaxPayloadBytes` fail fast with `PayloadStorageException` instead of entering infinite retry loops.

```csharp
using Microsoft.DurableTask.Client;
using Microsoft.DurableTask.Client.AzureManaged;
using Microsoft.DurableTask.Worker;
using Microsoft.DurableTask.Worker.AzureManaged;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

internal static class LargePayloadSetup
{
    public static void Configure(HostApplicationBuilder builder)
    {
        var schedulerConn = builder.Configuration["DURABLE_TASK_SCHEDULER_CONNECTION_STRING"]
            ?? throw new InvalidOperationException("Missing DURABLE_TASK_SCHEDULER_CONNECTION_STRING.");
        var blobConn = builder.Configuration["DURABLETASK_STORAGE"]
            ?? throw new InvalidOperationException("Missing DURABLETASK_STORAGE.");

        builder.Services.AddExternalizedPayloadStore(opts =>
        {
            opts.ThresholdBytes = 64 * 1024;           // Externalize payloads >= 64 KB
            opts.MaxPayloadBytes = 15 * 1024 * 1024;   // Reject > 15 MB immediately
            opts.ConnectionString = blobConn;
            opts.ContainerName = "durable-payloads";
        });

        builder.Services.AddDurableTaskClient(cb =>
        {
            cb.UseDurableTaskScheduler(schedulerConn);
            cb.UseExternalizedPayloads();
        });

        builder.Services.AddDurableTaskWorker(wb =>
        {
            wb.AddTasks(tasks => tasks.AddAllGeneratedTasks());
            wb.UseDurableTaskScheduler(schedulerConn);
            wb.UseExternalizedPayloads();
        });
    }
}
```

> **Security Note**: In production Azure deployments, prefer Managed Identity / `DefaultAzureCredential` over storage account keys or `UseDevelopmentStorage=true` (Azurite emulator only).

## 2. Wrapper Context Delegating `ReplaySafeLoggerFactory`

When wrapping `TaskOrchestrationContext` for helper methods or cross-cutting instrumentation, always delegate `LoggerFactory` to `inner.ReplaySafeLoggerFactory` (`samples/ReplaySafeLoggerFactorySample/Program.cs`). Otherwise helper logs duplicate on every replay pass.

```csharp
using Microsoft.DurableTask;
using Microsoft.Extensions.Logging;

internal sealed class GuardedOrchestrationHelper(TaskOrchestrationContext inner)
{
    private readonly ILogger _logger = inner.ReplaySafeLoggerFactory.CreateLogger<GuardedOrchestrationHelper>();

    public Task<TResult> CallWithAuditAsync<TResult>(string activityName, object? input)
    {
        _logger.LogInformation("Scheduling activity {ActivityName}", activityName);
        return inner.CallActivityAsync<TResult>(activityName, input);
    }
}
```

## 3. Distributed Tracing & Scheduled Orchestrations (`ScheduleWebApp`)

- Export `Microsoft.DurableTask` `ActivitySource` spans in OpenTelemetry so client -> orchestration -> activity traces stay correlated (`samples/DistributedTracingSample/`).
- Use Durable Task Scheduler managed schedules (`samples/ScheduleWebApp/`) for recurring cron/interval triggers instead of `while (true) { CreateTimer(...); }` when external pause/resume/inspect APIs are needed.

## Checklist

- `[+]` Configure `AddExternalizedPayloadStore` **once** and call `UseExternalizedPayloads` on **both** client and worker.
- `[+]` Set a realistic `MaxPayloadBytes` ceiling to protect blob storage bills and prevent runaway retries.
- `[+]` Always use `inner.ReplaySafeLoggerFactory` when logging inside orchestrator helper classes.
- `[-]` Do not leave Azurite `UseDevelopmentStorage=true` fallbacks active in Production configuration.
