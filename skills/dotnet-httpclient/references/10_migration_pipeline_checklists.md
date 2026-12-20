# 10. Six-Phase Migration & Hardening Pipeline Checklists

## Contents

- [Phase Flow & Stop-Gates](#phase-flow--stop-gates)
- [Phase 1: Discover](#phase-1-discover)
- [Phase 2: Plan](#phase-2-plan)
- [Phase 3: Implement](#phase-3-implement)
- [Phase 4: Verify](#phase-4-verify)
- [Phase 5: Hardening](#phase-5-hardening)
- [Phase 6: Sign-Off & Rollback Verification](#phase-6-sign-off--rollback-verification)
- [Sign-Off Template](#sign-off-template)

## Phase Flow & Stop-Gates

`1. Discover -> 2. Plan -> 3. Implement -> 4. Verify -> 5. Hardening -> 6. Sign-Off`

| Gate | Trigger | Required Before Proceeding |
| --- | --- | --- |
| **GATE-1** (Breaking API / Deprecation) | Renaming/removing fields, setting `AssumeDefaultVersionWhenUnspecified = false`, issuing `Sunset`, or returning `410 Gone` | Consumer inventory, version telemetry baseline, and deprecation window signed off |
| **GATE-2** (Retry / Idempotency) | Retrying mutating `POST`/`PATCH` or changing production timeouts/breaker thresholds on payment/order calls | Verified `Idempotency-Key` support AND `TotalRequestTimeout > AttemptTimeout * (MaxRetryAttempts + 1)` |
| **GATE-3** (Proxy / Chaos / Rollout) | Enabling `Polly.Simmy` in any shared env, modifying corporate `WebProxy` `BypassList`, or cutting over live traffic | Non-prod/feature-flag gate (`IChaosManager`), rollback flag, and egress TLS verification |

Fix-cycle cap: **max 3** fix cycles in Phase 4 (`Verify`). Escalate with exact
failing test traces if exceeded. Never insert `Task.Delay` to hide flaky tests.

## Phase 1: Discover

- [ ] Target TFM confirmed strictly within `net8.0`, `net9.0`, or `net10.0`.
- [ ] All `new HttpClient()`, `new RestClient()`, and captured handler variables located.
- [ ] Shared `DefaultRequestHeaders.Authorization` mutations inventoried.
- [ ] `DelegatingHandler` registration order inspected for auth-outside-retry bugs.
- [ ] Retry policies checked for unsafe `POST`/`PATCH` retries and unbounded `int.Parse(Retry-After)`.
- [ ] Static `FlurlHttp`, legacy `RestService.For<T>`, `.Result` token fetches, and `[HeaderCollection]` parameters cataloged.
- [ ] `ServiceDiscoveryOptions.AllowedSchemes` inspected (not omitted/unrestricted).
- [ ] Missing `CancellationToken` params, `result!` suppressions, and undisposed `IApiResponse<T>` calls listed.
- [ ] Unversioned APIs, missing `Sunset` headers, and full-URI telemetry logs inventoried.
- [ ] Package licenses verified (`Polly` BSD-3-Clause; `RestSharp` Apache-2.0; `Refit`/`Flurl`/`Asp.Versioning.Http`/`Testcontainers` MIT).

## Phase 2: Plan

- [ ] **GATE-1** approved for breaking version or `Sunset` changes.
- [ ] **GATE-2** approved for unsafe method retries or production timeout/breaker changes.
- [ ] Typed client interfaces and `SocketsHttpHandler` (`PooledConnectionLifetime = 1--5 min`) defined.
- [ ] Resilience budgets validated: `TotalRequestTimeout > AttemptTimeout * (MaxRetryAttempts + 1)` and `SamplingDuration >= 2 * AttemptTimeout`.
- [ ] Non-HTTP or custom `Retry-After` pipelines mapped to Polly v8 `ResiliencePipelineBuilder`.
- [ ] Native AOT clients mapped to `AddRefitGeneratedClient<T>` or typed `HttpClient` + `JsonTypeInfo<T>`.
- [ ] Egress proxy `BypassList` regexes and OS root CA trust documented if applicable.
- [ ] Rollback plan and per-version traffic dashboards defined.

## Phase 3: Implement

- [ ] Every factory registration returns a **fresh** `new SocketsHttpHandler` with `PooledConnectionLifetime`, `ConnectTimeout`, `UseCookies = false`, and `AllowAutoRedirect = false`.
- [ ] `AddStandardResilienceHandler` registered **before** auth/token-refresh/DPoP handlers.
- [ ] `options.Retry.DisableForUnsafeHttpMethods()` applied unless endpoint enforces `Idempotency-Key`.
- [ ] Token handler uses `TryAddTransient` and attaches bearer tokens only on allowlisted `https://` hosts.
- [ ] `ServiceDiscoveryOptions.AllowedSchemes = ["https"]` configured.
- [ ] `Refit` clients use source-gen + `JsonSerializerContext`, allowlist `[HeaderCollection]` keys, and `using`-dispose `IApiResponse<T>`.
- [ ] `RemoveAllLoggers` paired with `AddExtendedHttpClientLogging` (`Strict` path redaction, `LogBody = false`).
- [ ] All methods accept `CancellationToken`, validate batch/download/page bounds, avoid `result!`, and escape URI segments.
- [ ] Custom `Retry-After` reads `headers.RetryAfter` (`Delta`/`Date`) and clamps to `<= 30s`.
- [ ] `Asp.Versioning.Http` emits `ReportApiVersions`, `Sunset`, and `Link: rel="successor-version"`; `DeprecationWarningHandler` logs `UriPartial.Path` only.

## Phase 4: Verify

- [ ] Retry counter tracked (`<N>/3` fix cycles).
- [ ] Unit tests use `StubHttpMessageHandler` / `StubHttp` and `FakeTimeProvider` (zero `Task.Delay`, zero `DateTime.UtcNow`).
- [ ] Auth-refresh test confirms attempt 2 fetches a fresh token/proof.
- [ ] Concurrency test confirms zero cross-request `Authorization` or cookie bleed.
- [ ] `Refit` error tests verify `!IsReceived`, `!IsSuccessStatusCode`, and `!IsSuccessful`.
- [ ] `Retry-After` test confirms `86400` clamps to `<= 30s` and HTTP-date parses cleanly.
- [ ] `WebApplicationFactory<Program>` tests configure `EphemeralDataProtectionProvider` and verify `401`, `403`, and `Sunset` paths.
- [ ] DB integration tests use pinned `Testcontainers` tags (never `:latest`, never EF `InMemory` alone for SQL/constraints).

## Phase 5: Hardening

- [ ] Zero `null!` / `!.` / `result!` suppressions; concrete classes `internal sealed`; immutable DTOs.
- [ ] **GATE-3** approved before proxy changes or non-prod `Polly.Simmy` rollout.
- [ ] `Polly.Simmy` hard-gated off in Production behind authenticated `IChaosManager`.
- [ ] Test shortcuts verified strictly inside `*.Tests`.
- [ ] Zero query strings appear in deprecation, interceptor, or error logs.
- [ ] Per-version OpenTelemetry metrics active before sunsetting any `v1` endpoint.

## Phase 6: Sign-Off & Rollback Verification

- [ ] Previous handler/resilience commit tagged for fast revert on `429`/timeout/breaker spikes.
- [ ] Deprecated API `Sunset` calendar communicated and `v1` traffic alert configured.
- [ ] Deprecated `v1` routes kept active until OTel traffic drops to zero.
- [ ] Independent read-only Pass 2 review completed.

## Sign-Off Template

```markdown
### Migration Summary: dotnet-httpclient
- Target TFM: net8.0 | net9.0 | net10.0
- Phase Reached: <1..6> | Status: [+] COMPLETE | [ ] AWAITING GATE-<1|2|3> | [-] ESCALATED
- Fix Cycles Used: <N>/3
- Stop-Gates Cleared: GATE-1 [ ] GATE-2 [ ] GATE-3 [ ]
- Clients Migrated / Sunset Dates: <summary>
- Resilience Budget Validated: Total > Attempt * (MaxRetries + 1) [ ]
- Rollback Commit / Flag: <sha or config key>
```
