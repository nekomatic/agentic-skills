---
name: dotnet-httpclient
description: >-
  Build, configure, harden, test, and migrate outbound C# HTTP clients,
  resilience pipelines, declarative REST wrappers, and client diagnostics on
  .NET 8, .NET 9, and .NET 10. USE FOR: IHttpClientFactory typed or named
  clients, SocketsHttpHandler DNS rotation and pooling, DelegatingHandler
  ordering and bearer token propagation, AddExtendedHttpClientLogging redaction,
  AddHttpClientLatencyTelemetry, Polly v8 ResiliencePipelineBuilder,
  AddStandardResilienceHandler, hedging, Retry-After clamping, Simmy chaos
  gating, Refit source-gen Native AOT and StubHttp, Flurl.Http IFlurlClientCache
  and HttpTest, RestSharp v107+ migration, Asp.Versioning Sunset headers,
  WebApplicationFactory, FakeTimeProvider, Testcontainers, ADRs, and RFC 2119
  client style rules. DO NOT USE FOR: post-.NET 10 previews, ASP.NET Core server
  routing/middleware, standalone OIDC/mTLS/DPoP cryptography, gRPC/SignalR
  server design, or read-only PR audits and CI gate scripts.
license: MIT
compatibility: ".NET 8, .NET 9, and .NET 10 C# applications and libraries (passive reference; no execution required)."
metadata:
  style: tech
  domain: httpclient
  target-tfm: net8.0-net10.0
---

# Outbound HttpClient, Resilience & Typed Clients (.NET 8--10)

This skill consolidates the outbound HTTP client, socket pooling, handler
pipeline, observability, Polly v8 resilience, declarative client (`Refit`,
`Flurl.Http`, `RestSharp`), API deprecation, testing, architecture, style, and
migration knowledge needed to build and operate production C# HTTP clients on
`.NET 8`, `.NET 9`, and `.NET 10`.

## Version & API Boundary

- **Target frameworks**: `net8.0`, `net9.0`, and `net10.0` exclusively. Reject
  post-`.NET 10` preview TFMs and APIs.
- **Platform HTTP & diagnostics packages** (`MIT`):
  - `Microsoft.Extensions.Http` (`IHttpClientFactory`, typed/named clients,
    `SocketsHttpHandler` wiring, handler lifetimes).
  - `Microsoft.Extensions.Http.Diagnostics` (`AddExtendedHttpClientLogging`,
    `AddHttpClientLatencyTelemetry`, `SetRequestMetadata`, redaction).
  - `Microsoft.Extensions.Http.Resilience` (`AddStandardResilienceHandler`,
    `AddStandardHedgingHandler`, `HttpRetryBudgetOptions`).
  - `Microsoft.Extensions.TimeProvider.Testing` (`FakeTimeProvider`).
- **Polly v8** (`App-vNext/Polly`, **BSD-3-Clause**):
  - `Polly.Core` and `Polly.Extensions` (`ResiliencePipelineBuilder`,
    `AddResiliencePipeline`, custom strategies, Simmy chaos injection).
    Preserve BSD-3-Clause copyright notices and no-endorsement terms when
    distributing derived code.
- **Third-party REST clients**:
  - `Refit`, `Refit.HttpClientFactory`, `Refit.Testing` (`MIT`): prefer
    source-generated `AddRefitGeneratedClient<T>` + `JsonSerializerContext` for
    Native AOT (`RestService.ForGenerated<T>` for short-lived CLIs/tests).
  - `Flurl`, `Flurl.Http` (`MIT`): JIT-oriented fluent client; use DI
    singleton `IFlurlClientCache` pre-configured at startup. Not marked
    `IsAotCompatible`.
  - `RestSharp` v107+ (`Apache-2.0`): wraps `HttpClient`; pass factory-managed
    instances explicitly and migrate away from legacy synchronous or
    unbounded patterns.
- **Versioning & integration testing**: `Asp.Versioning.Http` (`MIT`) and
  `Testcontainers` (`MIT`, pinned image tags).
- **C# design hygiene**: Default concrete clients, handlers, and strategies to
  `internal sealed` (reserve `public` for exported interfaces/DTOs). Zero
  unflagged `null!`, `default!`, or `!.` suppressions. Use immutable DTOs
  (`sealed record`, `readonly record struct`, `required init`), explicit
  `CancellationToken` propagation, and `HttpCompletionOption.ResponseHeadersRead`
  for large bodies.

Read [00_baseline_net8_to_net10.md](references/00_baseline_net8_to_net10.md)
for the complete compatibility, AOT, license, and library trade-off matrix.

## How to Use This Skill

1. Confirm target TFM (`net8.0`, `net9.0`, or `net10.0`), host model (DI server
   vs. short-lived CLI), Native AOT requirement, and egress proxy/TLS boundary.
2. Open the **single most specific** reference file from the **Capability
   Index** below. Load a second companion only when crossing concerns.
3. For end-to-end wiring shapes, inspect the matching folder under
   [examples/README.md](examples/README.md).
4. Before finishing any client change, migration, or design review, walk the
   **Pre-Flight Checklist** at the end of this file.

## Mental Model (7 Invariants)

1. **Pool handlers, never exhaust sockets or pin stale DNS.** Register typed
   clients via `IHttpClientFactory` and return a **fresh**
   `new SocketsHttpHandler` inside `ConfigurePrimaryHttpMessageHandler` with
   `PooledConnectionLifetime` (1--5 min), `ConnectTimeout`, `UseCookies = false`,
   and `AllowAutoRedirect = false` on APIs. Never capture a shared handler
   variable outside the lambda.
2. **Handler order is a security and correctness contract.**
   `IHttpClientBuilder` executes handlers outer-to-inner in registration order:
   `Telemetry -> Resilience (Retry/CircuitBreaker) -> Auth Token Refresh -> SocketsHttpHandler`.
   Registering auth outside retry replays expired tokens and single-use proofs.
3. **Resilience budgets must be mathematically coherent and idempotency-safe.**
   Layer `TotalRequestTimeout -> RateLimiter -> Retry -> CircuitBreaker -> AttemptTimeout`.
   Keep `TotalRequestTimeout > AttemptTimeout * (MaxRetryAttempts + 1)` and
   `SamplingDuration >= 2 * AttemptTimeout`. Enable jitter, call
   `DisableForUnsafeHttpMethods` unless `Idempotency-Key` is enforced, and hedge
   strictly idempotent reads.
4. **Never trust server delays, redirects, or dynamic URLs.** Parse
   `response.Headers.RetryAfter` (`Delta` and `Date` against `TimeProvider`)
   and clamp to `<= 30s` (never `int.Parse`). Restrict
   `ServiceDiscoveryOptions.AllowedSchemes = ["https"]`, allowlist hosts and
   dynamic `[HeaderCollection]` keys, and disable cross-origin auth forwarding.
5. **Per-request state never lives on shared clients or handlers.** Never
   mutate `HttpClient.DefaultRequestHeaders` per call, never capture scoped DI
   services inside pooled `DelegatingHandler` constructors, and never share a
   mutable `CookieJar` or static `FlurlHttp.Clients` across tenants.
6. **Redact outbound logs and bound every byte.** Pair `RemoveAllLoggers` with
   `AddExtendedHttpClientLogging` (`RequestPathParameterRedactionMode.Strict`,
   `LogBody = false`), log `GetLeftPart(UriPartial.Path)` only in deprecation or
   error handlers, use low-cardinality route templates in metrics, and cap
   downloads/batches/paging loops explicitly.
7. **Dispose responses and keep tests deterministic.** Always `using`-dispose
   `HttpResponseMessage` and `IApiResponse<T>`. Test real pipelines with
   `StubHttpMessageHandler` / `Refit.Testing` `StubHttp`, `FakeTimeProvider`,
   `WebApplicationFactory` (`EphemeralDataProtectionProvider`), and pinned
   `Testcontainers` -- keeping `Polly.Simmy` chaos strictly off in Production.

## Capability Index

References are ordered from baseline (`00_`) through diagnostics/playbooks
(`11_`). Start with one file; load a companion only when crossing boundaries.

- [00_baseline_net8_to_net10.md](references/00_baseline_net8_to_net10.md): `.NET 8/9/10` version matrix, package licenses (incl. Polly BSD-3-Clause), Native AOT readiness, and client library comparison.
- [01_httpclientfactory_and_lifetimes.md](references/01_httpclientfactory_and_lifetimes.md): Typed/named clients, `SetHandlerLifetime`, `SocketsHttpHandler` tuning, HTTP/2 keep-alive, egress `WebProxy`/`BypassList`, streaming `ResponseHeadersRead`, linked CTS deadlines, and socket/captive-DI pitfalls.
- [02_delegating_handlers_logging_and_telemetry.md](references/02_delegating_handlers_logging_and_telemetry.md): Outer-to-inner handler ordering, `TryAddTransient`, per-request bearer auth, HTTPS service discovery, gRPC handler reuse, `AddExtendedHttpClientLogging` redaction, `AddHttpClientLatencyTelemetry`, `SetRequestMetadata`, and path-only logging.
- [03_polly_v8_and_standard_resilience.md](references/03_polly_v8_and_standard_resilience.md): Polly v8 `ResiliencePipelineBuilder` and DI pipelines, 5-layer standard handler, hedging, retry budgets, jitter + clamped `Retry-After`, circuit breaker/fallback/limiter, custom proactive/reactive strategies, Simmy chaos gating, and retry-storm diffs.
- [04_refit_declarative_aot_clients.md](references/04_refit_declarative_aot_clients.md): Source-generated AOT registration, `JsonSerializerContext` (incl. `.NET 10` `AllowDuplicateProperties = false`), routes/formatters/delimiters, headers/auth/buffering, NDJSON streaming, `[Multipart]`/`StreamPart`, `IApiResponse<T>` error discrimination, bounded paging, metrics tags, `StubHttp`, and analyzers.
- [05_flurl_http_and_safe_migration.md](references/05_flurl_http_and_safe_migration.md): Safe `Url` builder and SSRF checks, DI singleton `IFlurlClientCache` vs. static `FlurlHttp.Clients`, `UseSocketsHttpHandler` and `RedirectSettings`, streaming/bounded downloads, scoped `CookieSession`, custom `ISerializer`, `FlurlHttpException`, `HttpTest`, and `TryAdd`-race fixes.
- [06_restsharp_migration_and_hardening.md](references/06_restsharp_migration_and_hardening.md): RestSharp v107+ with `IHttpClientFactory`, explicit `UseSystemTextJson`, `MaxTimeout`, async OAuth2 hardening (fixing `.Result`), file upload/bounded download, `Interceptor` path-only logging, and migration to typed `HttpClient` or `Refit`.
- [07_api_versioning_deprecation_and_testing.md](references/07_api_versioning_deprecation_and_testing.md): `Asp.Versioning.Http`, RFC 8594 `Sunset`/`Link`, `DeprecationWarningHandler`, `WebApplicationFactory` + `EphemeralDataProtectionProvider`, `FakeTimeProvider` + `StubHttpMessageHandler`, `Testcontainers` + `Respawn` vs. SQLite, and negative-path test matrix.
- [08_architecture_decisions_and_adr.md](references/08_architecture_decisions_and_adr.md): Socratic intake questions, client/resilience/egress/testing decision matrix, anti-patterns to reject, and copyable MADR ADR + EARS template.
- [09_style_rules_and_antipatterns.md](references/09_style_rules_and_antipatterns.md): 16 normative RFC 2119 style rules, positive replacement table, and concise Bad-to-Good hardening diffs.
- [10_migration_pipeline_checklists.md](references/10_migration_pipeline_checklists.md): Six-phase migration workflow (`Discover -> Plan -> Implement -> Verify -> Hardening -> Sign-Off`), stop-gates (`GATE-1`--`GATE-3`), rollback checks, and sign-off template.
- [11_diagnostics_and_playbooks.md](references/11_diagnostics_and_playbooks.md): Runtime/build symptom-to-fix table and end-to-end task playbooks.

## Bundled Examples

- [examples/README.md](examples/README.md): Index of three original `.NET 8--10` MIT feature skeletons:
  - `sockets_typed_resilient_client/` -- Typed `HttpClient`, fresh `SocketsHttpHandler`, `AddExtendedHttpClientLogging`, outer retry -> inner HTTPS bearer handler, `DeprecationWarningHandler`, bounded batch & `ResponseHeadersRead` streaming.
  - `polly_v8_hedging_circuitbreaker/` -- Named Polly v8 pipeline with `TimeProvider`-clamped `Retry-After`, circuit breaker, concurrency limiter, idempotent hedging, non-prod Simmy chaos gate, and custom proactive timing strategy.
  - `refit_bearer_aot_client/` -- Source-generated Refit client, cloned `JsonSerializerOptions` + `JsonSerializerContext`, `IApiResponse<T>` discrimination, safe `ExceptionFactory`, bounded continuation paging, and `RefitMetricsTagsHandler`.

## Pre-Flight Checklist

- [ ] Target TFM is strictly `net8.0`, `net9.0`, or `net10.0` (no post-`.NET 10` previews).
- [ ] Every DI client returns a fresh `new SocketsHttpHandler` with `PooledConnectionLifetime` (1--5 min), `ConnectTimeout`, `UseCookies = false`, and `AllowAutoRedirect = false` on APIs.
- [ ] Zero `new HttpClient` allocations in request paths/loops and zero captured handler instances outside factory lambdas.
- [ ] Resilience (`AddStandardResilienceHandler`) is registered **before** (outside) auth/token-refresh/DPoP handlers.
- [ ] `DisableForUnsafeHttpMethods` is enabled (unless `Idempotency-Key` is enforced); hedging applies strictly to idempotent reads.
- [ ] `TotalRequestTimeout > AttemptTimeout * (MaxRetryAttempts + 1)` and `SamplingDuration >= 2 * AttemptTimeout`.
- [ ] Custom `Retry-After` reads `headers.RetryAfter` (`Delta`/`Date` via `TimeProvider`) and clamps to `<= 30s` (zero `int.Parse`).
- [ ] `ServiceDiscoveryOptions.AllowedSchemes = ["https"]`, bearer headers attach only to allowlisted HTTPS hosts on `HttpRequestMessage`, and dynamic `[HeaderCollection]` keys are allowlisted.
- [ ] `RemoveAllLoggers` pairs with `AddExtendedHttpClientLogging` (`Strict` path redaction, `LogBody = false`); deprecation/error logs emit `GetLeftPart(UriPartial.Path)` only.
- [ ] All `HttpResponseMessage` and `IApiResponse<T>` values are `using`-disposed; every client method forwards `CancellationToken` and enforces batch/download/page caps.
- [ ] `Polly.Simmy` chaos is hard-gated off in Production; test shortcuts live strictly inside `*.Tests`.
- [ ] Native AOT clients use source-generated `Refit` or typed `HttpClient` + `JsonSerializerContext` with zero `FallbackExplanation`, `IL2026`, or `IL3050` warnings.
- [ ] Unit/integration tests use `StubHttpMessageHandler` / `StubHttp`, `FakeTimeProvider`, `WebApplicationFactory` (`EphemeralDataProtectionProvider`), and pinned `Testcontainers` (zero `Task.Delay` or `DateTime.UtcNow`).
- [ ] Concrete types default to `internal sealed`, DTOs are immutable, and code has zero unflagged `null!`/`default!`/`!.`.
