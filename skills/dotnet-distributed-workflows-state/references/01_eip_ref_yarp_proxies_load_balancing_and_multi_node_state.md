# YARP Proxies, Load Balancing & Multi-Node State (.NET 8-10)

Reference distilled from.

## Best Practices (`[+]`)

- **Best Practice -- YARP `LoadFromConfig` + `PowerOfTwoChoices` + Health Checks**: Declarative MIT reverse proxy with lock-free O(1) load balancing (`ConcurrentRequestCount`), active/passive `ConsecutiveFailures` health checks, and fail-closed `FallbackPolicy`.
- **Best Practice -- `.NET 10` `UseForwardedHeaders` (`KnownIPNetworks`)**: Replace deprecated `KnownNetworks` (`ASPDEPR005`) with `System.Net.IPNetwork` CIDRs matching exact ingress proxies plus `ForwardLimit`.
- **Best Practice -- Shared, Encrypted Data Protection Key Ring**: Persist keys to Redis/Blob with consistent `SetApplicationName(...)` and encrypt at rest via Key Vault/X.509 cert so any pod decrypts cookies/antiforgery tokens without sticky sessions.
- **Best Practice -- Singleton `IConnectionMultiplexer` + TLS/ACL Redis**: Register one thread-safe multiplexed client with `Ssl = true`, least-privilege ACL creds from secret store, and `AbortOnConnectFail = false`.
- **Best Practice -- `HybridCache` (L1 + L2 Redis, `.NET 9/10`)**: Combines sub-ms L1 hits with shared L2 Redis, built-in stampede coalescing, and `RemoveByTagAsync` tag invalidation.

## Conditional Choices (`[ ]`)

| Option | Apply Only When | Do NOT Apply When |
| --- | --- | --- |
| Direct `IHttpForwarder` / `InMemoryConfigProvider` (Trade-Off) | Dynamic multi-tenant routers or BFF token-refresh proxies | Static config suffices, or target URL comes from unvalidated user input |
| Distributed Rate Limiting / SignalR Backplane (Trade-Off) | >=2 replicas needing cluster-wide quotas (Redis Lua) or cross-pod broadcasts | Single-node apps or undefined Redis fail-open/fail-closed behavior |
| `DistributedLock` + `HandleLostToken` (Trade-Off) | Infrequent leader election / batch jobs (advisory/blob/SQL/Redis locks) | Strict financial/inventory invariants **without** DB fencing token / unique constraint |

## Anti-Patterns (`[-]`)

- **Anti-Pattern -- Open Forward / `CONNECT` Proxy**: Allows full SSRF to `169.254.169.254`, HTTP request smuggling, and bandwidth abuse.
- **Anti-Pattern -- Legacy `KnownNetworks` (`ASPDEPR005`) / Trust-All Headers**: Breaks `.NET 10` clean builds or enables trivial `X-Forwarded-For` IP spoofing.
- **Anti-Pattern -- Single-Node `AddRateLimiter` for Cluster Quotas**: Effective quota silently multiplies to `N x limit` across N pods.
- **Anti-Pattern -- Unencrypted Data Protection Keys / Plaintext Redis**: Cache leak becomes full cookie/session forgery.
- **Anti-Pattern -- Locks Without `HandleLostToken` / Fencing**: GC pauses cause split-brain double writes.

## Minimal Snippets (.NET 8-10)

```csharp
// YARP gateway + DistributedLock HandleLostToken
builder.Services.AddReverseProxy().LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

await using var handle = await lockProvider.TryAcquireLockAsync("nightly-rollup", TimeSpan.FromSeconds(5), ct);
if (handle is null) return;
using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, handle.HandleLostToken);
await RunIdempotentRollupAsync(linked.Token);
```
