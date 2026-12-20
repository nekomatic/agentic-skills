# Timeouts, Thread Theft, and `ServerMaintenanceEvent`

> **Upstream attribution**: Patterns distilled from `StackExchange/StackExchange.Redis` (MIT, `main @ 4afd664`): `docs/Timeouts.md`, `docs/AsyncTimeouts.md`, `docs/ThreadTheft.md`, `docs/ServerMaintenanceEvent.md`.

## Contents

- [When to Apply](#when-to-apply)
- [1. Async Timeouts and `CancellationToken` Semantics](#1-async-timeouts-and-cancellationtoken-semantics)
- [2. `ThreadTheft` Protection and .NET 8/9/10 Diagnosis](#2-threadtheft-protection-and-net-8910-diagnosis)
- [3. Hitless Upgrades via `ServerMaintenanceEvent`](#3-hitless-upgrades-via-servermaintenanceevent)
- [4. Bad-to-Good Hardening Diff](#4-bad-to-good-hardening-diff)
- [Checklist](#checklist)

## When to Apply

Use this reference when diagnosing Redis timeout exceptions, setting per-call async deadlines with `CancellationToken`, deciding whether `preventthreadtheft` applies to your runtime, or wiring RESP3 maintenance notifications (`MIGRATING`, `FAILING_OVER`, `MOVING`) for zero-drop failovers.

## 1. Async Timeouts and `CancellationToken` Semantics

Grouped APIs (`db.Strings`, `db.Hashes`, `db.Streams`, `db.Scripts`) accept a `CancellationToken` as their final parameter. Critical rule from `docs/AsyncTimeouts.md`:
- If cancelled **before** write, the command is dropped and never sent.
- If cancelled **after** write, the server **still executes** the command; treat a cancelled write identically to an unknown timeout outcome (design writes idempotently!).
- On a **batch**, an unsent cancelled command is skipped while siblings proceed; on a **transaction**, cancelling any queued command before send aborts the entire `EXEC` (`ExecuteAsync` returns `false`).

```csharp
using StackExchange.Redis;

internal sealed class TimeoutAwareCache(IConnectionMultiplexer muxer)
{
    public async Task<RedisValue?> TryGetWithDeadlineAsync(
        RedisKey key,
        TimeSpan deadline,
        CancellationToken callerCt)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(callerCt);
        cts.CancelAfter(deadline);

        try
        {
            var value = await muxer.GetDatabase().Strings.GetAsync(key, ct: cts.Token);
            return value.IsNull ? null : value;
        }
        catch (OperationCanceledException) when (!callerCt.IsCancellationRequested)
        {
            // Deadline elapsed; caller remains active.
            return null;
        }
    }
}
```

## 2. `ThreadTheft` Protection and .NET 8/9/10 Diagnosis

`ConnectionMultiplexer.SetFeatureFlag("preventthreadtheft", true)` (or `SEREDIS_PREVENTTHREADTHEFT=1`) targets classic ASP.NET / UI `SynchronizationContext` implementations whose `Post` executes continuations synchronously on the reader loop (`rs: CompletePendingMessage`).

On **modern `.NET 8 / 9 / 10` server apps**, there is no `SynchronizationContext`; timeouts with data already sitting in the socket are almost always **Sync-over-Async thread-pool starvation** (`SER307`/`SER308`), NOT thread theft.

```csharp
using StackExchange.Redis;

internal static class RuntimeSafetyBootstrap
{
    public static void ConfigureLegacySyncContextOnly()
    {
        // Only helpful when hosting on classic ASP.NET or custom synchronous SynchronizationContext.
        if (SynchronizationContext.Current is not null)
        {
            ConnectionMultiplexer.SetFeatureFlag("preventthreadtheft", true);
        }
    }
}
```

## 3. Hitless Upgrades via `ServerMaintenanceEvent`

Redis Enterprise, Redis Cloud, and Azure Managed Redis emit RESP3 push frames (`MIGRATING`, `FAILING_OVER`, `SMIGRATING`, `MOVING`) ahead of shard moves and endpoint replacements. When connecting through a private DNS alias, CNAME, proxy, or self-managed Enterprise cluster, auto-detection cannot match the hostname -- opt in explicitly.

```csharp
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

public static class MaintenanceAwareRedisFactory
{
    public static async Task<ConnectionMultiplexer> ConnectAsync(
        string privateEndpoint,
        string user,
        string password,
        ILogger logger,
        CancellationToken ct = default)
    {
        var options = new ConfigurationOptions
        {
            EndPoints = { privateEndpoint },
            User = user,
            Password = password,
            Ssl = true,
            Protocol = RedisProtocol.Resp3, // Hard requirement for push maintenance frames.
            MaintenanceNotifications = MaintenanceNotificationMode.Auto
        };

        var muxer = await ConnectionMultiplexer.ConnectAsync(options);
        muxer.ServerMaintenanceEvent += (_, args) =>
        {
            logger.LogInformation(
                "Redis maintenance event: {Type} starting in {StartIn}, duration {Duration}",
                args.NotificationType,
                args.StartTime,
                args.Duration);
        };

        return muxer;
    }
}
```

Mode contract (`docs/ServerMaintenanceEvent.md`):
- `Auto`: requests notifications and falls back silently if the server refuses.
- `Enabled`: **fails startup** if notifications are unavailable or the connection negotiates RESP2 (useful in staging to prove hitless upgrades are active).
- `Disabled`: never negotiates notifications.

Note: Replayed completion events (`MIGRATED`/`FAILED_OVER`) sent during initial connect carry no timestamp and are intentionally suppressed from `ServerMaintenanceEvent` (logged only).

## 4. Bad-to-Good Hardening Diff

```csharp
// BAD: Blindly cranking SyncTimeout to 30s, using RESP2 (silently disables maintenance handoffs),
// and ignoring cancellation on a non-idempotent increment.
var badOptions = ConfigurationOptions.Parse("redis-private.corp:6379,syncTimeout=30000,protocol=resp2");

// GOOD: RESP3 + MaintenanceNotifications.Auto + fast async deadline with idempotent caller logic.
var goodOptions = ConfigurationOptions.Parse("redis-private.corp:6379,ssl=true,protocol=resp3,maintNotifications=Auto");
goodOptions.ConnectTimeout = 5_000;
goodOptions.AsyncTimeout = 2_000;
```

## Checklist

- [ ] Async Redis paths use `CancellationToken` deadlines rather than raising `SyncTimeout`.
- [ ] Cancelled writes are treated as unknown outcome and backed by idempotency keys.
- [ ] `SER307`/`SER308` diagnostics are resolved by removing sync-over-async, not by increasing `ThreadPool.SetMinThreads`.
- [ ] Custom DNS/CNAME/private-endpoint Redis Cloud, Enterprise, or AMR deployments explicitly set `MaintenanceNotifications = MaintenanceNotificationMode.Auto` (or `Enabled` in staging).
- [ ] `Protocol = RedisProtocol.Resp3` is active and `HELLO` is not disabled in the command map.
