# `HybridCache`, Encrypted Data Protection, and Redis 8 `VectorSets`

> **Upstream attribution**: Vector Sets patterns distilled from `StackExchange/StackExchange.Redis` (MIT, `main @ 4afd664`): `docs/VectorSets.md`. `HybridCache` and Data Protection wiring follow `.NET 9/10` ASP.NET Core / `Microsoft.Extensions.Caching.Hybrid` and `Microsoft.AspNetCore.DataProtection.StackExchangeRedis` conventions.

## Contents

- [When to Apply](#when-to-apply)
- [1. `.NET 9/10` `HybridCache` Backed by Redis L2](#1-net-910-hybridcache-backed-by-redis-l2)
- [2. Encrypted ASP.NET Core Data Protection Key Ring in Redis](#2-encrypted-aspnet-core-data-protection-key-ring-in-redis)
- [3. Redis 8 Vector Sets (`db.VectorSets`) Similarity Search](#3-redis-8-vector-sets-dbvectorsets-similarity-search)
- [4. Bad-to-Good Hardening Diff](#4-bad-to-good-hardening-diff)
- [Checklist](#checklist)

## When to Apply

Use `HybridCache` (`.NET 9/10`) for built-in stampede protection across L1 in-memory + L2 Redis caching; always encrypt Data Protection keys persisted in Redis for multi-instance ASP.NET Core apps; use `db.VectorSets` on Redis 8.0+ for strongly-typed embedding similarity search with JSON attribute filtering.

## 1. `.NET 9/10` `HybridCache` Backed by Redis L2

`HybridCache` coalesces concurrent misses per process (single-flight), preventing thundering herds against your database while layering Redis as L2.

```csharp
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using StackExchange.Redis;

internal static class HybridCacheRegistration
{
    public static IHostApplicationBuilder AddRedisHybridCache(this IHostApplicationBuilder builder)
    {
        builder.Services.AddStackExchangeRedisCache(options =>
        {
            options.ConnectionMultiplexerFactory = () =>
            {
                var sp = builder.Services.BuildServiceProvider();
                return Task.FromResult(sp.GetRequiredService<IConnectionMultiplexer>());
            };
            options.InstanceName = "app:hc:";
        });

        builder.Services.AddHybridCache(options =>
        {
            options.MaximumPayloadBytes = 512 * 1024;
            options.MaximumKeyLength = 512;
            options.DefaultEntryOptions = new HybridCacheEntryOptions
            {
                LocalCacheExpiration = TimeSpan.FromMinutes(1),
                Expiration = TimeSpan.FromMinutes(10)
            };
        });

        return builder;
    }
}

internal sealed class ProductCatalogService(HybridCache cache)
{
    public ValueTask<string> GetProductJsonAsync(string sku, CancellationToken ct) =>
        cache.GetOrCreateAsync(
            $"product:{sku}",
            async token => await LoadFromDatabaseAsync(sku, token),
            cancellationToken: ct);

    private static Task<string> LoadFromDatabaseAsync(string sku, CancellationToken ct) =>
        Task.FromResult($"{{\"sku\":\"{sku}\"}}");
}
```

> **Note**: In production wiring, prefer resolving `IConnectionMultiplexer` via `IOptions` configurator (`AddOptions<RedisCacheOptions>.Configure<IConnectionMultiplexer>(...)`) rather than calling `BuildServiceProvider` directly so no extra container is built.

## 2. Encrypted ASP.NET Core Data Protection Key Ring in Redis

Storing ASP.NET Core Data Protection keys in Redis without encryption exposes cookie/antiforgery/OAuth token signing keys to anyone who can read Redis. Always pair `PersistKeysToStackExchangeRedis` with key encryption at rest (certificate, Azure Key Vault, or KMS).

```csharp
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

internal static class DataProtectionRedisExtensions
{
    public static IServiceCollection AddEncryptedRedisDataProtection(
        this IServiceCollection services,
        IConnectionMultiplexer muxer,
        X509Certificate2 wrappingCertificate,
        string applicationName)
    {
        services.AddDataProtection()
            .SetApplicationName(applicationName)
            .PersistKeysToStackExchangeRedis(() => muxer.GetDatabase(), "DataProtection-Keys")
            .ProtectKeysWithCertificate(wrappingCertificate);

        return services;
    }
}
```

## 3. Redis 8 Vector Sets (`db.VectorSets`) Similarity Search

Requires Redis 8.0+. `db.VectorSets` accepts `ReadOnlyMemory<float>` to avoid copying large embedding buffers and returns disposable pooled results.

```csharp
using StackExchange.Redis;

internal sealed class ProductEmbeddingIndex(IConnectionMultiplexer muxer)
{
    private const string IndexKey = "product-embeddings";

    public Task<bool> UpsertAsync(
        string productId,
        ReadOnlyMemory<float> embedding,
        string attributesJson,
        CancellationToken ct)
    {
        var db = muxer.GetDatabase();
        var req = VectorSetAddRequest.Member(productId, embedding, attributesJson: attributesJson);
        return db.VectorSets.AddAsync(IndexKey, req, ct: ct);
    }

    public async Task<List<(string Member, double Score)>> SearchAsync(
        ReadOnlyMemory<float> queryVector,
        string filterExpression,
        int topK,
        CancellationToken ct)
    {
        var db = muxer.GetDatabase();
        var query = VectorSetSimilaritySearchRequest.ByVector(queryVector);
        query.Count = topK;
        query.WithScores = true;
        query.WithAttributes = true;
        query.FilterExpression = filterExpression; // e.g., "$.category == 'electronics' && $.price < 500"

        using var results = await db.VectorSets.SimilaritySearchAsync(IndexKey, query, ct: ct);
        var output = new List<(string, double)>();
        if (results is null)
        {
            return output;
        }

        foreach (var item in results.Span)
        {
            output.Add((item.Member.ToString(), item.Score));
        }

        return output;
    }
}
```

## 4. Bad-to-Good Hardening Diff

```csharp
// BAD: Unencrypted Data Protection key ring in Redis + raw IDistributedCache stampede + leaked VectorSets reply.
services.AddDataProtection().PersistKeysToStackExchangeRedis(muxer, "keys"); // Keys stored in plaintext!
var hits = await db.VectorSets.SimilaritySearchAsync("embeddings", query); // Missing `using` leaks pooled buffer!

// GOOD: Certificate/KMS-encrypted key ring + HybridCache + disposed VectorSets results.
services.AddDataProtection()
    .SetApplicationName("MyStore")
    .PersistKeysToStackExchangeRedis(() => muxer.GetDatabase(), "DataProtection-Keys")
    .ProtectKeysWithCertificate(wrappingCert);

using var safeHits = await db.VectorSets.SimilaritySearchAsync("embeddings", query, ct: ct);
```

## Checklist

- [ ] `HybridCache` sets bounded `MaximumPayloadBytes`, `MaximumKeyLength`, and explicit L1/L2 expirations.
- [ ] `AddStackExchangeRedisCache` reuses the singleton `IConnectionMultiplexer` without creating a second connection pool or calling `BuildServiceProvider`.
- [ ] `PersistKeysToStackExchangeRedis` is paired with `ProtectKeysWithCertificate` (or KMS/Key Vault equivalent) and explicit `SetApplicationName`.
- [ ] `db.VectorSets.SimilaritySearchAsync` targets Redis 8.0+ and wraps the returned result in `using`.
- [ ] Untrusted user input is never interpolated raw into `VectorSetSimilaritySearchRequest.FilterExpression`.
