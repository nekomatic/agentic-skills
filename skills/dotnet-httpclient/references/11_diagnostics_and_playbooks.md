# 11. Diagnostics Quick Reference & Task Playbooks

## Contents

- [1. Symptom-to-Cause Diagnostic Table](#1-symptom-to-cause-diagnostic-table)
- [2. Common Task Playbooks](#2-common-task-playbooks)

## 1. Symptom-to-Cause Diagnostic Table

| Symptom / Exception | Root Cause | Immediate Fix |
| --- | --- | --- |
| `SocketException` / exhausted ephemeral ports (`TIME_WAIT`) | `new HttpClient()` or `new RestClient(url)` per request | Register via `IHttpClientFactory` with fresh `SocketsHttpHandler` |
| `ObjectDisposedException` on pooled `HttpClient` | Handler instance captured outside `ConfigurePrimaryHttpMessageHandler` lambda | Construct `new SocketsHttpHandler()` inside the factory lambda |
| Connection refused after K8s/LB rolling deploy | Static `HttpClient` with infinite `PooledConnectionLifetime` pinning stale DNS | Set `PooledConnectionLifetime = TimeSpan.FromMinutes(2)` |
| Cross-user `403` / wrong tenant data returned | Shared `DefaultRequestHeaders`, `UseCookies = true`, static `CookieJar`, or captive scoped service in `DelegatingHandler` | Set headers on `HttpRequestMessage`, `UseCookies = false`, resolve via `IHttpContextAccessor` |
| Repeated `401` during retry attempts | Auth/token-refresh handler registered **before** (outside) `AddStandardResilienceHandler` | Register resilience handler first (outer), token handler second (inner) |
| Duplicate orders/charges on downstream timeouts | Retrying or hedging non-idempotent `POST`/`PATCH` without `Idempotency-Key` | Call `DisableForUnsafeHttpMethods()`; hedge strictly idempotent reads |
| Worker threads stalled after HTTP `429`/`503` | Unclamped `int.Parse(Retry-After)` (e.g., `86400`) or `FormatException` on HTTP-date | Parse `response.Headers.RetryAfter` (`Delta`/`Date` via `TimeProvider`), clamp `<= 30s` |
| Startup crash: `SamplingDuration` validation error | `CircuitBreaker.SamplingDuration < 2 * AttemptTimeout.Timeout` | Raise `SamplingDuration` to `>= 2 * AttemptTimeout` and validate on start |
| Retries cut off after attempt 1 | `TotalRequestTimeout <= AttemptTimeout * (MaxRetryAttempts + 1)` | Increase `TotalRequestTimeout` above total attempts + backoff headroom |
| `InvalidOperationException` setting `Timeout` | Mutating `HttpClient.Timeout` after first outbound request | Use linked `CancellationTokenSource` or `[Property("Timeout")]` handler |
| `InvalidOperationException` modifying `JsonSerializerOptions` | Adding to `TypeInfoResolverChain` on a frozen/already-used instance | Clone via `new JsonSerializerOptions(existing)` before modifying |
| Native AOT crash or `FallbackExplanation` warning | Refit reflection fallback, unmapped DTO in `JsonSerializerContext`, or `Flurl` default serializer | Use `AddRefitGeneratedClient<T>` + `JsonSerializerContext`; treat analyzer warnings as errors |
| `QueryDelimiterDiagnostics` build warning | Raw interpolated `?q={q}` inside Refit route template | Use typed `[Query]` / `[AliasAs]` parameters |
| `Flurl` client missing timeout or redirect rules | Lazy concurrent `FlurlClientCache.Add(...)` (`TryAdd` before `configure` race) | Pre-register all named Flurl clients eagerly during startup |
| Secrets/tokens appearing in centralized logs | Default HTTP logger, `RequestUri.ToString()`, or raw `ApiException.Content` | Pair `RemoveAllLoggers` with `AddExtendedHttpClientLogging` (`Strict`); log `UriPartial.Path` only |
| High DNS latency in `AddHttpClientLatencyTelemetry` | `PooledConnectionLifetime` too short or CoreDNS throttling | Tune `PooledConnectionLifetime` (2--5 min) and monitor pool churn |
| High TCP/TLS latency breakdown | Connection pool churn or single HTTP/2 stream saturation | Enable `EnableMultipleHttp2Connections = true` and verify `MaxConnectionsPerServer` |
| High TTFB latency breakdown | Downstream service saturation (not client socket pool) | Inspect downstream concurrency, add circuit breaker / rate limiter |
| Thread-pool starvation in RestSharp auth setup | Sync-over-async `.GetToken(...).Result` inside DI factory | Move token acquisition to async `DelegatingHandler` backed by `IHttpClientFactory` |

## 2. Common Task Playbooks

### Playbook A: Build a New Production Typed `HttpClient`
1. Confirm target TFM (`net8.0`--`net10.0`), AOT requirement, and host allowlist.
2. Create `internal sealed` client + immutable `sealed record` DTOs + `JsonSerializerContext` (`00_`, `01_`).
3. Register `AddHttpClient<IApi, Api>` returning a fresh `new SocketsHttpHandler` (`PooledConnectionLifetime = 2m`, `ConnectTimeout = 5s`, `UseCookies = false`, `AllowAutoRedirect = false`).
4. Add `RemoveAllLoggers()`, `AddExtendedHttpClientLogging` (`Strict`, `LogBody = false`), `AddStandardResilienceHandler` (`DisableForUnsafeHttpMethods`), and inner `TrustedBearerTokenHandler` (`02_`, `03_`).
5. Add `StubHttpMessageHandler` + `FakeTimeProvider` tests for `401`-refresh, header isolation, `Retry-After` clamping, and cancellation (`07_`).

### Playbook B: Add a Source-Generated Native AOT `Refit` Client
1. Define interface with typed `[Get]`/`[Query]`/`[AliasAs]`, `IApiResponse<T>`, and `CancellationToken` on every method (`04_`).
2. Declare `JsonSerializerContext` covering every DTO; configure `MaxDepth = 32` and (`.NET 10`) `AllowDuplicateProperties = false` on cloned `JsonSerializerOptions`.
3. Register `AddRefitGeneratedClient<T>` with outer `AddStandardResilienceHandler` and inner token handler; attach `RefitMetricsTagsHandler` for static route tags.
4. Dispose every `IApiResponse<T>` with `using`, check `IsReceived` / `IsSuccessStatusCode` / `IsSuccessful`, and sanitize `ExceptionFactory`.
5. Test routes, JSON round-trips, and transient `503` retry recovery with `Refit.Testing` `StubHttp` (`RetryReply`) and verify zero `FallbackExplanation` warnings.

### Playbook C: Migrate Legacy `Flurl.Http` / `RestSharp` / `new HttpClient`
1. Run Phase 1 inventory (`10_`) to locate every unpooled client, `.Result` call, static `FlurlHttp.Clients`, unbounded download, and raw `Retry-After` parser.
2. Clear `GATE-1`/`GATE-2`/`GATE-3` if API versions, `POST` retries, proxies, or chaos flags change.
3. For retained `Flurl`, move to startup-configured DI `IFlurlClientCache` with hardened `RedirectSettings`; for retained `RestSharp` v107+, wrap factory `HttpClient` and remove `.Result`.
4. Migrate greenfield or AOT clients incrementally to typed `HttpClient` or source-generated `Refit` behind `StubHttpMessageHandler` parity tests.
5. Complete Phase 5 hardening and run an independent read-only Pass 2 review.
