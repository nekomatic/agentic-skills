# HttpClientFactory, Resilience Pipelines & Typed C# Clients (<= .NET 10)

- **Domain**: `httpclient`
- **Target Scope**: Outgoing C# HTTP/gRPC client factories, `SocketsHttpHandler`, `DelegatingHandler` pipelines, Polly v8 / `AddStandardResilienceHandler`, `Refit`, `Flurl.Http`, and corporate egress proxies on `.NET 8`, `.NET 9`, and `.NET 10` (strictly excluding `.NET 11+`)
- **Side**: Client-side C# (plus Server -> Downstream service calls)
- **Justification Rubric**: [Stage 3 Methodology](../../methodology.md) (5-Pillar Rubric)
- **Primary Evidence**: `INV-001/01`, `INV-001/03`, `INV-001/04`, `INV-002/01`, `INV-002/03`, `INV-003/01`, `INV-003/03`, `INV-004/03`, `INV-005/01`

## 1. Context & When to Apply

Apply this guide whenever ASP.NET Core services, background workers, CLIs, or desktop C# clients issue outbound HTTP/REST or gRPC calls -- covering lifecycle management, DNS rotation, retries/circuit breakers, bearer/DPoP token propagation, typed client abstractions, and corporate proxy routing.

**Version & Licensing Notes**:
- All patterns target `.NET 8`--`.NET 10`. Upstream `net11.0` multi-targets in `reactiveui/refit`, `App-vNext/Polly`, and `dotnet/eShop` are excluded.
- `reactiveui/refit` and `tmenier/Flurl` are MIT-licensed; `App-vNext/Polly` is **BSD-3-Clause**. `Microsoft.Extensions.Http.Resilience` is MIT first-party `.NET 8--10`.

## 2. Decision & Justification Matrix ([+] vs. [ ] vs. [-])

| ID | Status | Pattern | Primary Pillar Driver | Evidence / Counter-Evidence |
| --- | --- | --- | --- | --- |
| BP-01 | `[+]` | `IHttpClientFactory` Typed Client + Fresh `SocketsHttpHandler` (`PooledConnectionLifetime`) | Performance (No Exhaustion/Stale DNS), Maintainability | `eShop` `CatalogService.cs`, `AspNetCore.Docs` `http-requests`, `AspNetCoreCertificates` (`INV-001/01` P03, `INV-001/04` P05) |
| BP-02 | `[+]` | `AddStandardResilienceHandler()` + `DisableForUnsafeHttpMethods()` | Correctness, Ops (Idempotency) | `eShop` `ServiceDefaults`, `Duende` `ScimProvisioning.Directory`, `Polly` (`INV-001/01` P04, `INV-001/03` P09, `INV-002/03` P10) |
| BP-03 | `[+]` | Retry Handler Outside, Per-Attempt Auth/Token-Refresh Handler Inside | Security, Correctness | `Refit` `Resilience.cs` L121-L161, `eShop` `HttpClientExtensions.cs` (`INV-002/03` P07, `INV-003/01` P09) |
| BP-04 | `[+]` | Per-Request `HttpRequestMessage.Headers` + HTTPS-Only `ServiceDiscoveryOptions` | Security, Concurrency | `eShop` `AddAuthToken()` vs. `RequestProvider.cs`, `AspireApp1` (`INV-001/01` P02, `INV-002/01` P10) |
| BP-05 | `[+]` | `Refit` Source-Generated Client (`AddRefitGeneratedClient<T>` + `JsonSerializerContext`) | Maintainability, Performance, AOT | `Refit` `NativePeopleClient.cs`, `IHeaderApi.cs` (`INV-002/03` P06, `INV-003/03` P09) |
| BP-06 | `[+]` | Explicit `CancellationToken`, Null-Safe JSON & `gRPC` `Interceptor` Hygiene | Correctness, Security (No PII Logs) | `eShop` `CatalogService.cs`, `grpc-dotnet` `ClientLoggerInterceptor.cs` (`INV-001/01` P03, `INV-003/01` P10) |
| CP-01 | `[ ]` | Direct Polly v8 `ResiliencePipelineBuilder` (Exponential Jitter + Clamped `Retry-After`) | Ops/Control vs. Boilerplate | `App-vNext/Polly` `samples/Retries/Program.cs` (`INV-002/03` P09) |
| CP-02 | `[ ]` | `Flurl.Http` DI-Singleton `IFlurlClientCache` (No Static `FlurlHttp`) | Ergonomics vs. AOT/Race/SSRF | `tmenier/Flurl` `FlurlClientCache.cs` (`INV-002/03` P08) |
| CP-03 | `[ ]` | Corporate Egress Proxy (`SocketsHttpHandler.Proxy` / `WebProxy` + `BypassList`) | Enterprise Portability vs. mTLS | Microsoft Learn (`INV-004/03` P10) |
| AP-01 | `[-]` | `new HttpClient()` Per Call or Captured Handler Instance Outside Factory Lambda | Performance (Socket Exhaustion), Correctness | `AspNetCoreCertificates` P05 (`INV-001/04` P05) |
| AP-02 | `[-]` | Mutating Shared `HttpClient.DefaultRequestHeaders.Authorization` | Concurrency (Cross-User Token Leak) | `eShop` `RequestProvider.cs` L112-L122 (`INV-001/01` P02 contrast) |
| AP-03 | `[-]` | Static `FlurlHttp` Global Cache, Reflection & Custom Redirect SSRF | Maintainability/AOT, Security | `tmenier/Flurl` `FlurlHttp.cs`, `FlurlClient.cs` L97-L98, `FlurlClientFactory.cs` (`INV-002/03` P08) |
| AP-04 | `[-]` | Unbounded `int.Parse(Retry-After)`, Unsafe `POST` Retries & Auth Outside Retry | Security (Stall/DoS), Correctness | `Polly` `Retries/Program.cs` L82, `Refit` P07 (`INV-002/03` P07/P09) |
| AP-05 | `[-]` | Missing `CancellationToken`, `result!` Suppression, Plaintext Discovery & `HeaderCollection` Spoof | Correctness, Security | `eShop` `CatalogService.cs`, `AspireApp1` L36-L39, `IHeaderApi.cs` (`INV-001/01` P03, `INV-002/01` P10, `INV-002/03` P06) |

## 3. Recommended Best Practices ([+]) & Conditional Patterns ([ ])

### BP-01: `IHttpClientFactory` Typed Client + Fresh `SocketsHttpHandler` (`PooledConnectionLifetime`)

- **Why Best Practice**:
  1. *Correctness & Concurrency*: Typed clients (`AddHttpClient<ICatalogApi, CatalogApi>`) are injected as clean interfaces (DIP) with scoped lifetime; returning a **new** `SocketsHttpHandler` inside `ConfigurePrimaryHttpMessageHandler(() => ...)` lets the factory rotate and dispose handlers cleanly.
  2. *Security*: Centralized TLS, base-address validation (absolute HTTPS, no embedded credentials/query), and certificate attachment prevent ad-hoc client misconfiguration.
  3. *Performance & Memory*: Eliminates `TIME_WAIT` socket exhaustion from `new HttpClient()` while `PooledConnectionLifetime` honors DNS record changes cleanly in Kubernetes/cloud.
  4. *Maintainability & AOT*: Works uniformly across typed HTTP clients, Refit, and `AddGrpcClient<T>`.
  5. *Ops, Licensing & Cost*: First-party MIT; emits automatic `HttpClient` OpenTelemetry metrics and traces.
- **Why Not Alternatives**: Constructing `new HttpClient()` per call exhausts ephemeral ports under load; a naive static singleton `HttpClient` caches stale DNS indefinitely unless `PooledConnectionLifetime` is set.

```csharp
builder.Services.AddHttpClient<ICatalogApi, CatalogApi>(client =>
{
    client.BaseAddress = new Uri("https://catalog.internal/");
    client.Timeout = TimeSpan.FromSeconds(30);
})
.ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
{
    PooledConnectionLifetime = TimeSpan.FromMinutes(2),
    AllowAutoRedirect = false,
    ConnectTimeout = TimeSpan.FromSeconds(10)
});
```

### BP-02: `AddStandardResilienceHandler()` + `DisableForUnsafeHttpMethods()`

- **Why Best Practice**:
  1. *Correctness & Concurrency*: Attaches Polly v8's battle-tested 5-layer order (rate limiter -> total timeout -> retry with exponential backoff + jitter -> circuit breaker -> attempt timeout). Disabling retries on unsafe HTTP verbs (`POST`/`PATCH`) prevents duplicate writes when responses drop after commit (`ScimProvisioning.Directory`, `INV-001/03` P09).
  2. *Security*: Prevents self-inflicted retry storms (thundering herd) against degraded upstreams; pair with idempotency keys (`Idempotency-Key`) whenever mutating calls truly must retry.
  3. *Performance & Memory*: Built on allocation-conscious Polly v8 callbacks (`IsAotCompatible=true`).
  4. *Maintainability & AOT*: One registration via `Microsoft.Extensions.Http.Resilience` instead of scattered `while`/try-catch loops. Remember `TotalRequestTimeout.Timeout > AttemptTimeout.Timeout * (MaxRetryAttempts + 1)` when tuning.
  5. *Ops, Licensing & Cost*: MIT (wrapping BSD-3-Clause Polly v8); exposes standard resilience telemetry.
- **Why Not Alternatives**: Global default retries blindly replay non-idempotent `POST` requests (creating duplicate orders/payments). Hand-rolled retry loops omit jitter, circuit breakers, and total timeouts.

```csharp
builder.Services.AddHttpClient<IOrderApi, OrderApi>(c => c.BaseAddress = new Uri("https://orders.internal/"))
    .AddStandardResilienceHandler(options =>
    {
        options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(5);
        options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(20);
        options.Retry.MaxRetryAttempts = 2;
        options.Retry.DisableForUnsafeHttpMethods();
    });
```

### BP-03: Retry Handler Outside, Per-Attempt Auth/Token-Refresh Handler Inside

- **Why Best Practice**:
  1. *Correctness & Concurrency*: `IHttpClientFactory` runs handlers in registration order (first = outer). Placing `AddStandardResilienceHandler()` **first** and the auth/token-refresh `DelegatingHandler` **second** ensures every retry attempt executes the auth handler again to fetch a fresh token or fresh one-time DPoP proof (`Refit` `Resilience.cs` L121-L161, `INV-002/03` P07).
  2. *Security*: Eliminates replaying expired/revoked bearer tokens or stale single-use DPoP proofs across retry attempts.
  3. *Performance & Memory*: Transient `DelegatingHandler` stays lightweight and shares the underlying pooled `SocketsHttpHandler`.
  4. *Maintainability & AOT*: Same `.AddHttpMessageHandler<T>()` pipeline composes cleanly onto both REST and `AddGrpcClient<T>` clients (`INV-001/01` P02, `INV-003/01` P09).
  5. *Ops, Licensing & Cost*: Clean separation of concerns (SRP) -- resilience and auth evolve independently.
- **Why Not Alternatives**: Registering the auth handler *before* the retry handler freezes a single `Authorization` header across all retry attempts, causing permanent `401`s on expiry.

```csharp
var http = builder.Services.AddHttpClient<IBillingApi, BillingApi>(
    c => c.BaseAddress = new Uri("https://billing.internal/"));

// Order matters: OUTER retry runs first -> INNER auth handler runs fresh on every attempt.
http.AddStandardResilienceHandler(o => o.Retry.DisableForUnsafeHttpMethods());
http.AddHttpMessageHandler<TrustedBearerTokenHandler>();
```

### BP-04: Per-Request `HttpRequestMessage.Headers` + HTTPS-Only `ServiceDiscoveryOptions`

- **Why Best Practice**:
  1. *Correctness & Concurrency*: Mutating `request.Headers.Authorization` inside `DelegatingHandler.SendAsync` is strictly isolated per request, unlike `DefaultRequestHeaders` mutation.
  2. *Security*: Restricting `ServiceDiscoveryOptions.AllowedSchemes = ["https"]` (commented out in `AspireApp1.ServiceDefaults/Extensions.cs` L36-L39, `INV-002/01` P10) prevents silent downgrade to plaintext `http://`. Only attach bearer-forwarding handlers to trusted internal HTTPS/mTLS clients so tokens never leak to external hosts.
  3. *Performance & Memory*: Zero locking needed on per-request `HttpRequestMessage`.
  4. *Maintainability & AOT*: Use `TryAddTransient<THandler>()` to prevent duplicate handler registrations.
  5. *Ops, Licensing & Cost*: Avoids cross-tenant token mixups and plaintext internal hops in service-discovery deployments.
- **Why Not Alternatives**: Sharing `HttpClient.DefaultRequestHeaders` across concurrent calls leaks User A's bearer token onto User B's request. Leaving `AllowedSchemes` unrestricted permits `http://` resolution.

```csharp
builder.Services.Configure<ServiceDiscoveryOptions>(options =>
{
    options.AllowedSchemes = ["https"];
});

public sealed class TrustedBearerTokenHandler(IHttpContextAccessor accessor) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken ct)
    {
        if (request.RequestUri?.Scheme == Uri.UriSchemeHttps &&
            accessor.HttpContext is { } http)
        {
            var token = await http.GetTokenAsync("access_token");
            if (!string.IsNullOrEmpty(token))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }
        }
        return await base.SendAsync(request, ct);
    }
}
```

### BP-05: `Refit` Source-Generated Client (`AddRefitGeneratedClient<T>` + `JsonSerializerContext`)

- **Why Best Practice**:
  1. *Correctness & Concurrency*: Generates compile-time HTTP request stubs with zero runtime reflection fallback (`RestService.ForGenerated<T>` / `AddRefitGeneratedClient<T>`). Using `IApiResponse<T>` distinguishes transport, status, and JSON-parse errors explicitly.
  2. *Security*: Avoids dynamic code generation, supports per-attempt token injection, and requires explicit allowlisting if using `[HeaderCollection]`.
  3. *Performance & Memory*: Zero reflection overhead; pairs directly with `System.Text.Json` `JsonSerializerContext`.
  4. *Maintainability & AOT*: `Refit.csproj` ships `IsAotCompatible=true` and `IsTrimmable=true` (`INV-003/03` P09).
  5. *Ops, Licensing & Cost*: MIT licensed; pairs cleanly with `AddStandardResilienceHandler()`.
- **Why Not Alternatives**: Legacy `RestService.For<T>` falls back to reflection if stubs are missing (breaking AOT). Reflection-based fluent wrappers (`Flurl.Http`) fail trimming analysis.

```csharp
public interface IInventoryApi
{
    [Get("/api/items/{id}")]
    [Headers("Authorization: Bearer")]
    Task<IApiResponse<ItemDto>> GetItemAsync(int id, CancellationToken ct);
}

builder.Services.AddRefitGeneratedClient<IInventoryApi>(InventoryJsonContext.Default)
    .ConfigureHttpClient(c => c.BaseAddress = new Uri("https://inventory.internal/"))
    .AddStandardResilienceHandler();
```

### BP-06: Explicit `CancellationToken`, Null-Safe JSON & `gRPC` `Interceptor` Hygiene

- **Why Best Practice**:
  1. *Correctness & Concurrency*: Forwarding `CancellationToken` to every `GetFromJsonAsync` / `SendAsync` call aborts upstream work promptly when callers disconnect; handling `null` JSON responses avoids `NullReferenceException` from `result!` suppression (`CatalogService.cs`, `INV-001/01` P03). Guard empty batch arrays before building query strings.
  2. *Security*: In gRPC client `Interceptor`s, log method name and status code -- never full response payloads (`ClientLoggerInterceptor.cs` L81 logs `$"{response}"`, risking PII leakage, `INV-003/01` P10). Escape dynamic path/query segments (`Uri.EscapeDataString`).
  3. *Performance & Memory*: Avoids wasting CPU/sockets reading abandoned responses or formatting full DTO payloads into log strings.
  4. *Maintainability & AOT*: Clean `JsonTypeInfo<T>` overloads support Native AOT and trimming.
  5. *Ops, Licensing & Cost*: Built-in BCL and `Grpc.Core.Interceptors` APIs.
- **Why Not Alternatives**: Ignoring `CancellationToken` and suppressing nullability with `result!` cause silent bugs and wasted upstream compute.

```csharp
public async Task<IReadOnlyList<ItemDto>> GetByIdsAsync(
    IReadOnlyCollection<int> ids, CancellationToken ct)
{
    if (ids.Count == 0)
    {
        return [];
    }
    if (ids.Count > 100)
    {
        throw new ArgumentOutOfRangeException(nameof(ids), "Batch size must not exceed 100.");
    }

    var query = string.Join("&", ids.Select(id => $"ids={id}"));
    var result = await httpClient.GetFromJsonAsync(
        $"api/catalog/items/by?{query}",
        CatalogJsonContext.Default.ListItemDto,
        ct);

    return result ?? [];
}
```

### CP-01: Direct Polly v8 `ResiliencePipelineBuilder` (Exponential Jitter + Clamped `Retry-After`)

- **Apply Only When**: Wrapping non-HTTP calls (queues, DBs, custom TCP/RPC), sharing named pipelines via `ResiliencePipelineProvider<string>`, or implementing custom `Retry-After` logic beyond `AddStandardResilienceHandler()` defaults.
- **Do NOT Apply When**: Standard outgoing `IHttpClientFactory` calls suffice (prefer BP-02), or when trusting raw unparsed/unbounded `Retry-After` headers.
- **Why Conditional**: Direct Polly v8 (BSD-3-Clause, `IsAotCompatible=true`) offers maximum flexibility and static-state zero-alloc overloads, but strategy ordering mistakes (timeout outside vs. inside retry) change behavior silently. Always parse `headers.RetryAfter` (`Delta` / `Date`) safely and clamp to a hard ceiling (e.g., 30 seconds).

```csharp
var pipeline = new ResiliencePipelineBuilder<HttpResponseMessage>()
    .AddRetry(new RetryStrategyOptions<HttpResponseMessage>
    {
        MaxRetryAttempts = 3,
        BackoffType = DelayBackoffType.Exponential,
        UseJitter = true,
        ShouldHandle = args => args.Outcome switch
        {
            var o when HttpClientResiliencePredicates.IsTransient(o) => PredicateResult.True(),
            _ => PredicateResult.False()
        },
        DelayGenerator = args =>
        {
            var ra = args.Outcome.Result?.Headers.RetryAfter;
            var delay = ra?.Delta ?? (ra?.Date is { } d ? d - TimeProvider.System.GetUtcNow() : (TimeSpan?)null);
            if (delay is { } raw && raw > TimeSpan.Zero)
            {
                return ValueTask.FromResult<TimeSpan?>(raw > TimeSpan.FromSeconds(30) ? TimeSpan.FromSeconds(30) : raw);
            }
            return ValueTask.FromResult<TimeSpan?>(null);
        }
    })
    .Build();
```

### CP-02: `Flurl.Http` DI-Singleton `IFlurlClientCache` (No Static `FlurlHttp`)

- **Apply Only When**: Maintaining existing non-AOT services that benefit from Flurl's fluent URL/query builder (`AppendPathSegment`, `SetQueryParam`) and `HttpTest` fakes, registered strictly once at startup via DI-singleton `IFlurlClientCache` with `UseSocketsHttpHandler` (`PooledConnectionLifetime`).
- **Do NOT Apply When**: Targeting Native AOT/trimming (`FlurlClient.cs` L97-L98 uses reflection for header mapping), building greenfield `.NET 10` services where `Refit` (BP-05) or typed `HttpClient` (BP-01) fit better, or using static `FlurlHttp` global cache.
- **Why Conditional**: `FlurlClientCache.Add` (L72-L75, `INV-002/03` P08) publishes the `Lazy<IFlurlClient>` *before* running `configure?.Invoke(builder)` (startup race if called lazily), and Flurl disables `HttpClientHandler.AllowAutoRedirect` to reimplement redirects in managed code (audit cross-origin `Authorization` leakage and SSRF!).

```csharp
builder.Services.AddSingleton<IFlurlClientCache>(_ =>
{
    var cache = new FlurlClientCache();
    cache.Add("Partner", "https://api.partner.example/", b =>
        b.UseSocketsHttpHandler(h =>
        {
            h.PooledConnectionLifetime = TimeSpan.FromMinutes(2);
            h.AllowAutoRedirect = false;
        }));
    return cache;
});
```

### CP-03: Corporate Egress Proxy (`SocketsHttpHandler.Proxy` / `WebProxy` + `BypassList`)

- **Apply Only When**: Deploying C# clients inside corporate networks requiring explicit outbound HTTP/HTTPS egress proxies where `HTTP_PROXY`/`HTTPS_PROXY`/`NO_PROXY` env vars are insufficient.
- **Do NOT Apply When**: Relying on end-to-end mTLS or DPoP behind a TLS-inspecting MITM proxy (TLS termination breaks client-cert binding!), or hardcoding proxy passwords in source.
- **Why Conditional**: `BypassOnLocal` only auto-bypasses loopback and dotless hostnames, so internal FQDNs require explicit `BypassList` regexes (`INV-004/03` P10). Install corporate root CAs into the OS/container trust store instead of disabling TLS validation.

```csharp
.ConfigurePrimaryHttpMessageHandler(sp =>
{
    var proxyUrl = sp.GetRequiredService<IConfiguration>()["EgressProxy:Url"];
    var handler = new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) };
    if (!string.IsNullOrWhiteSpace(proxyUrl))
    {
        handler.Proxy = new WebProxy(proxyUrl, BypassOnLocal: true)
        {
            BypassList = [@"\.internal\.local$"],
            UseDefaultCredentials = true
        };
    }
    return handler;
});
```

## 4. Non-Best-Practices & Anti-Patterns ([-])

### AP-01: `new HttpClient()` Per Call or Captured Handler Instance Outside Factory Lambda

- **What It Looks Like**: Creating `new HttpClient(handler)` per method invocation, or instantiating `var handler = new HttpClientHandler();` once outside `.ConfigurePrimaryHttpMessageHandler(() => handler)`.
- **Why It Is a Bad Practice**: Violates Performance and Correctness. Per-call `HttpClient` exhausts OS sockets in `TIME_WAIT`. Capturing a single handler outside the factory lambda (`damienbod/AspNetCoreCertificates` `AspNetCoreCertificateAuth/StartupExtensions.cs` L35-L40, `INV-001/04` P05) breaks `IHttpClientFactory`'s handler rotation and throws `ObjectDisposedException` when the factory disposes it.
- **Replace With**: Always instantiate and return a fresh `SocketsHttpHandler` inside the `ConfigurePrimaryHttpMessageHandler(() => ...)` lambda (BP-01).

### AP-02: Mutating Shared `HttpClient.DefaultRequestHeaders.Authorization`

- **What It Looks Like**: Storing a lazy/singleton `HttpClient` and reassigning `httpClient.DefaultRequestHeaders.Authorization = ...` before each call.
- **Why It Is a Bad Practice**: Violates Concurrency and Security. Observed directly in `dotnet/eShop` `src/ClientApp/Services/RequestProvider/RequestProvider.cs` L112-L122 (`INV-001/01` P02 contrast). Under concurrent calls, requests overwrite each other's headers, throwing exceptions or sending User A's token on User B's request.
- **Replace With**: Mutate per-request `HttpRequestMessage.Headers.Authorization` inside a transient `DelegatingHandler` (BP-04).

### AP-03: Static `FlurlHttp` Global Cache, Reflection & Custom Redirect SSRF

- **What It Looks Like**: Calling `"https://...".GetJsonAsync<T>()` directly via static `FlurlHttp.Clients` inside libraries/services, passing unvalidated user URLs to `AppendPathSegment`, or relying on default Flurl redirects with auth headers.
- **Why It Is a Bad Practice**: Violates Maintainability/AOT and Security. Static global state complicates testing and multi-tenant isolation; `FlurlClient.cs` L97-L98 relies on reflection; disabling `HttpClientHandler` cookies/redirects to reimplement them in managed code risks SSRF and header leakage (`INV-002/03` P08).
- **Replace With**: Prefer `Refit` source-generated clients (BP-05) or typed `IHttpClientFactory` clients (BP-01); if using Flurl, isolate strictly in DI `IFlurlClientCache` (CP-02).

### AP-04: Unbounded `int.Parse(Retry-After)`, Unsafe `POST` Retries & Auth Outside Retry

- **What It Looks Like**: Calling `TimeSpan.FromSeconds(int.Parse(value.Single()))` inside Polly `DelayGenerator`, leaving retries enabled on non-idempotent `POST`/`PATCH` calls, or registering auth handlers before retry handlers.
- **Why It Is a Bad Practice**: Violates Security (DoS stall) and Correctness. Found in `App-vNext/Polly` `samples/Retries/Program.cs` L82 (`INV-002/03` P09): `int.Parse(value.Single())` throws on HTTP-date or multi-value `Retry-After` headers, and an upstream sending `Retry-After: 86400` stalls worker slots indefinitely! Unsafe `POST` retries duplicate writes; auth outside retry replays stale tokens/DPoP proofs (`INV-002/03` P07).
- **Replace With**: Use `headers.RetryAfter` clamped to <= 30s (CP-01), call `DisableForUnsafeHttpMethods()` (BP-02), and register retry **outside** auth (BP-03).

### AP-05: Missing `CancellationToken`, `result!` Suppression, Plaintext Discovery & `HeaderCollection` Spoof

- **What It Looks Like**: Omitting `CancellationToken` on client methods, writing `return result!;`, leaving `ServiceDiscoveryOptions.AllowedSchemes` commented out, or forwarding untrusted caller dictionaries into Refit `[HeaderCollection]`.
- **Why It Is a Bad Practice**: Violates Correctness and Security (`eShop` `CatalogService.cs`, `INV-001/01` P03; `AspireApp1` L36-L39, `INV-002/01` P10; `IHeaderApi.cs`, `INV-002/03` P06). Arbitrary `[HeaderCollection]` keys enable HTTP header injection/spoofing.
- **Replace With**: Pass `CancellationToken`, handle nulls and empty batches (BP-06), enforce `AllowedSchemes = ["https"]` (BP-04), and allowlist dynamic header keys.

## 5. Production Hardening & Review Checklist

- `[ ]` Zero `new HttpClient()` per call and zero `HttpClientHandler` instances captured outside `ConfigurePrimaryHttpMessageHandler(() => ...)`.
- `[ ]` `SocketsHttpHandler.PooledConnectionLifetime` is configured (2--5 min) for DNS rotation and `AllowAutoRedirect = false` on proxies/untrusted calls.
- `[ ]` Zero mutation of `HttpClient.DefaultRequestHeaders` per request; per-request auth uses a transient `DelegatingHandler` restricted to trusted `https://` hosts.
- `[ ]` `AddStandardResilienceHandler()` is registered **before** (outside) auth/token-refresh/DPoP handlers and sets `DisableForUnsafeHttpMethods()` (or idempotency keys).
- `[ ]` `TotalRequestTimeout.Timeout > AttemptTimeout.Timeout * (MaxRetryAttempts + 1)` when customizing standard resilience defaults.
- `[ ]` Custom `Retry-After` handling parses `headers.RetryAfter` (`Delta` / `Date`) safely and clamps delays to a hard ceiling (e.g., 30s).
- `[ ]` `ServiceDiscoveryOptions.AllowedSchemes = ["https"]` is uncommented and active in production.
- `[ ]` Native AOT clients use `AddRefitGeneratedClient<T>(jsonContext)` or typed `HttpClient` + `JsonTypeInfo<T>` (zero `Flurl.Http` or `RestService.For<T>`).
- `[ ]` Every typed client method accepts `CancellationToken`, checks empty batch inputs, and avoids `result!` null suppression.
- `[ ]` gRPC client interceptors never log full DTO payloads or auth metadata.

## 6. Source Citations

- Rubric & Stage 4 handoff: [`../methodology.md`](../../methodology.md)
- `INV-001` `eShop` `CatalogService`, `AddAuthToken`, `RequestProvider`: `INV-001/01` (`01-rest-minimal-apis-and-sse.md`)
- `INV-001` `Duende` `ScimProvisioning`: `INV-001/03` (`03-oauth-oidc-mtls-dpop-bff.md`)
- `INV-001` `AspNetCoreCertificates` Captured Handler: `INV-001/04` (`04-multi-scheme-authz-and-signalr.md`)
- `INV-002` `AddStandardResilienceHandler` & Service Discovery: `INV-002/01` (`01-official-aspnetcore-net10-apis-and-best-practices.md`)
- `INV-002` `Refit`, `Flurl.Http`, `Polly` v8: `INV-002/03` (`03-code-simplifying-and-fluent-frameworks.md`)
- `INV-003` `DelegatingHandler` & gRPC `Interceptor`: `INV-003/01` (`01-middleware-and-aspnet-pipelines.md`)
- `INV-003` `Refit` Native AOT: `INV-003/03` (`03-native-aot-publish-and-ecosystem-support.md`)
- `INV-004` Corporate Egress Proxy (`WebProxy`): `INV-004/03` (`03-http-proxies-reverse-proxies-and-load-balancers.md`)
- `INV-005` Client Adapter / Decorator / Strategy: `INV-005/01` (`01-design-patterns-and-solid-in-aspnetcore.md`)
