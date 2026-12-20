# Anti-Patterns, `SyncOverAsync`, and Split-Brain Hardening Diffs

> **Upstream attribution**: Patterns distilled from `StackExchange/StackExchange.Redis` (MIT, `main @ 4afd664`, `docs/SyncOverAsync.md`, `docs/Authentication.md`, `docs/PipelinesMultiplexers.md`) and `madelson/DistributedLock` (MIT, `master @ 7dc378a`).

## Contents

- [When to Apply](#when-to-apply)
- [1. Triage Matrix: Common Failures -> Fixes](#1-triage-matrix-common-failures---fixes)
- [2. Diff: Per-Request `ConnectionMultiplexer` vs DI Singleton](#2-diff-per-request-connectionmultiplexer-vs-di-singleton)
- [3. Diff: `SyncOverAsync` (`SER307`/`SER308`) vs True Async](#3-diff-syncoverasync-ser307ser308-vs-true-async)
- [4. Diff: No-TLS/No-ACL & Unencrypted Key Rings vs Hardened Setup](#4-diff-no-tlsno-acl--unencrypted-key-rings-vs-hardened-setup)
- [5. Diff: Split-Brain Lock Without `HandleLostToken` or Fencing](#5-diff-split-brain-lock-without-handlelosttoken-or-fencing)
- [PR Review Checklist](#pr-review-checklist)

## When to Apply

Use this reference during PR reviews, production incident triage, and security audits of Redis and distributed locking code in `.NET 8/9/10`.

## 1. Triage Matrix: Common Failures -> Fixes

| Anti-Pattern | Failure Mode | Required Fix |
| --- | --- | --- |
| New `ConnectionMultiplexer` per request | Socket/port exhaustion, TLS handshake storms | Register single `IConnectionMultiplexer` singleton in DI |
| `.Result` / `.Wait` / `.GetAwaiter.GetResult` | Thread-pool starvation; timeouts with bytes sitting in socket (`SER307`/`SER308`) | Propagate `async`/`await` end-to-end |
| No TLS, default user, `allowAdmin=true` | Cleartext credentials/PII, unrestricted `FLUSHALL`/`CONFIG` | `Ssl = true`, dedicated ACL `User`, `allowAdmin=false` |
| Unencrypted Data Protection keys in Redis | Forged auth cookies/antiforgery tokens if Redis is read | `.ProtectKeysWithCertificate(...)` or KMS/Key Vault |
| Ignoring `HandleLostToken` & fencing | Two replicas write concurrently after GC pause or network split | Link `HandleLostToken` + DB `ETag`/version/fencing guard |
| `GET` then `DEL` for manual locks | Releases another worker's lock after expiry | `ValueCondition.Equal(token)` (Redis 8.4+) or Lua CAS/CAD |
| Unbounded `XADD` / leaked `RespResult` | Redis OOM or .NET pooled-buffer exhaustion | `MaxLength`+`Approximate = true`; `using` on every pooled reply |

## 2. Diff: Per-Request `ConnectionMultiplexer` vs DI Singleton

```csharp
// BAD: Creates and tears down sockets, TLS sessions, and cluster topology per HTTP call.
app.MapGet("/bad/{id}", async (string id) =>
{
    using var muxer = await ConnectionMultiplexer.ConnectAsync("localhost:6379");
    return await muxer.GetDatabase().StringGetAsync($"item:{id}");
});

// GOOD: Reuses the host-managed singleton multiplexer across all concurrent requests.
app.MapGet("/good/{id}", async (string id, IConnectionMultiplexer muxer, CancellationToken ct) =>
{
    var value = await muxer.GetDatabase().Strings.GetAsync($"item:{id}", ct: ct);
    return value.IsNull ? Results.NotFound() : Results.Ok(value.ToString());
});
```

## 3. Diff: `SyncOverAsync` (`SER307`/`SER308`) vs True Async

Why adding threads does NOT fix `SyncOverAsync` (`docs/SyncOverAsync.md`): the .NET thread pool hill-climbs slowly past minimum threads (1--2 threads/sec), so blocking threads waiting for a reply starves the very pool needed to complete the socket read into a `Task`.

```csharp
// BAD: Blocks thread-pool thread waiting on Redis reply -> deadlock-like timeouts.
public string? ReadBad(IDatabase db, RedisKey key) =>
    db.Strings.GetAsync(key).Result;

// GOOD: Asynchronous all the way down; frees thread while I/O is in flight.
public async Task<string?> ReadGoodAsync(IDatabase db, RedisKey key, CancellationToken ct)
{
    var value = await db.Strings.GetAsync(key, ct: ct);
    return value.IsNull ? null : value.ToString();
}
```

## 4. Diff: No-TLS/No-ACL & Unencrypted Key Rings vs Hardened Setup

```csharp
// BAD: Plaintext connection, default user, unencrypted ASP.NET Core key ring.
var badMux = ConnectionMultiplexer.Connect("redis.internal:6379,allowAdmin=true");
services.AddDataProtection().PersistKeysToStackExchangeRedis(badMux, "keys");

// GOOD: TLS 1.2/1.3, private ACL identity, RESP3, certificate-wrapped key ring.
var goodOpts = new ConfigurationOptions
{
    EndPoints = { "redis.internal:6380" },
    Ssl = true,
    User = "app-reader",
    Password = secretPassword,
    Protocol = RedisProtocol.Resp3,
    AllowAdmin = false
};
var goodMux = ConnectionMultiplexer.Connect(goodOpts);
services.AddDataProtection()
    .SetApplicationName("OrdersApi")
    .PersistKeysToStackExchangeRedis(() => goodMux.GetDatabase(), "DataProtection-Keys")
    .ProtectKeysWithCertificate(keyRingCert);
```

## 5. Diff: Split-Brain Lock Without `HandleLostToken` or Fencing

Even with a healthy lock server, a long GC pause can stall worker A past lease expiry while worker B acquires the lock and writes newer state. Always pair `HandleLostToken` with a monotonic version/fencing check on the target store.

```csharp
// BAD: No timeout, no loss signal, blind overwrite on downstream DB.
public async Task WriteBadAsync(IDistributedLockProvider locks, IOrderStore store, string id, OrderData data)
{
    await using var handle = await locks.AcquireLockAsync($"order:{id}");
    await store.OverwriteAsync(id, data); // Stale worker A can clobber worker B!
}

// GOOD: Bounded acquire, linked HandleLostToken, optimistic version check at write boundary.
public async Task<bool> WriteGoodAsync(
    IDistributedLockProvider locks,
    IOrderStore store,
    string id,
    OrderData data,
    long expectedVersion,
    CancellationToken ct)
{
    await using var handle = await locks.TryAcquireLockAsync($"order:{id}", TimeSpan.FromSeconds(3), ct);
    if (handle is null)
    {
        return false;
    }

    using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, handle.HandleLostToken);
    return await store.UpdateIfVersionAsync(id, data, expectedVersion, linked.Token);
}

public interface IOrderStore
{
    Task OverwriteAsync(string id, OrderData data);
    Task<bool> UpdateIfVersionAsync(string id, OrderData data, long expectedVersion, CancellationToken ct);
}

internal sealed record OrderData(decimal Total);
```

## PR Review Checklist

- [ ] No `ConnectionMultiplexer.Connect` calls outside DI singleton registration or startup.
- [ ] Zero `.Result`, `.Wait`, `.GetAwaiter.GetResult`, or `Thread.Sleep` on Redis call paths.
- [ ] TLS + ACL user (or Entra ID + `ReauthenticateAsync`) configured; `AllowAdmin = false` for app workloads.
- [ ] Data Protection keys persisted in Redis are encrypted at rest and scoped with `SetApplicationName`.
- [ ] Every distributed lock path observes `handle.HandleLostToken` and protects writes with fencing/optimistic concurrency.
- [ ] All grouped `db.Streams`, `db.Scripts`, and `db.VectorSets` replies use `using` disposal.
