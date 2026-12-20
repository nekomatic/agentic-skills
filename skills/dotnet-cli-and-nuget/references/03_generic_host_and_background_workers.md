# Generic Host & Background Workers (.NET 8--10)

## Contents

- [1. `Host.CreateApplicationBuilder` & OS Service Integration](#1-hostcreateapplicationbuilder--os-service-integration)
- [2. `BackgroundService` + `PeriodicTimer` + `TimeProvider`](#2-backgroundservice--periodictimer--timeprovider)
- [3. `IHostedService` & `IHostedLifecycleService`](#3-ihostedservice--ihostedlifecycleservice)
- [4. Scoped Dependencies & Graceful Shutdown](#4-scoped-dependencies--graceful-shutdown)
- [5. Anti-Patterns & Checklist](#5-anti-patterns--checklist)

## 1. `Host.CreateApplicationBuilder` & OS Service Integration

Use `Host.CreateApplicationBuilder(args)` on `.NET 8--10` for DI, configuration,
logging, and lifetime orchestration. Attach `AddWindowsService()` and
`AddSystemd()` so the same binary runs locally or under an OS service manager.

```csharp
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.Configure<HostOptions>(options =>
{
    options.ShutdownTimeout = TimeSpan.FromSeconds(25);
});
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddWindowsService(options => options.ServiceName = "OrderWorker");
builder.Services.AddSystemd();
builder.Services.AddHostedService<HeartbeatWorker>();

using IHost host = builder.Build();
await host.RunAsync().ConfigureAwait(false);
```

## 2. `BackgroundService` + `PeriodicTimer` + `TimeProvider`

Replace `while (!ct.IsCancellationRequested) { await Task.Delay(...); }` with
`PeriodicTimer(period, timeProvider)` to eliminate timing drift and enable
deterministic unit tests with `FakeTimeProvider`. Never await
`WaitForNextTickAsync` concurrently from two tasks.

```csharp
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

internal sealed class HeartbeatWorker(
    ILogger<HeartbeatWorker> logger,
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, timeProvider);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
            {
                await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
                // Resolve scoped services inside scope.ServiceProvider here.
                logger.LogDebug("Heartbeat tick executed.");
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            logger.LogInformation("Heartbeat worker stopped cleanly.");
        }
    }
}
```

## 3. `IHostedService` & `IHostedLifecycleService`

- Use `IHostedService` when startup tasks (cache warmup, readiness flags) must
  complete before subsequent hosted services start.
- Use `IHostedLifecycleService` (`.NET 8+`) when you need fine-grained hooks:
  `StartingAsync`, `StartedAsync`, `StoppingAsync`, and `StoppedAsync`.
- Subscribe to `IHostApplicationLifetime` (`ApplicationStarted`,
  `ApplicationStopping`, `ApplicationStopped`) for non-DI resource cleanup.

## 4. Scoped Dependencies & Graceful Shutdown

- **Never** inject scoped services (`DbContext`, per-request repositories)
  directly into a singleton `BackgroundService` constructor; always inject
  `IServiceScopeFactory` and call `CreateAsyncScope()` per iteration.
- Set `HostOptions.ShutdownTimeout` >= longest graceful drain operation, and
  ensure container `terminationGracePeriodSeconds >= preStop + ShutdownTimeout + 5s`.
- Always filter `catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)`
  so normal stops never trigger false `Error` alerts.

## 5. Anti-Patterns & Checklist

- `[-]` `Task.Delay` loops causing drift and untestable wall-clock delays.
- `[-]` Captive scoped dependencies injected into `BackgroundService`.
- `[-]` Catching `OperationCanceledException` and logging it as `LogError`.
- `[-]` Calling `WaitForNextTickAsync` concurrently on one `PeriodicTimer`.
- `[+]` `internal sealed` worker classes with explicit `CancellationToken` flow.
- `[+]` Catch transient per-tick domain exceptions inside the loop so a single
  bad item does not terminate the host unexpectedly.
