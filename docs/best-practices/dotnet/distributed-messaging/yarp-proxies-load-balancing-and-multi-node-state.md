# YARP Proxies, Load Balancing & Multi-Node Shared State (<= .NET 10)

- **Domain**: `distributed-systems-and-eip`
- **Target Scope**: `.NET 8`, `.NET 9`, `.NET 10` (`.NET 10` `KnownIPNetworks` enforced; no `.NET 11`-only APIs)
- **Side**: Server-side ASP.NET Core C# + C# Client Proxy Config
- **Justification Rubric**: [5-Pillar Methodology](../../methodology.md) (`Correctness/Concurrency`, `Security`, `Performance/Memory`, `Maintainability/AOT`, `Ops/Licensing/Cost`)
- **Primary Evidence**: `INV-004/03`, `INV-004/04`

## 1. Context & When to Apply

Apply these practices when building ASP.NET Core reverse proxies / API gateways / BFF hosts with `YARP`, configuring outbound C# `SocketsHttpHandler` proxies, or scaling ASP.NET Core horizontally across multiple pods/VMs where cookies, caches, rate limits, SignalR connections, and locks can no longer live in process memory.

**Core tension:** Reverse proxies terminate external traffic and amplify SSRF/spoofing mistakes if `X-Forwarded-*` headers or target URIs are untrusted; multi-node apps silently split-brain when developers leave single-node defaults (`AddRateLimiter`, unshared Data Protection keys, in-memory caches) in production.

## 2. Decision & Justification Matrix (`[+]` vs. `[ ]` vs. `[-]`)

| ID | Class | Pattern / Practice | Correctness | Security | Perf / Mem | Maint / AOT | Ops / License / Cost | Primary Evidence |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| `BP-01` | `[+]` | YARP `LoadFromConfig` + `PowerOfTwoChoices` + Health Checks | Lock-free routing | Explicit FallbackPolicy | O(1) LB; low latency | Config/reload clean | MIT; active `dotnet/yarp` | `INV-004/03` P01, P04, P06 |
| `BP-02` | `[+]` | .NET 10 `UseForwardedHeaders` (`KnownIPNetworks`) | Accurate scheme/IP | Blocks spoofing | Built-in middleware | Zero `ASPDEPR005` | Clean audit logs | `INV-004/03` P08 |
| `BP-03` | `[+]` | Shared Data Protection Keys (Redis/Blob + Encrypted) | Cross-pod cookies | At-rest KMS/cert wrap | Cached key ring | Zero sticky-session | Survives restarts | `INV-004/04` P01 |
| `BP-04` | `[+]` | Singleton `IConnectionMultiplexer` + TLS/ACL Redis | Multiplexed thread-safe | TLS + named ACLs | Pooled sockets | Clean DI singleton | Avoids conn exhaustion | `INV-004/04` P02 |
| `BP-05` | `[+]` | `HybridCache` (L1 + L2 Redis, .NET 9/10) | Stampede protection | Tag invalidation | Sub-ms L1 hit rate | Native Microsoft API | Cuts Redis egress cost | `INV-004/04` P03 |
| `CP-01` | `[ ]` | Direct `IHttpForwarder` / `InMemoryConfigProvider` | Atomic config swaps | Must allowlist hosts | Zero middleware bloat | Full programmatic control | Higher custom test burden | `INV-004/03` P02, P03 |
| `CP-02` | `[ ]` | Distributed Rate Limiting (Atomic Redis Lua) & SignalR Backplane | Cluster-wide quotas | Key on trusted IP/sub | 1 Redis RTT/req | Reusable middleware | Redis HA required | `INV-004/04` P05, P06 |
| `CP-03` | `[ ]` | Lease Locks (`DistributedLock`) + `HandleLostToken` | Best-effort mutual excl | Fencing token needed | Network lock latency | MIT unified API | Needs HA SQL/Redis | `INV-004/04` P07 |
| `AP-01` | `[-]` | Open Forward / `CONNECT` Proxy Without Allowlist | Arbitrary tunneling | Severe SSRF / smuggling | Bandwidth abuse | Hard to audit | Cloud bill / ban risk | `INV-004/03` P09 |
| `AP-02` | `[-]` | Legacy `KnownNetworks` (`ASPDEPR005`) or Trust-All Headers | Wrong client IP/rate | Header spoofing bypass | N/A | Obsolete in .NET 10 | Broken geo/audit logs | `INV-004/03` P08 |
| `AP-03` | `[-]` | Single-Node `AddRateLimiter` for Cluster Quotas | N x quota bypass | Weak DDoS defense | Fast but wrong | Misleading config | Fails scale-out SLA | `INV-004/04` P06 |
| `AP-04` | `[-]` | Unencrypted Data Protection Keys / Redis Without TLS+ACL | Keys readable at rest | Cookie/token forgery | Slightly faster CPU | Fails compliance | High breach blast radius | `INV-004/04` P01, P02 |
| `AP-05` | `[-]` | Distributed Locks Without `HandleLostToken` / Fencing | Split-brain writes | Race/double-charge | Looks simpler | Hard-to-repro bugs | Silent data corruption | `INV-004/04` P07 |

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### `BP-01` `[+]` YARP Config-Driven Reverse Proxy + `PowerOfTwoChoices` + Health Checks

- **Why Best Practice**: Combines declarative route/cluster reload (`LoadFromConfig`), lock-free `O(1)` load balancing (`PowerOfTwoChoices` using `ConcurrentRequestCount` + `IRandomFactory`), and passive/active health checks (`ConsecutiveFailures`). Delivers production-grade traffic routing (`Performance`), keeps routing auditable (`Maintainability`), enforces edge auth via `FallbackPolicy` (`Security`), and carries zero commercial licensing cost (`dotnet/yarp`, MIT).
- **Why Not Alternatives**: `RoundRobin` sends equal traffic to degraded slow nodes; custom `HttpClient` controller forwarding drops streaming semantics, duplicates headers, and buffers bodies into RAM.

```csharp
// Minimal original .NET 10 YARP gateway configuration
builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build());

app.UseForwardedHeaders();
app.UseAuthentication();
app.UseAuthorization();
app.MapReverseProxy();
```

### `BP-02` `[+]` .NET 10 `UseForwardedHeaders` with `KnownIPNetworks`

- **Why Best Practice**: Uses .NET 10's `System.Net.IPNetwork` and `KnownIPNetworks` (replacing deprecated `KnownNetworks` / `ASPDEPR005`) and trusts forwarded headers **only** from explicit ingress CIDRs/proxy IPs. Prevents attackers from forging `X-Forwarded-For` to bypass rate limits or logging (`Security`), preserves exact HTTPS redirect schemes (`Correctness`), and stays warning-free on `.NET 10` (`Maintainability`).
- **Why Not Alternatives**: Clearing `KnownIPNetworks` and `KnownProxies` unconditionally allows any external caller to spoof client IP and `X-Forwarded-Proto`.

```csharp
// Original .NET 10 ForwardedHeaders configuration (avoids ASPDEPR005)
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
    options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse("10.0.0.0/8")); // Cluster ingress CIDR only
    options.ForwardLimit = 1; // Match exact hop count
});
```

### `BP-03` `[+]` Shared, Encrypted Data Protection Key Ring

- **Why Best Practice**: Persists keys to Redis or Azure Blob Storage with a stable `SetApplicationName(...)` and encrypts keys at rest via Azure Key Vault / X.509 certificate. Allows any pod to decrypt auth cookies, antiforgery tokens, and OAuth state without sticky sessions (`Correctness`/`Ops`) while blocking offline cookie forgery if storage leaks (`Security`).
- **Why Not Alternatives**: Default container-local ephemeral keys log users out on every rollout and break multi-pod requests; unencrypted Redis/Blob key rings turn a read-only cache leak into full session forgery (`AP-04`).

### `BP-04` `[+]` Singleton `StackExchange.Redis` `IConnectionMultiplexer` with TLS & ACL

- **Why Best Practice**: Registers one shared `IConnectionMultiplexer` across the app (multiplexed, thread-safe, auto-reconnecting) configured with TLS (`Ssl = true`), least-privilege Redis ACL user/password from secret store, and `AbortOnConnectFail = false` for resilient startup. Maximizes throughput with minimal sockets (`Performance`) and isolates blast radius across microservices (`Security`/`Ops`).
- **Why Not Alternatives**: Creating a new `ConnectionMultiplexer` per request causes socket/SNAT exhaustion and timeouts; plaintext default Redis exposes keys, tokens, and session state to network sniffing.

### `BP-05` `[+]` `HybridCache` (L1 In-Memory + L2 Redis, .NET 9/10)

- **Why Best Practice**: Layers fast per-pod L1 memory over shared L2 Redis with built-in **cache-stampede protection** (coalescing concurrent misses into one backend call) and tag-based invalidation (`RemoveByTagAsync`). Eliminates thundering-herd DB outages (`Correctness`/`Ops`), cuts Redis network RTTs and egress bills (`Performance`/`Cost`), and avoids fragile manual `IMemoryCache`+`IDistributedCache` glue (`Maintainability`).
- **Why Not Alternatives**: Raw `IDistributedCache` incurs serialization + network hops on every read and lacks stampede protection unless hand-coded with semaphore dictionaries.

### `CP-01` `[ ]` Direct `IHttpForwarder` & `InMemoryConfigProvider`

- **Apply Only When**: You build dynamic multi-tenant routers, BFF token-refresh proxies, or SaaS gateways whose routes change atomically at runtime from a control plane.
- **Do NOT Apply When**: Static config routes cover your topology (`BP-01` is simpler and less error-prone), or target URLs come directly from unvalidated user input (SSRF risk!).
- **Why Conditional**: Unlocks atomic zero-downtime route swaps and minimal per-request overhead, but shifts header hygiene, SSRF allowlisting, and destination lifecycle onto custom code.

### `CP-02` `[ ]` Distributed Rate Limiting (Redis Lua) & SignalR Redis Backplane

- **Apply Only When**: Running >= 2 replicas that require globally enforced API quotas or cross-pod SignalR hub broadcasts.
- **Do NOT Apply When**: Single-instance tools (local `AddRateLimiter` suffices), or when the app lacks a reliable Redis tier and fail-open vs. fail-closed policy has not been explicitly defined.
- **Why Conditional**: Enforces accurate cluster-wide limits via atomic Redis Lua scripts (`Correctness`/`Security`), at the cost of ~1 Redis RTT per request and Redis HA dependency (`Performance`/`Ops`).

### `CP-03` `[ ]` Distributed Locking (`madelson/DistributedLock`) with `HandleLostToken`

- **Apply Only When**: Coordinating infrequent background jobs, leader election, or cache rebuilds where Postgres advisory locks, SQL locks, Azure Blob leases, or Redis RedLock provide efficiency mutual exclusion.
- **Do NOT Apply When**: Protecting strict financial/inventory invariants **without** a database fencing token or optimistic concurrency check (leases can expire during GC pauses!).
- **Why Conditional**: Links long-running work to `handle.HandleLostToken` to abort quickly on lease loss (`Correctness`), yet lease-based locks remain best-effort without storage-side fencing.

```csharp
// Original .NET 8-10 distributed lock + HandleLostToken pattern
await using var handle = await lockProvider.TryAcquireLockAsync("nightly-rollup", TimeSpan.FromSeconds(5), ct);
if (handle is null) return;

using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, handle.HandleLostToken);
await RunIdempotentRollupAsync(linked.Token); // Still guard writes with DB unique constraint / fencing token
```

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### `AP-01` `[-]` Open Forward Proxy / `CONNECT` Tunnel Without Destination Allowlist

- **What It Looks Like**: Accepting arbitrary host/port targets in a YARP/custom forward proxy or `CONNECT` handler (`INV-004/03` P09).
- **Why It Is a Bad Practice**: Violates **Security** and **Cost** -- enables full SSRF into `169.254.169.254` cloud metadata / internal admin services, HTTP request smuggling, and bandwidth abuse.
- **Replace With**: Explicit cluster destination allowlist, block RFC1918/loopback/link-local targets on dynamic routes, and use `SocketsHttpHandler.Proxy` (`INV-004/03` P10) only for controlled outbound corporate egress.

### `AP-02` `[-]` Legacy `KnownNetworks` (`ASPDEPR005`) or Trust-All Forwarded Headers

- **What It Looks Like**: Using obsolete `ForwardedHeadersOptions.KnownNetworks` on `.NET 10` or clearing `KnownIPNetworks`/`KnownProxies` with no CIDR restriction.
- **Why It Is a Bad Practice**: Triggers deprecation warnings (`Maintainability`) or lets attackers spoof `X-Forwarded-For` to evade rate limits and corrupt security logs (`Security`/`Correctness`).
- **Replace With**: Explicit `KnownIPNetworks.Add(IPNetwork.Parse(...))` + exact `ForwardLimit` (`BP-02`).

### `AP-03` `[-]` Relying on In-Memory `AddRateLimiter` for Multi-Node Quotas

- **What It Looks Like**: Deploying ASP.NET Core's default `AddRateLimiter` across N replicas and expecting a single 100 req/min client limit (`INV-004/04` P06).
- **Why It Is a Bad Practice**: Violates **Correctness** and **Security** -- effective client quota silently multiplies to `N x 100` req/min across pods.
- **Replace With**: Edge gateway enforcement (YARP/WAF) or atomic Redis Lua distributed rate limiting (`CP-02`).

### `AP-04` `[-]` Unencrypted Data Protection Keys or Plaintext Redis

- **What It Looks Like**: Calling `PersistKeysToStackExchangeRedis(...)` without `ProtectKeysWith...(...)`, or connecting to Redis without TLS/ACL (`INV-004/04` P01, P02).
- **Why It Is a Bad Practice**: Violates **Security** -- exposes signing/encryption key rings and session data to lateral network observers or cache read access.
- **Replace With**: KMS/X.509 key encryption + Redis TLS + least-privilege ACLs (`BP-03`, `BP-04`).

### `AP-05` `[-]` Ignoring `HandleLostToken` & Fencing Tokens in Lease Locks

- **What It Looks Like**: Holding a distributed lock for minutes without monitoring `handle.HandleLostToken` or validating a monotonic DB version/unique key on commit (`INV-004/04` P07).
- **Why It Is a Bad Practice**: Violates **Correctness** -- GC pauses or transient Redis partitions let two nodes believe they hold the lock simultaneously (split-brain double writes).
- **Replace With**: Link `handle.HandleLostToken` and enforce DB fencing/idempotency (`CP-03`).

## 5. Production Hardening & Review Checklist

- [ ] YARP routes authenticate via explicit `FallbackPolicy`; zero arbitrary open-proxy / `CONNECT` forwarding (`BP-01`, `AP-01`).
- [ ] `UseForwardedHeaders` uses .NET 10 `KnownIPNetworks` + exact proxy CIDRs + `ForwardLimit` (`BP-02`).
- [ ] Data Protection keys use shared storage, consistent `SetApplicationName`, and at-rest encryption (`BP-03`).
- [ ] `IConnectionMultiplexer` is registered as a singleton with TLS, ACL credentials, and retry-friendly startup (`BP-04`).
- [ ] `HybridCache` is configured with explicit size/TTL limits for stampede-safe L1+L2 caching (`BP-05`).
- [ ] Cluster-wide quotas use atomic Redis Lua or WAF/gateway rate limiting keyed on trusted IP/subject (`CP-02`, `AP-03`).
- [ ] Distributed locks link `HandleLostToken` and pair with DB unique constraints or fencing versions (`CP-03`, `AP-05`).

## 6. Source Citations

- `INV-004/03`: INV-004/03: HTTP Proxies, Reverse Proxies & Load Balancers (`dotnet/yarp @ 5debb6f`, `PowerOfTwoChoices`, `InMemoryConfigProvider`, `KnownIPNetworks`)
- `INV-004/04`: INV-004/04: Multi-Node Shared State & Scale-Out (`Data Protection`, `StackExchange.Redis`, `HybridCache`, `SignalR`, `DistributedLock`, `Orleans`, `Dapr`)
- [5-Pillar Stage 3 Methodology](../../methodology.md)
