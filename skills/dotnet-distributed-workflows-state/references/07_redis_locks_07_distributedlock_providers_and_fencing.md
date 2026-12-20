# `DistributedLock` Providers, `HandleLostToken`, and Fencing

> **Upstream attribution**: Patterns distilled from `madelson/DistributedLock` (MIT, `master @ 7dc378a`): `src/DistributedLock.Core/`, `src/DistributedLock.Postgres/`, `src/DistributedLock.SqlServer/`, `src/DistributedLock.Azure/`, `src/DistributedLock.Redis/`, `src/DistributedLock.MySql/`, `src/DistributedLock.Oracle/`, `src/DistributedLock.MongoDB/`, `src/DistributedLock.ZooKeeper/`, `src/DistributedLock.FileSystem/`, `src/DistributedLock.WaitHandles/`, `docs/DistributedLock.Redis.md`.

## Contents

- [When to Apply](#when-to-apply)
- [1. Provider Selection Matrix (10+ Backends)](#1-provider-selection-matrix-10-backends)
- [2. DI Registration via `IDistributedLockProvider`](#2-di-registration-via-iddistributedlockprovider)
- [3. Observing `HandleLostToken` Inside Critical Sections](#3-observing-handlelosttoken-inside-critical-sections)
- [4. Multi-Database RedLock & Semaphore Caveat](#4-multi-database-redlock--semaphore-caveat)
- [5. Bad-to-Good Hardening Diff](#5-bad-to-good-hardening-diff)
- [Checklist](#checklist)

## When to Apply

Use `Medallion.Threading` (`DistributedLock.*`) whenever multiple processes or replicas must coordinate exclusive work, reader-writer access, or bounded concurrency. Reuse an existing strongly consistent backend (Postgres, SQL Server, Azure Blob Storage) before introducing Redis solely for locking.

## 1. Provider Selection Matrix (10+ Backends)

| Package | Class | Notes |
| --- | --- | --- |
| `DistributedLock.Postgres` | `PostgresDistributedLock` | Advisory locks (`PostgresAdvisoryLockKey`); supports `KeepaliveCadence`, `UseTransaction`, `UseMultiplexing` |
| `DistributedLock.SqlServer` | `SqlDistributedLock` | `sp_getapplock`; supports `KeepaliveCadence`, `UseTransaction`, `UseMultiplexing` |
| `DistributedLock.MySql` | `MySqlDistributedLock` | `GET_LOCK`; supports connection multiplexing |
| `DistributedLock.Oracle` | `OracleDistributedLock` | `DBMS_LOCK`; supports connection multiplexing |
| `DistributedLock.Azure` | `AzureBlobLeaseDistributedLock` | Blob leases (`Duration`, `RenewalCadence`, `BusyWaitSleepTime`) |
| `DistributedLock.Redis` | `RedisDistributedLock` | RedLock across 1+ `IDatabase` instances (`Expiry`, `MinValidityTime`, `ExtensionCadence`) |
| `DistributedLock.MongoDB` | `MongoDistributedLock` | Lease document in collection (`IMongoDatabase`) |
| `DistributedLock.ZooKeeper` | `ZooKeeperDistributedLock` | Ephemeral sequential znodes |
| `DistributedLock.FileSystem` | `FileDistributedLock` | Single-host / shared filesystem lock file |
| `DistributedLock.WaitHandles` | `EventWaitHandleDistributedLock` | Same-OS-machine named wait handles |

Core abstractions (`DistributedLock.Core`): `IDistributedLock`, `IDistributedLockProvider`, `IDistributedReaderWriterLock`, `IDistributedUpgradeableReaderWriterLock`, `IDistributedSemaphore`, `IDistributedSynchronizationHandle`.

## 2. DI Registration via `IDistributedLockProvider`

Depend on `IDistributedLockProvider` in application services so tests and deployments can swap providers cleanly.

```csharp
using Azure.Storage.Blobs;
using Medallion.Threading;
using Medallion.Threading.Azure;
using Medallion.Threading.Postgres;
using Medallion.Threading.Redis;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

internal static class LockRegistrationExtensions
{
    public static IServiceCollection AddPostgresLocks(this IServiceCollection services, string connectionString) =>
        services.AddSingleton<IDistributedLockProvider>(_ =>
            new PostgresDistributedSynchronizationProvider(connectionString));

    public static IServiceCollection AddAzureBlobLocks(this IServiceCollection services, BlobContainerClient container) =>
        services.AddSingleton<IDistributedLockProvider>(_ =>
            new AzureBlobLeaseDistributedSynchronizationProvider(container));

    public static IServiceCollection AddRedisLocks(this IServiceCollection services, IConnectionMultiplexer muxer) =>
        services.AddSingleton<IDistributedLockProvider>(_ =>
            new RedisDistributedSynchronizationProvider(muxer.GetDatabase()));
}
```

## 3. Observing `HandleLostToken` Inside Critical Sections

Every `IDistributedSynchronizationHandle` exposes `HandleLostToken`. It fires if the underlying lease expires, connection drops, or renewal fails. Always link it with the caller's `CancellationToken` AND enforce a database-level guard/fencing condition on irreversible side effects.

```csharp
using Medallion.Threading;
using Microsoft.Extensions.Logging;

internal sealed class BillingSettlementJob(
    IDistributedLockProvider lockProvider,
    ILogger<BillingSettlementJob> logger)
{
    public async Task<bool> RunExclusiveAsync(
        string tenantId,
        Func<CancellationToken, Task> executeSettlement,
        CancellationToken ct)
    {
        var distLock = lockProvider.CreateLock($"settlement:{tenantId}");
        await using var handle = await distLock.TryAcquireAsync(timeout: TimeSpan.FromSeconds(5), ct);
        if (handle is null)
        {
            logger.LogInformation("Settlement lock busy for tenant {TenantId}; skipping.", tenantId);
            return false;
        }

        // Link caller cancellation with lock-loss detection so work aborts immediately if lease is lost.
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, handle.HandleLostToken);
        try
        {
            await executeSettlement(linked.Token);
            return true;
        }
        catch (OperationCanceledException) when (handle.HandleLostToken.IsCancellationRequested)
        {
            logger.LogWarning("Lost distributed lock for tenant {TenantId}; aborted critical section.", tenantId);
            return false;
        }
    }
}
```

## 4. Multi-Database RedLock & Semaphore Caveat

Construct `RedisDistributedLock` with multiple independent Redis primaries (typically 3 or 5) to use RedLock quorum semantics (`> N/2` required). Pass `IDatabase.WithKeyPrefix(...)` to isolate lock namespaces.

```csharp
using Medallion.Threading.Redis;
using StackExchange.Redis;

public static class RedLockFactory
{
    public static RedisDistributedLock CreateQuorumLock(
        string resourceName,
        IReadOnlyList<IConnectionMultiplexer> independentPrimaries)
    {
        var dbs = independentPrimaries.Select(m => m.GetDatabase().WithKeyPrefix("locks:")).ToArray();
        return new RedisDistributedLock(resourceName, dbs, options =>
        {
            options.Expiry(TimeSpan.FromSeconds(30));
            options.MinValidityTime(TimeSpan.FromSeconds(27));
            options.ExtensionCadence(TimeSpan.FromSeconds(9));
        });
    }
}
```

**Important caveat (`docs/DistributedLock.Redis.md`)**: `RedisDistributedSemaphore` does **NOT** support RedLock across multiple databases because majority quorum does not preserve semaphore count invariants. A `RedisDistributedSynchronizationProvider` with multiple databases silently uses only the **first** database for semaphores.

## 5. Bad-to-Good Hardening Diff

```csharp
// BAD: Ignores HandleLostToken, blocks indefinitely with AcquireAsync, holds lock over unbounded HTTP call.
await using (var handle = await lockProvider.AcquireLockAsync("nightly-sync"))
{
    await RunUnboundedHttpSyncAsync(); // If lock drops during GC pause or network blip, two nodes run concurrently!
}

// GOOD: Bounded TryAcquireAsync + linked HandleLostToken + idempotent/fenced storage write.
await using var handle = await lockProvider.TryAcquireLockAsync("nightly-sync", TimeSpan.FromSeconds(2), ct);
if (handle is not null)
{
    using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, handle.HandleLostToken);
    await RunFencedSyncAsync(linked.Token); // Write checks monotonic version/etag in DB.
}
```

## Checklist

- [ ] Lock backend matches existing source of truth (prefer Postgres/SQL Server/Azure Blob over single-node Redis for correctness-critical mutual exclusion).
- [ ] Callers use `TryAcquireAsync` with a bounded timeout and handle `null` contention gracefully.
- [ ] Critical sections link `handle.HandleLostToken` with the caller `CancellationToken`.
- [ ] Downstream writes remain safe under split-brain via idempotency keys, optimistic concurrency (`ETag`/`rowversion`), or monotonic fencing tokens.
- [ ] `RedisDistributedSemaphore` is never assumed to have RedLock quorum guarantees across multiple databases.
