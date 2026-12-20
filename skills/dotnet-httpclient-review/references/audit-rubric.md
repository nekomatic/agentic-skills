# `HttpClient`, Resilience & Client Testing Audit Rubric (`.NET 8--10`)

Source: cross-source .NET 8--10 HTTP client engineering synthesis.

## Contents

- [1. `HttpClientFactory`, Resilience & Typed Clients](#1-httpclientfactory-resilience--typed-clients)
- [2. API Versioning, Deprecation & Client Testing](#2-api-versioning-deprecation--client-testing)
- [3. Conditional Boundary Checks](#3-conditional-boundary-checks)
- [4. Pass 2 False-Positive Filter Checklist](#4-pass-2-false-positive-filter-checklist)

## 1. `HttpClientFactory`, Resilience & Typed Clients

| Category | Severity | Defect Condition | Pass 2 Verification | Replacement |
| --- | --- | --- | --- | --- |
| Client Lifetime | `BLOCK` | `new HttpClient` per request (SNAT exhaustion) or mutating `client.DefaultRequestHeaders` per call | Confirm not a single static `SocketsHttpHandler` with `PooledConnectionLifetime` | Register typed/named client via `IHttpClientFactory`; attach per-request headers on `HttpRequestMessage` |
| Resilience Pipeline | `CONCERNS` | Hand-rolled infinite retry loops without jitter, missing per-attempt/total timeouts, or no circuit breaker | Check for `AddStandardResilienceHandler` / `ResiliencePipeline` | Use `AddStandardResilienceHandler` with jittered backoff and bounded total timeout |
| Global Cache / Redirects | `CONCERNS` | Static `FlurlHttp.Clients` global cache, reflection (`FlurlClient`), or managed redirect handling leaking auth headers | Verify whether `IFlurlClientCache` DI registration is used | Prefer `Refit` source-gen or typed `IHttpClientFactory` client |
| Retry Safety & Order | `BLOCK` | `TimeSpan.FromSeconds(int.Parse(value.Single))` on `Retry-After` (throws on HTTP-date; `86400` stalls workers), retrying non-idempotent `POST`/`PATCH`, or auth handler registered **before** retry | Trace `AddHttpMessageHandler` order and `DisableForUnsafeHttpMethods` | Parse `response.Headers.RetryAfter` clamped to `<= 30s`, disable unsafe method retries, register retry **outside** auth |
| Headers, Scheme & CT | `BLOCK` | Forwarding untrusted caller dictionary to Refit `[HeaderCollection]` (header injection), `ServiceDiscoveryOptions.AllowedSchemes` missing HTTPS restriction, missing `CancellationToken`, or `return result!;` | Confirm dynamic keys are strictly allowlisted and `AllowedSchemes = ["https"]` | Allowlist header keys, enforce HTTPS discovery, propagate `CancellationToken`, handle null/empty responses |

## 2. API Versioning, Deprecation & Client Testing

| Category | Severity | Defect Condition | Pass 2 Verification | Replacement |
| --- | --- | --- | --- | --- |
| API Deprecation | `CONCERNS` | Silent breaking API changes or unretired vulnerable `v1` endpoints missing `Sunset` / `Deprecation` / `Link` headers | Inspect `Asp.Versioning.Http` config and OpenAPI diffs | Use `ReportApiVersions = true` + RFC 8594 `Sunset` and `Link` headers |
| URI Log Redaction | `CONCERNS` | Logging full `request.RequestUri` (including query string) in deprecation or error handlers | Check whether `GetLeftPart(UriPartial.Path)` or `AbsolutePath` is logged | Log path + status only (`Uri.AbsolutePath`) to prevent token/PII leakage |
| Test / Chaos Isolation | `BLOCK` | Test-only password/token bypasses compiled into prod `Program.cs`, or un-gated `Polly.Simmy` chaos handlers running in prod | Check `IsEnvironment("Testing")` / test project isolation and feature flags | Isolate test auth strictly in `WebApplicationFactory.ConfigureTestServices`; hard-gate `Simmy` off in prod |
| Test Fidelity | `CONCERNS` | `UseInMemoryDatabase` in integration tests or `Task.Delay` / `DateTime.UtcNow` in unit/client tests | Confirm whether test asserts SQL constraints/migrations or time expiry | Use `Testcontainers` real DB (or SQLite for pure relational smoke) and `FakeTimeProvider` |
| Response Disposal | `CONCERNS` | Undisposed `IApiResponse<T>` / `HttpResponseMessage` when reading streams or errors | Check `using var resp = await...` scope | Always dispose `IApiResponse<T>` / `HttpResponseMessage` deterministically |

### Minimal Bad -> Good Diff (Original `.NET 8--10` `Retry-After` Guard)

```diff
- var raw = resp.Headers.GetValues("Retry-After").Single();
- return ValueTask.FromResult<TimeSpan?>(TimeSpan.FromSeconds(int.Parse(raw)));
+ var ra = resp.Headers.RetryAfter;
+ var delay = ra?.Delta ?? (ra?.Date is { } dt ? dt - timeProvider.GetUtcNow() : (TimeSpan?)null);
+ return ValueTask.FromResult(delay is { } d && d > TimeSpan.Zero
+     ? TimeSpan.FromTicks(Math.Min(d.Ticks, TimeSpan.FromSeconds(30).Ticks))
+     : null);
```

## 3. Conditional Boundary Checks

- **`Polly.Simmy` Chaos**: Flag `BLOCK` if registered unconditionally in prod; `INFO` if strictly gated to non-prod chaos environments or opt-in header/flag tests.
- **`RestService.ForGenerated<T>`**: Flag `CONCERNS` inside long-running servers bypassing `IHttpClientFactory` DNS/handler rotation; acceptable in short-lived CLIs/tests.
- **`Testcontainers` vs. SQLite In-Memory**: Flag `CONCERNS` if Postgres/SQL-Server-specific SQL, locks, or migrations are only tested on SQLite.

## 4. Pass 2 False-Positive Filter Checklist

- [ ] Confirm `new HttpClient(handler)` does NOT use a singleton `SocketsHttpHandler` with `PooledConnectionLifetime` set before filing.
- [ ] Check whether `POST` endpoints explicitly accept an `Idempotency-Key` header before flagging `POST` retries.
- [ ] Verify whether `Flurl` is wrapped via DI `IFlurlClientCache` before flagging static `FlurlHttp`.
- [ ] Confirm `Simmy` is NOT already inside `if (app.Environment.IsEnvironment("Chaos"))` before filing.
