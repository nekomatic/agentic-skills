# Lua Scripting, Pooled `RespResult`, Hash Tags, and Rate Limiting

> **Upstream attribution**: Patterns distilled from `StackExchange/StackExchange.Redis` (MIT, `main @ 4afd664`): `docs/Scripting.md`, `docs/HashTags.md`.

## Contents

- [When to Apply](#when-to-apply)
- [1. Atomic Sliding-Window Rate Limiter via `db.Scripts.EvaluateAsync`](#1-atomic-sliding-window-rate-limiter-via-dbscriptsevaluateasync)
- [2. Zero-Allocation `RespResult` and `RespReader` Rules](#2-zero-allocation-respresult-and-respreader-rules)
- [3. Cluster Co-Location with `{hash-tag}` Slots](#3-cluster-co-location-with-hash-tag-slots)
- [4. Read-Only Scripts (`EvaluateReadOnlyAsync`)](#4-read-only-scripts-evaluatereadonlyasync)
- [5. Bad-to-Good Hardening Diff](#5-bad-to-good-hardening-diff)
- [Checklist](#checklist)

## When to Apply

Use server-side Lua scripts when an operation must read, branch, and write atomically in a single round trip (rate limiters, quota checks, legacy CAS prior to Redis 8.4). Use hash tags to guarantee multi-key commands and scripts execute on the same Redis Cluster slot.

## 1. Atomic Sliding-Window Rate Limiter via `db.Scripts.EvaluateAsync`

`db.Scripts.EvaluateAsync` hashes scripts automatically, sends `SCRIPT LOAD` only when needed, reuses `EVALSHA`, and transparently recovers from `NOSCRIPT`. Every key touched MUST be passed in the `keys` span.

```csharp
using StackExchange.Redis;

internal sealed class RedisRateLimiter(IConnectionMultiplexer muxer)
{
    private const string SlidingWindowLua = """
        local key = KEYS[1]
        local nowMs = tonumber(ARGV[1])
        local windowMs = tonumber(ARGV[2])
        local limit = tonumber(ARGV[3])
        local member = ARGV[4]

        redis.call('ZREMRANGEBYSCORE', key, '-inf', nowMs - windowMs)
        local count = redis.call('ZCARD', key)
        if count >= limit then
            return 0
        end

        redis.call('ZADD', key, nowMs, member)
        redis.call('PEXPIRE', key, windowMs)
        return 1
        """;

    public async Task<bool> TryAcquireAsync(
        string tenantId,
        int limit,
        TimeSpan window,
        CancellationToken ct)
    {
        var db = muxer.GetDatabase();
        var nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var windowMs = (long)window.TotalMilliseconds;
        var member = $"{nowMs}-{Guid.NewGuid():N}";
        RedisKey key = $"ratelimit:{{{tenantId}}}:api";

        using RespResult result = await db.Scripts.EvaluateAsync(
            SlidingWindowLua,
            [key],
            [nowMs, windowMs, limit, member],
            ct: ct);

        return !result.IsNull && result.ReadScalar().ReadInt64() == 1;
    }
}
```

## 2. Zero-Allocation `RespResult` and `RespReader` Rules

Prefer category tests (`IsNull`, `IsScalar`, `IsAggregate`, `IsError`) over checking exact wire prefixes (`RespPrefix.Array`), because RESP3 changes wire encodings (`%` map, `~` set, `,` double, `#` bool, `_` null).

```csharp
using StackExchange.Redis;

internal static class RespReaderHelper
{
    public static RedisValue[] ReadFlatScalars(RespResult result)
    {
        var reader = result.Read();
        if (reader.IsNull)
        {
            return [];
        }

        if (reader.IsScalar)
        {
            return [reader.ReadRedisValue()];
        }

        var list = new List<RedisValue>();
        var children = reader.AggregateChildren();
        while (children.MoveNext())
        {
            // Use .Value rather than .Current; dispose leases promptly if taken.
            list.Add(children.Value.ReadRedisValue());
        }

        return [.. list];
    }
}
```

Critical rules (`docs/Scripting.md`):
- `RespReader` is a `ref struct`; never hold it across an `await` boundary.
- A `Lease<byte>` obtained from `RespResult.ReadScalar.ReadLease` shares the reply buffer and keeps the entire reply rented until BOTH the `RespResult` and the lease are disposed. Copy small slices out (`CopyTo`) if retained long-term.

## 3. Cluster Co-Location with `{hash-tag}` Slots

Redis Cluster partitions keys across 16,384 slots. Only bytes between the first `{` and next `}` are hashed. Verify co-location in unit/integration tests with `HashSlot`.

```csharp
using StackExchange.Redis;

internal static class ClusterSlotGuard
{
    public static void EnsureSameSlot(IConnectionMultiplexer muxer, params RedisKey[] keys)
    {
        if (keys.Length <= 1)
        {
            return;
        }

        var expected = muxer.HashSlot(keys[0]);
        for (var i = 1; i < keys.Length; i++)
        {
            var actual = muxer.HashSlot(keys[i]);
            if (actual != expected)
            {
                throw new InvalidOperationException(
                    $"CROSSSLOT risk: '{keys[i]}' maps to slot {actual}, expected {expected}.");
            }
        }
    }
}
```

## 4. Read-Only Scripts (`EvaluateReadOnlyAsync`)

For side-effect-free Lua queries (`EVAL_RO` / `EVALSHA_RO`), call `EvaluateReadOnlyAsync` so Redis permits execution on replicas and client-side caching can track declared keys.

```csharp
using StackExchange.Redis;

public static async Task<long> GetActiveCountAsync(IDatabase db, RedisKey key, CancellationToken ct)
{
    using RespResult result = await db.Scripts.EvaluateReadOnlyAsync(
        "return redis.call('ZCARD', KEYS[1])",
        [key],
        ct: ct);

    return result.IsNull ? 0 : result.ReadScalar().ReadInt64();
}
```

## 5. Bad-to-Good Hardening Diff

```csharp
// BAD: Undeclared dynamic keys inside Lua + hot-slot {global} tag + unguarded RESP2 prefix.
var badScript = "return redis.call('GET', 'tenant:' .. ARGV[1] .. ':quota')"; // Breaks Cluster & ClientCache!
var badKey = "{global}:user:42"; // Pins entire dataset to one shard!

// GOOD: Every key passed via KEYS, tenant-scoped hash tag, pooled RespResult disposed with `using`.
const string goodScript = "return redis.call('GET', KEYS[1])";
RedisKey goodKey = $"tenant:{{{tenantId}}}:quota";
using RespResult res = await db.Scripts.EvaluateReadOnlyAsync(goodScript, [goodKey], ct: ct);
```

## Checklist

- [ ] Every key read or written by a Lua script is passed through `KEYS`, never concatenated from `ARGV`.
- [ ] Hash tags are scoped to genuine tenant/entity aggregates, never `{global}` or `{app}` constants.
- [ ] Every `RespResult` and `Lease<byte>` is disposed with `using`.
- [ ] Result parsing checks `IsNull`/`IsScalar`/`IsAggregate` instead of hardcoding `RespPrefix.Array`.
- [ ] Read-only scripts use `EvaluateReadOnlyAsync` to enable replica routing and cache invalidation.
