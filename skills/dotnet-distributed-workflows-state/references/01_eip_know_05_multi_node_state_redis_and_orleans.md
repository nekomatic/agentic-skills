# 05. Multi-Node State: Data Protection, Redis, `HybridCache`, Locks & Orleans

When scaling ASP.NET Core to `>=2` replicas, eliminate node-local state traps
across auth cookies, caches, rate limits, SignalR groups, and locks.

## Shared-State Component Matrix (`.NET 8 / 9 / 10`)

| Concern | Recommended Solution | Multi-Node Requirement | Critical Caveat |
| --- | --- | --- | --- |
| Auth cookies / antiforgery | Data Protection -> Redis/Blob **encrypted at rest** | KMS/Key Vault/cert wrap (`ProtectKeysWith...`) | Unencrypted key rings allow cookie forgery! |
| Redis client | Singleton `IConnectionMultiplexer` | TLS (`ssl=true`) + named Redis ACL user | Never create per-request connections! |
| Multi-tier caching | `HybridCache` (`.NET 9/10` L1 + L2 Redis) | Bounded L1 size + tag invalidation | Built-in stampede protection; watch serialization |
| Cluster rate limiting | Atomic Redis Lua script | Explicit fail-open vs fail-closed policy | Built-in `AddRateLimiter` is **per-node only**! |
| SignalR scale-out | Redis backplane (TLS+ACL) or managed SignalR | Shared backplane for `Clients.Group(...)` | Single-node hubs drop cross-pod broadcasts |
| Distributed locks | `DistributedLock` (Postgres/SQL/Blob/Redis) | `HandleLostToken` + **DB fencing token** | Leases expire on GC pause (best-effort only!) |
| Virtual actors | `Microsoft Orleans` (`UseOrleans`) | HA silo clustering + durable storage | Higher ops complexity; overkill for simple CRUD |

## Encrypted Data Protection + Singleton Redis + `HybridCache`

```csharp
var mux = ConnectionMultiplexer.Connect(redisOptions); // TLS=true + ACL user/pass from Vault
builder.Services.AddSingleton<IConnectionMultiplexer>(mux);

builder.Services.AddDataProtection()
    .SetApplicationName("my-service")
    .PersistKeysToStackExchangeRedis(mux, "dp-keys:my-service")
    .ProtectKeysWithCertificate(keyProtectionCert); // Encrypt key ring at rest!

builder.Services.AddStackExchangeRedisCache(o => o.ConnectionMultiplexerFactory = () => Task.FromResult(mux));
builder.Services.AddHybridCache(options =>
{
    options.MaximumPayloadBytes = 1 * 1024 * 1024; // 1 MB cap
    options.DefaultEntryOptions = new()
    {
        Expiration = TimeSpan.FromMinutes(5),
        LocalCacheExpiration = TimeSpan.FromSeconds(30)
    };
});
```

## Lease Lock With `HandleLostToken` + Fencing Discipline

```csharp
await using var handle = await lockProvider.TryAcquireLockAsync("nightly-rollup", TimeSpan.FromSeconds(2), ct);
if (handle is null) return;

using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, handle.HandleLostToken);
await RunBatchWithDbOptimisticConcurrencyAsync(linked.Token);
```

## Verification Checklist

- [ ] Data Protection keys persisted centrally **and** encrypted with KMS/Key Vault/cert.
- [ ] `IConnectionMultiplexer` registered as a singleton with TLS + least-privilege ACL.
- [ ] `HybridCache` sets `MaximumPayloadBytes` and bounded L1/L2 TTLs.
- [ ] Cluster quotas use atomic distributed enforcement (never local `AddRateLimiter` alone).
- [ ] Critical writes protected by locks also enforce DB fencing tokens / optimistic concurrency.

## `.NET Aspire` `AppHost` / `ServiceDefaults` Integration

When running multi-node APIs, Redis, and workers locally or inside
`Aspire.Hosting.Testing`, replace hardcoded localhost connection strings with
`AddRedis("cache")` + `WithReference(redis)` + `AddServiceDefaults`. See
`aspire and modern C# engineering guidance`
(`references/01-aspire-apphost-and-servicedefaults.md` and
`references/02-aspire-testing-and-isolated-runs.md`).
