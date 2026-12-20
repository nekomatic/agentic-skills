# 09. Normative Style Rules (`RFC 2119`) & Anti-Pattern Diffs

## Contents

- [1. Sixteen Normative Rules](#1-sixteen-normative-rules)
- [2. Positive Replacement Table](#2-positive-replacement-table)
- [3. Minimal Bad-to-Good Hardening Diffs](#3-minimal-bad-to-good-hardening-diffs)

## 1. Sixteen Normative Rules

1. Services **MUST** register typed clients via `IHttpClientFactory` and return
   a **fresh** `SocketsHttpHandler` inside `ConfigurePrimaryHttpMessageHandler`.
2. `SocketsHttpHandler` **MUST** set `PooledConnectionLifetime` (1--5 min),
   `ConnectTimeout`, `UseCookies = false`, and `AllowAutoRedirect = false` on
   untrusted, proxied, or bearer-authenticated API calls.
3. Resilience pipelines **MUST** call `DisableForUnsafeHttpMethods` unless
   requests carry verified `Idempotency-Key` headers.
4. Registration order **MUST** place `AddStandardResilienceHandler` **before**
   (outside) auth/token-refresh/DPoP `DelegatingHandler`s.
5. Custom resilience defaults **MUST** satisfy
   `TotalRequestTimeout > AttemptTimeout * (MaxRetryAttempts + 1)` and
   `SamplingDuration >= 2 * AttemptTimeout`.
6. Custom `Retry-After` logic **MUST** read `headers.RetryAfter` (`Delta`/`Date`
   against `TimeProvider`) and clamp delays to a hard ceiling (e.g., `30s`).
7. Auth handlers **MUST** set `request.Headers.Authorization` per request and
   **MUST NOT** mutate `HttpClient.DefaultRequestHeaders`.
8. Service discovery **MUST** restrict `AllowedSchemes = ["https"]`.
9. Native AOT clients **MUST** use `AddRefitGeneratedClient` (or typed
   `HttpClient` + `JsonTypeInfo<T>`) and `using`-dispose `IApiResponse<T>`.
10. Typed client methods **MUST** accept `CancellationToken`, validate
    empty/max batches (`<= 100`), and escape dynamic URI segments.
11. `DeprecationWarningHandler` and error loggers **MUST** emit
    `GetLeftPart(UriPartial.Path)` only (zero query strings).
12. `Polly.Simmy` chaos handlers **MUST** stay hard-gated off in Production.
13. Client methods **MUST** eliminate `null!` / `!.` / unflagged `return null;`
    in favor of `IApiResponse<T>`, `Result<T, E>`, `Option<T>`, or explicit
    contract exceptions.
14. Client DTOs and options **MUST** be immutable (`sealed record`,
    `required init`, `IReadOnlyList<T>` / `ImmutableArray<T>`).
15. Streaming responses **SHOULD** use `HttpCompletionOption.ResponseHeadersRead`,
    bounded stream copies, or `PipeReader` instead of buffering `.ToArray()`.
16. Concrete typed clients, handlers, interceptors, and custom strategies
    **MUST** default to `internal sealed` (expose `public` interfaces only for
    SDK contracts).

## 2. Positive Replacement Table

| Use This (Preferred Idiom) | Instead Of (Deprecated / Risky Form) |
| --- | --- |
| `AddHttpClient<IApi, Api>` + fresh `SocketsHttpHandler` | `new HttpClient()` per call or captured handler |
| `request.Headers.Authorization = ...` per request | Mutating shared `DefaultRequestHeaders` |
| Retry registered first -> auth handler second | Auth handler outside retry (replays stale token) |
| `headers.RetryAfter` clamped to `<= 30s` | `int.Parse(value.Single())` |
| `AddRefitGeneratedClient<T>(jsonCtx)` | `RestService.For<T>` or static `FlurlHttp` |
| `using var resp = await api.GetAsync(id, ct)` | Undisposed `IApiResponse<T>` / `HttpResponseMessage` |
| `GetLeftPart(UriPartial.Path)` in logs | Full `request.RequestUri?.ToString()` |
| `AssumeDefaultVersionWhenUnspecified = false` | Silent default API version drift |
| `FakeTimeProvider` + `StubHttpMessageHandler` | Flaky `Task.Delay` / `DateTime.UtcNow` tests |
| Async `IHttpClientFactory` token handler | Sync-over-async `.GetToken().Result` |

## 3. Minimal Bad-to-Good Hardening Diffs

### Captured Handler

```diff
- var shared = new SocketsHttpHandler();
- services.AddHttpClient("api").ConfigurePrimaryHttpMessageHandler(() => shared);
+ services.AddHttpClient("api").ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
+ {
+     PooledConnectionLifetime = TimeSpan.FromMinutes(2),
+     ConnectTimeout = TimeSpan.FromSeconds(5),
+     UseCookies = false,
+     AllowAutoRedirect = false
+ });
```

### Handler Order & Unsafe Method Retry

```diff
- http.AddHttpMessageHandler<TokenRefreshHandler>();
- http.AddStandardResilienceHandler();
+ http.AddStandardResilienceHandler(o => o.Retry.DisableForUnsafeHttpMethods());
+ http.AddHttpMessageHandler<TokenRefreshHandler>();
```

### Clamped `Retry-After`

```diff
- var raw = resp.Headers.GetValues("Retry-After").Single();
- return ValueTask.FromResult<TimeSpan?>(TimeSpan.FromSeconds(int.Parse(raw)));
+ var ra = resp.Headers.RetryAfter;
+ var d = ra?.Delta ?? (ra?.Date is { } dt ? dt - clock.GetUtcNow() : (TimeSpan?)null);
+ return ValueTask.FromResult(d is { } v && v > TimeSpan.Zero
+     ? TimeSpan.FromTicks(Math.Min(v.Ticks, TimeSpan.FromSeconds(30).Ticks))
+     : null);
```

### Path-Only Deprecation Logging

```diff
- logger.LogWarning("Deprecated call {Uri}", request.RequestUri?.ToString());
+ logger.LogWarning("Deprecated call {Path}", request.RequestUri?.GetLeftPart(UriPartial.Path));
```

### Production Chaos Gating

```diff
- builder.AddChaosLatency(new() { Latency = TimeSpan.FromSeconds(3) });
+ if (!env.IsProduction())
+ {
+     builder.AddChaosLatency(new ChaosLatencyStrategyOptions
+     {
+         InjectionRate = 0.0,
+         EnabledGenerator = args => chaosManager.IsEnabledAsync(args.Context),
+         Latency = TimeSpan.FromSeconds(3)
+     });
+ }
```

### `FlurlClientCache.Add` Race & Redirect Hardening

```diff
- public IFlurlClient Get(string name, string url)
-     => _cache.Add(name, url, cb => cb.WithTimeout(TimeSpan.FromSeconds(10))).Get(name);
+ // Pre-configure eagerly at host startup with redirect auth-forwarding disabled:
+ new FlurlClientCache().Add("api", baseUrl, cb => cb
+     .WithTimeout(TimeSpan.FromSeconds(10))
+     .WithSettings(s => { s.Redirects.AllowSecureToInsecure = false; s.Redirects.ForwardAuthorizationHeader = false; })
+     .UseSocketsHttpHandler(h => h.PooledConnectionLifetime = TimeSpan.FromMinutes(2)));
```
