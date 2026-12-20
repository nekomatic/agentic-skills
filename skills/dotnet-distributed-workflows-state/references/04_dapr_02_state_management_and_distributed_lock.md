# 02. State Management and Distributed Lock

## Contents

- [Context and Package Selection](#context-and-package-selection)
- [1. Source-Generated Typed State Store Client](#1-source-generated-typed-state-store-client)
- [2. Optimistic Concurrency with ETag, Bulk Ops, and Transactions](#2-optimistic-concurrency-with-etag-bulk-ops-and-transactions)
- [3. Distributed Locking with DaprDistributedLockClient](#3-distributed-locking-with-daprdistributedlockclient)
- [4. Bad-to-Good Hardening Diff](#4-bad-to-good-hardening-diff)
- [Checklist](#checklist)
- [Upstream Attribution](#upstream-attribution)

## Context and Package Selection

Use `Dapr.StateManagement` (with `Dapr.StateManagement.Generators`) to bind a
partial interface directly to a named state component via `[StateStore("name")]`,
removing repeated store-name strings at call sites. Pair critical multi-instance
sections with `Dapr.DistributedLock`, keeping in mind sidecar lock lease expiry.

## 1. Source-Generated Typed State Store Client

```csharp
using Dapr.StateManagement;
using Dapr.StateManagement.Extensions;
using Microsoft.Extensions.DependencyInjection;

[StateStore("statestore")]
public partial interface IProfileStore : IDaprStateStoreClient;

internal sealed record UserProfile(string DisplayName, string Tier);

internal static class StateRegistration
{
    public static IServiceCollection AddProfileStore(this IServiceCollection services)
    {
        services.AddDaprStateManagementClient()
            .WithProfileStore(); // Generated from [StateStore("statestore")] on IProfileStore
        return services;
    }
}
```

## 2. Optimistic Concurrency with ETag, Bulk Ops, and Transactions

Use `GetStateAndETagAsync` plus `TrySaveStateAsync` for single-key read-modify-write
updates, and `ExecuteStateTransactionAsync` when updating or deleting multiple keys
atomically within the same state store component.

```csharp
using Dapr.StateManagement;

internal sealed class ProfileService(IProfileStore store, DaprStateManagementClient rawClient)
{
    public async Task<bool> UpgradeTierAsync(string userId, string newTier, CancellationToken ct)
    {
        var (current, etag) = await store.GetStateAndETagAsync<UserProfile>(userId, cancellationToken: ct);
        if (current is null || etag is null)
        {
            return false;
        }

        var updated = current with { Tier = newTier };
        return await store.TrySaveStateAsync(userId, updated, etag, cancellationToken: ct);
    }

    public async Task ArchiveBatchAsync(string storeName, IReadOnlyList<string> keys, CancellationToken ct)
    {
        var entries = await rawClient.GetBulkStateAsync<UserProfile>(storeName, keys, cancellationToken: ct);
        var ops = new List<StateTransactionRequest>(entries.Count);
        foreach (var entry in entries)
        {
            ops.Add(new StateTransactionRequest(entry.Key, null, StateOperationType.Delete));
        }

        if (ops.Count > 0)
        {
            await rawClient.ExecuteStateTransactionAsync(storeName, ops, cancellationToken: ct);
        }
    }
}
```

## 3. Distributed Locking with DaprDistributedLockClient

Always dispose the lock handle via `await using` and set `expiryInSeconds` above
your worst-case critical-section runtime. Treat lock loss as possible if the
process stalls past the lease TTL.

```csharp
using Dapr.DistributedLock;
using Dapr.DistributedLock.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

internal sealed class ReportJob(DaprDistributedLockClient lockClient, ILogger<ReportJob> logger)
{
    public static void Register(IServiceCollection services) => services.AddDaprDistributedLock();

    public async Task<bool> RunExclusiveAsync(string reportKey, string ownerId, Func<CancellationToken, Task> work, CancellationToken ct)
    {
        using var leaseCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        leaseCts.CancelAfter(TimeSpan.FromSeconds(50)); // Stay under the 60s lock expiry

        await using var fileLock = await lockClient.TryLockAsync("redislock", reportKey, ownerId, expiryInSeconds: 60, cancellationToken: ct);
        if (fileLock is null)
        {
            logger.LogInformation("Lock unavailable for {Resource}", reportKey);
            return false;
        }

        await work(leaseCts.Token);
        return true;
    }
}
```

## 4. Bad-to-Good Hardening Diff

```csharp
// BAD: blind overwrite loses concurrent updates; lock never bounded below expiry TTL.
public async Task BadUpdateAsync(IProfileStore store, DaprDistributedLockClient locks, string id, CancellationToken ct)
{
    var profile = await store.GetStateAsync<UserProfile>(id, cancellationToken: ct);
    if (profile is not null)
    {
        await store.SaveStateAsync(id, profile with { Tier = "pro" }, cancellationToken: ct);
    }

    var handle = await locks.TryLockAsync("redislock", id, "worker-a", expiryInSeconds: 10, cancellationToken: ct);
    if (handle is not null)
    {
        await Task.Delay(TimeSpan.FromSeconds(30), ct); // Exceeds lease; handle also never disposed!
    }
}

// GOOD: ETag compare-and-swap + bounded await using lock handle.
public async Task<bool> GoodUpdateAsync(IProfileStore store, DaprDistributedLockClient locks, string id, CancellationToken ct)
{
    await using var handle = await locks.TryLockAsync("redislock", id, Environment.MachineName, expiryInSeconds: 60, cancellationToken: ct);
    if (handle is null)
    {
        return false;
    }

    var (profile, etag) = await store.GetStateAndETagAsync<UserProfile>(id, cancellationToken: ct);
    return profile is not null
        && etag is not null
        && await store.TrySaveStateAsync(id, profile with { Tier = "pro" }, etag, cancellationToken: ct);
}
```

## Checklist

- [+] Prefer `[StateStore("name")]` partial interfaces over repeated store-name literals.
- [+] Use `GetStateAndETagAsync` + `TrySaveStateAsync` for contested read-modify-write state.
- [+] Always check `fileLock is not null` and release via `await using`.
- [+] Pass a unique `ownerId` per instance/attempt and bound work strictly below `expiryInSeconds`.
- [+] Use `ExecuteStateTransactionAsync` only when the underlying Dapr state store supports transactions.

## Upstream Attribution

Patterns verified statically against `dapr/dotnet-sdk` (`master @ b1b4e5c`, Apache-2.0):
`examples/StateManagement/StateManagementExample/IWidgetStore.cs`,
`examples/StateManagement/StateManagementExample/Program.cs`, and
`examples/DistributedLock/DistributedLock/Program.cs`.
