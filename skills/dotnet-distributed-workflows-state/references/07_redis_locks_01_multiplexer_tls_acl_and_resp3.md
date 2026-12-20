# ConnectionMultiplexer, TLS, ACLs, and RESP3

> **Upstream attribution**: Patterns distilled from `StackExchange/StackExchange.Redis` (MIT, `main @ 4afd664`): `docs/PipelinesMultiplexers.md`, `docs/Authentication.md`, `docs/Configuration.md`, `docs/Resp3.md`.

## Contents

- [When to Apply](#when-to-apply)
- [1. DI Singleton Wiring with TLS, ACLs, and RESP3](#1-di-singleton-wiring-with-tls-acls-and-resp3)
- [2. Live Token Rotation with `ReauthenticateAsync`](#2-live-token-rotation-with-reauthenticateasync)
- [3. Handling RESP2 vs RESP3 `RedisResult` Shapes](#3-handling-resp2-vs-resp3-redisresult-shapes)
- [4. Bad-to-Good Hardening Diff](#4-bad-to-good-hardening-diff)
- [Checklist](#checklist)

## When to Apply

Use this reference when configuring `ConnectionMultiplexer` in `.NET 8/9/10` hosts, hardening TLS and Redis ACLs, rotating expiring tokens (such as Entra ID) via `ReauthenticateAsync`, or opting into RESP3 without tripping `pubsub` output-buffer limits.

## 1. DI Singleton Wiring with TLS, ACLs, and RESP3

Register one `IConnectionMultiplexer` per process/cluster endpoint. Never register it as transient or scoped.

```csharp
using System.Security.Authentication;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

internal static class RedisHostExtensions
{
    public static IHostApplicationBuilder AddHardenedRedis(
        this IHostApplicationBuilder builder,
        string sectionName = "Redis")
    {
        var cfg = builder.Configuration.GetSection(sectionName);
        var endpoint = cfg["Endpoint"] ?? throw new InvalidOperationException("Redis:Endpoint is required.");
        var user = cfg["User"] ?? throw new InvalidOperationException("Redis:User is required.");
        var password = cfg["Password"] ?? throw new InvalidOperationException("Redis:Password is required.");
        var caPath = cfg["CaCertificatePath"];

        builder.Services.AddSingleton(sp =>
        {
            var options = new ConfigurationOptions
            {
                EndPoints = { endpoint },
                User = user,
                Password = password,
                Ssl = true,
                SslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
                Protocol = RedisProtocol.Resp3,
                AbortOnConnectFail = false,
                ConnectRetry = 3,
                LoggerFactory = sp.GetRequiredService<ILoggerFactory>(),
                // Keep dedicated pub/sub connection unless server pubsub output-buffer limits are verified.
                SharedSubscriptionConnection = false
            };

            if (!string.IsNullOrWhiteSpace(caPath))
            {
                options.TrustIssuer(caPath);
            }

            return options;
        });

        builder.Services.AddSingleton<IConnectionMultiplexer>(sp =>
            ConnectionMultiplexer.Connect(sp.GetRequiredService<ConfigurationOptions>()));

        return builder;
    }
}
```

Key notes verified against `docs/Resp3.md` and `docs/Authentication.md`:
- `SharedSubscriptionConnection` defaults to `false` even on RESP3. Servers apply `client-output-buffer-limit pubsub 32mb 8mb 60` to any subscribed connection; enabling sharing risks disconnecting ordinary large replies (`MGET`, `HGETALL`, `LRANGE`) and failing every in-flight command.
- On `StackExchange.Redis` v2.13..v2.x, Azure Managed Redis defaults to RESP3 while non-AMR defaults to RESP2; on v3+/v4+, RESP3 is the default everywhere supported. Setting `Protocol = RedisProtocol.Resp3` explicitly makes behavior deterministic across versions.

## 2. Live Token Rotation with `ReauthenticateAsync`

For expiring credentials (e.g., Entra ID via `Microsoft.Azure.StackExchangeRedis` or short-lived secret leases), mutate the same `ConfigurationOptions` instance used to connect, then call `ReauthenticateAsync`.

```csharp
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

public interface IRedisTokenSource
{
    ValueTask<(string User, string Token, TimeSpan ValidFor)> AcquireAsync(CancellationToken ct);
}

internal sealed class RedisCredentialRotator(
    ConfigurationOptions options,
    IConnectionMultiplexer muxer,
    IRedisTokenSource tokenSource,
    ILogger<RedisCredentialRotator> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var (user, token, validFor) = await tokenSource.AcquireAsync(stoppingToken);
            options.User = user;
            options.Password = token;

            // Under RESP3, established command and subscription connections re-authenticate in place.
            // Use AllowReconnect if legacy RESP2 subscription connections enforce token expiry.
            var refreshed = await muxer.ReauthenticateAsync(ReauthenticateOptions.AllowReconnect);
            logger.LogInformation("Reauthenticated {Count} Redis connection(s).", refreshed);

            var delay = validFor > TimeSpan.FromMinutes(2)
                ? validFor - TimeSpan.FromMinutes(2)
                : TimeSpan.FromSeconds(30);
            await Task.Delay(delay, stoppingToken);
        }
    }
}
```

## 3. Handling RESP2 vs RESP3 `RedisResult` Shapes

When calling ad-hoc commands (`ExecuteAsync`) or legacy `ScriptEvaluateAsync`, avoid the obsolete `RedisResult.Type` and `ResultType.MultiBulk`.

```csharp
using StackExchange.Redis;

internal static class RedisResultInspection
{
    public static string DescribeShape(RedisResult result)
    {
        // Resp3Type exposes Map, Set, Double, Boolean, BigInteger, VerbatimString, etc.
        // Resp2Type provides backward-compatible classification.
        return result.Resp3Type switch
        {
            ResultType.Null => "null",
            ResultType.Map => $"map({result.Length} entries)",
            ResultType.Array => $"array({result.Length})",
            ResultType.Set => $"set({result.Length})",
            ResultType.Boolean => $"bool({(bool)result})",
            ResultType.Double => $"double({(double)result})",
            _ when result.Resp2Type == ResultType.Array => $"legacy-array({result.Length})",
            _ => $"scalar({result.Resp3Type})"
        };
    }
}
```

## 4. Bad-to-Good Hardening Diff

```csharp
// BAD: Unencrypted, default superuser, per-call muxer, disables RESP3 implicitly.
public async Task<string?> GetBadAsync(string key)
{
    using var muxer = await ConnectionMultiplexer.ConnectAsync("redis-prod:6379,allowAdmin=true");
    return await muxer.GetDatabase().StringGetAsync(key);
}

// GOOD: Injected singleton muxer, TLS + ACL user + RESP3 + least privilege (no allowAdmin).
internal sealed class CachedValueReader(IConnectionMultiplexer muxer)
{
    public Task<RedisValue> GetAsync(RedisKey key, CancellationToken ct) =>
        muxer.GetDatabase().Strings.GetAsync(key, ct: ct);
}
```

## Checklist

- [ ] One shared `IConnectionMultiplexer` singleton per logical cluster/endpoint.
- [ ] `Ssl = true`, `Tls12`/`Tls13`, and `TrustIssuer(caPath)` when using private CAs (never bypass cert validation in production).
- [ ] Dedicated Redis ACL `User` with minimal key/command permissions; `allowAdmin=false` for app traffic.
- [ ] `Protocol = RedisProtocol.Resp3` explicitly configured where server supports Redis 6+.
- [ ] `SharedSubscriptionConnection` left `false` unless server `pubsub` output-buffer limits are explicitly sized and verified.
- [ ] `ReauthenticateAsync` scheduled ahead of token expiry for short-lived credentials.
