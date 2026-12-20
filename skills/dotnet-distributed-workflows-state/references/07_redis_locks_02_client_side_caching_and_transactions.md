# Client-Side Caching, Transactions, and CAS/CAD

> **Upstream attribution**: Patterns distilled from `StackExchange/StackExchange.Redis` (MIT, `main @ 4afd664`): `docs/ClientSideCaching.md`, `docs/Transactions.md`, `docs/CompareAndSwap.md`.

## Contents

- [When to Apply](#when-to-apply)
- [1. Server-Assisted Client-Side Caching (`CacheOptions`)](#1-server-assisted-client-side-caching-cacheoptions)
- [2. Per-Caller Cache Policy & Hot-Key Stampede Control](#2-per-caller-cache-policy--hot-key-stampede-control)
- [3. Atomic Compare-And-Swap / Compare-And-Delete (`ValueCondition`)](#3-atomic-compare-and-swap--compare-and-delete-valuecondition)
- [4. `MULTI`/`EXEC` Transactions with `WATCH` Conditions](#4-multiexec-transactions-with-watch-conditions)
- [5. Bad-to-Good Hardening Diff](#5-bad-to-good-hardening-diff)
- [Checklist](#checklist)

## When to Apply

Use this reference to eliminate repeated read round trips via Redis `CLIENT TRACKING` (`CacheOptions`), protect hot keys with `RefreshAfter`/`InvalidationGracePeriod`, perform atomic optimistic updates with Redis 8.4 `ValueCondition` CAS/CAD (no Lua required), or batch conditional writes with `ITransaction`.

## 1. Server-Assisted Client-Side Caching (`CacheOptions`)

Client-side caching is **off by default**. Enable it only in code alongside `RedisProtocol.Resp3`, bounded `MaxBytes`/`MaxEntries`, and explicit `Prefixes`.

```csharp
using StackExchange.Redis;
using StackExchange.Redis.Caching;

internal static class ClientCacheSetup
{
    public static async Task<ConnectionMultiplexer> ConnectWithClientCacheAsync(
        string endpoint,
        string user,
        string password,
        CancellationToken ct = default)
    {
        var options = new ConfigurationOptions
        {
            EndPoints = { endpoint },
            User = user,
            Password = password,
            Ssl = true,
            Protocol = RedisProtocol.Resp3,
            ClientCache = new CacheOptions
            {
                Prefixes = ["catalog:", "config:"],
                MaxBytes = 64 * 1024 * 1024,
                MaxEntries = 100_000,
                MaxPayloadBytes = 256 * 1024,
                DefaultPolicy = new CachePolicy
                {
                    TimeToLive = TimeSpan.FromMinutes(1),
                    RefreshAfter = TimeSpan.FromSeconds(45)
                }
            }
        };

        return await ConnectionMultiplexer.ConnectAsync(options);
    }
}
```

Key guarantees and caveats (`docs/ClientSideCaching.md`):
- **Read-your-own-writes**: local writes through the same multiplexer invalidate touched keys before sending.
- **Connection drop / `FLUSHDB`**: empties the entire local cache immediately.
- **TTL expiry is NOT invalidated by Redis**: always keep `TimeToLive` finite, or pass `CommandFlags.CacheOptOut` when exact key expiry matters.
- **Never cached**: writes, key-less commands (`SCAN`, `INFO`), random reads (`SRANDMEMBER`), time-varying reads (`TTL`, `TOUCH`), and reads inside `MULTI`/`EXEC` transactions.

## 2. Per-Caller Cache Policy & Hot-Key Stampede Control

Use `RefreshAfter` (read-while-ageing) before reaching for `InvalidationGracePeriod` (read-while-stale, which intentionally serves a value the server marked superseded).

```csharp
using StackExchange.Redis;
using StackExchange.Redis.Caching;

internal sealed class CatalogReader(IConnectionMultiplexer muxer)
{
    public async Task<RedisValue> GetItemAsync(string sku, CancellationToken ct)
    {
        var db = muxer.GetDatabase();
        return await db.Strings.GetAsync($"catalog:item:{sku}", ct: ct);
    }

    public async Task<RedisValue> GetExactItemAsync(string sku, CancellationToken ct)
    {
        var db = muxer.GetDatabase();
        return await db.Strings.GetAsync(
            $"catalog:item:{sku}",
            flags: CommandFlags.CacheOptOut,
            ct: ct);
    }
}
```

## 3. Atomic Compare-And-Swap / Compare-And-Delete (`ValueCondition`)

On Redis 8.4+, `ValueCondition` performs atomic value (`IFEQ`/`IFNE`) or XXH3 64-bit digest (`IFDEQ`/`IFDNE`) checks without Lua scripts.

```csharp
using StackExchange.Redis;

internal sealed class OptimisticSessionStore(IConnectionMultiplexer muxer)
{
    public async Task<bool> RotateTokenAsync(
        string sessionId,
        string expectedToken,
        string nextToken,
        CancellationToken ct)
    {
        var db = muxer.GetDatabase();
        return await db.Strings.SetAsync(
            $"session:{sessionId}",
            nextToken,
            expiry: TimeSpan.FromHours(1),
            when: ValueCondition.Equal(expectedToken),
            ct: ct);
    }

    public async Task<bool> ReleaseIfOwnerAsync(string lockKey, string ownerToken, CancellationToken ct)
    {
        var db = muxer.GetDatabase();
        return await db.Strings.DeleteAsync(
            lockKey,
            when: ValueCondition.Equal(ownerToken),
            ct: ct);
    }

    public async Task<bool> ReplaceLargeDocAsync(
        RedisKey key,
        ReadOnlyMemory<byte> previousBytes,
        ReadOnlyMemory<byte> nextBytes,
        CancellationToken ct)
    {
        var expectedDigest = ValueCondition.CalculateDigest(previousBytes.Span);
        var db = muxer.GetDatabase();
        return await db.Strings.SetAsync(key, nextBytes, when: expectedDigest, ct: ct);
    }
}
```

## 4. `MULTI`/`EXEC` Transactions with `WATCH` Conditions

Remember: inside `MULTI`/`EXEC`, commands are queued and cannot read values mid-transaction. Express preconditions with `AddCondition` (which translates to `WATCH` + check before `EXEC`).

```csharp
using StackExchange.Redis;

internal sealed class AccountReservation(IConnectionMultiplexer muxer)
{
    public async Task<bool> SwapIfVersionMatchesAsync(
        string key,
        string versionKey,
        long expectedVersion,
        string newPayload)
    {
        var db = muxer.GetDatabase();
        var tx = db.CreateTransaction();
        tx.AddCondition(Condition.StringEqual(versionKey, expectedVersion));

        _ = tx.StringSetAsync(key, newPayload);
        _ = tx.StringIncrementAsync(versionKey);

        // Returns false if versionKey changed before EXEC (caller should re-read and retry).
        return await tx.ExecuteAsync();
    }
}
```

## 5. Bad-to-Good Hardening Diff

```csharp
// BAD: Unbounded client cache without prefixes, plus non-atomic read-modify-delete.
var badOptions = ConfigurationOptions.Parse("redis:6379");
badOptions.ClientCache = new CacheOptions(); // MaxBytes is unbounded!
if (await db.StringGetAsync("lock:job") == myToken)
{
    await db.KeyDeleteAsync("lock:job"); // Race: another owner may have acquired between GET and DEL.
}

// GOOD: Bounded cache with Prefixes + RESP3, and atomic CAS/CAD delete.
var goodOptions = ConfigurationOptions.Parse("redis:6379,ssl=true,protocol=resp3");
goodOptions.ClientCache = new CacheOptions { Prefixes = ["cfg:"], MaxBytes = 32 * 1024 * 1024 };
var deleted = await db.Strings.DeleteAsync("lock:job", when: ValueCondition.Equal(myToken));
```

## Checklist

- [ ] `ClientCache` explicitly specifies `RedisProtocol.Resp3`, `Prefixes`, `MaxBytes`, and finite `TimeToLive`.
- [ ] Reads that depend on exact TTL disappearance use `CommandFlags.CacheOptOut`.
- [ ] Lock releases and token rotations use `ValueCondition.Equal` (Redis 8.4+) or Lua (older servers), never `GET` then `DEL`.
- [ ] `ITransaction` callers check the `bool` returned by `ExecuteAsync` and handle retry loops on contention.
