# NATS KeyValue Store Watcher & Object Store

## Contents

- [When to Apply](#when-to-apply)
- [1. Creating a KV Bucket & Optimistic CAS Updates](#1-creating-a-kv-bucket--optimistic-cas-updates)
- [2. Real-Time KV Watcher with Cancellation](#2-real-time-kv-watcher-with-cancellation)
- [3. Streaming Large Blobs with ObjectStore & SHA-256 Verification](#3-streaming-large-blobs-with-objectstore--sha-256-verification)
- [4. Hardening Diff: Blind PutAsync vs Revision-Checked UpdateAsync](#4-hardening-diff-blind-putasync-vs-revision-checked-updateasync)
- [Checklist & Source Attribution](#checklist--source-attribution)

## When to Apply

Use **JetStream KeyValue** (`NATS.Client.KeyValueStore`) for distributed config, feature flags, service state, and optimistic compare-and-swap (CAS) leases. Use **ObjectStore** (`NATS.Client.ObjectStore`) for chunked binary blobs exceeding NATS's default 1 MB message payload limit.

## 1. Creating a KV Bucket & Optimistic CAS Updates

Create buckets with explicit history depth, max value size, and TTL. Use `CreateAsync` (fails if key exists) and `UpdateAsync(key, value, expectedRevision)` (CAS) for race-free concurrent writes -- or their `Try*` variants returning `NatsResult<ulong>`.

```csharp
using NATS.Client.Core;
using NATS.Client.JetStream;
using NATS.Client.KeyValueStore;

var js = new NatsJSContext(nats);
var kv = new NatsKVContext(js);

var store = await kv.CreateStoreAsync(new NatsKVConfig("feature-flags")
{
    History = 5,
    MaxAge = TimeSpan.FromDays(30),
    NumberOfReplicas = 3, // set 1 only in local dev
}, ct);

// Insert-only (atomic create if absent)
var created = await store.TryCreateAsync("checkout.v2", true, cancellationToken: ct);
if (!created.Success)
{
    var current = await store.GetEntryAsync<bool>("checkout.v2", cancellationToken: ct);
    var updated = await store.TryUpdateAsync("checkout.v2", false, current.Revision, cancellationToken: ct);
    if (!updated.Success)
    {
        throw new InvalidOperationException("Concurrent update conflict on checkout.v2");
    }
}
```

## 2. Real-Time KV Watcher with Cancellation

`WatchAsync<T>` streams initial snapshot values followed by live `PUT`, `DEL`, and `PURGE` operations. Always pass a `CancellationToken` and inspect `entry.Operation` so deletes do not deserialize null as valid state.

```csharp
using NATS.Client.KeyValueStore;

internal sealed class FeatureFlagWatcher(
    INatsKVStore store,
    ILogger<FeatureFlagWatcher> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var entry in store.WatchAsync<bool>("checkout.*", cancellationToken: stoppingToken))
        {
            if (entry.Operation is NatsKVOperation.Del or NatsKVOperation.Purge)
            {
                logger.LogInformation("Flag removed: {Key} (rev={Rev})", entry.Key, entry.Revision);
                continue;
            }

            logger.LogInformation(
                "Flag updated: {Key}={Value} (rev={Rev})",
                entry.Key,
                entry.Value,
                entry.Revision);
        }
    }
}
```

## 3. Streaming Large Blobs with ObjectStore & SHA-256 Verification

Use `NatsObjContext` to stream files directly without loading multi-megabyte blobs into RAM. ObjectStore automatically chunks streams into JetStream messages and records metadata (`Size`, `Chunks`, `MTime`, `Digest`).

```csharp
using NATS.Client.JetStream;
using NATS.Client.ObjectStore;

public static async Task<ObjectMetadata> UploadAndInspectAsync(
    INatsConnection nats,
    string bucket,
    string objectName,
    Stream content,
    CancellationToken ct)
{
    var obj = new NatsObjContext(new NatsJSContext(nats));
    var store = await obj.CreateObjectStoreAsync(new NatsObjConfig(bucket)
    {
        NumberOfReplicas = 3,
    }, ct);

    await store.PutAsync(objectName, content, cancellationToken: ct);
    return await store.GetInfoAsync(objectName, cancellationToken: ct);
}

public static async Task DownloadToAsync(
    INatsObjStore store,
    string objectName,
    Stream destination,
    CancellationToken ct)
{
    await store.GetAsync(objectName, destination, cancellationToken: ct);
}
```

Use `SealAsync` when freezing immutable release artifact buckets, or `AddLinkAsync` to alias versioned object names without duplicating chunk data.

## 4. Hardening Diff: Blind PutAsync vs Revision-Checked UpdateAsync

```csharp
// [-] BAD: lost update race between two replicas + leaks FileStream handles
var count = (await store.GetEntryAsync<int>("counter")).Value;
await store.PutAsync("counter", count + 1);
await objStore.PutAsync("report.bin", File.OpenRead(path));

// [+] GOOD: CAS loop with TryUpdateAsync + deterministic await using on streams
var entry = await store.GetEntryAsync<int>("counter", cancellationToken: ct);
var result = await store.TryUpdateAsync("counter", entry.Value + 1, entry.Revision, cancellationToken: ct);

await using var stream = File.OpenRead(path);
await objStore.PutAsync("report.bin", stream, cancellationToken: ct);
```

## Checklist & Source Attribution

- [+] Use `TryCreateAsync` / `TryUpdateAsync` (CAS by `Revision`) for any key modified by multiple writers.
- [+] Check `entry.Operation` in `WatchAsync<T>` to distinguish `Put` from `Del`/`Purge`.
- [+] Always wrap `File.OpenRead` / `File.OpenWrite` streams passed to `NatsObjStore` in `await using`.
- [+] Set `History`, `MaxAge`, and `NumberOfReplicas` deliberately on every KV/ObjectStore bucket.
- [+] Do not use ObjectStore as a general-purpose SQL/CDN substitute for huge multi-GB public downloads.
- **Upstream basis**: `nats-io/nats.net.v2` (`main @ 557f845`, Apache-2.0): `examples/Example.KeyValueStore.Watcher/Program.cs`, `examples/Example.ObjectStore/Program.cs`, `src/NATS.Client.KeyValueStore/NatsKVStore.cs`, `src/NATS.Client.ObjectStore/NatsObjStore.cs`.
