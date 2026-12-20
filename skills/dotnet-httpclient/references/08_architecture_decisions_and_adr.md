# 08. Architecture Decisions, Trade-Off Matrix & ADR Template

Use this reference before designing outbound HTTP clients, resilience policies,
egress proxies, or integration test harnesses. Confirm Questions 1--6 and
record the approved ADR before writing implementation code.

## Contents

- [1. Socratic Intake Questions](#1-socratic-intake-questions)
- [2. Client, Resilience, Egress & Testing Decision Matrix](#2-client-resilience-egress--testing-decision-matrix)
- [3. Anti-Patterns to Reject Explicitly](#3-anti-patterns-to-reject-explicitly)
- [4. Copyable MADR ADR + EARS Template](#4-copyable-madr-adr--ears-template)

## 1. Socratic Intake Questions

1. **Host Model & AOT**: Is the client inside a long-lived ASP.NET Core /
   worker DI host, or a short-lived Native AOT CLI without DI?
2. **Client Abstraction**: Typed `HttpClient`, source-generated `Refit`, an
   existing non-AOT `Flurl.Http` codebase, or `RestSharp` v107+ migration?
3. **Resilience Policy**: Do `AddStandardResilienceHandler` defaults cover your
   timeouts, retries, and circuit breakers, or do you need custom Polly v8
   pipelines / clamped `Retry-After` / idempotent hedging?
4. **Egress Proxy & TLS**: Must traffic traverse a corporate outbound proxy
   (and could TLS-inspecting MITM proxies break mTLS or DPoP binding)?
5. **Chaos Testing Scope**: Will `Polly.Simmy` fault injection run strictly in
   staging/load-test behind authenticated `IChaosManager` flags?
6. **Integration Test Fidelity**: Does CI support Docker for shared
   `Testcontainers` + `Respawn`, or is local SQLite smoke-testing needed when
   SQL dialect parity is not under test?

Flag conflicts immediately (for example, `Flurl` reflection serialization
under `<PublishAot>true</PublishAot>`, hedging on mutating `POST` endpoints,
or MITM proxy breaking mTLS binding).

## 2. Client, Resilience, Egress & Testing Decision Matrix

| Option | Apply When | Do NOT Apply When | Key Risk | `.NET <= 10` Impact |
| --- | --- | --- | --- | --- |
| Typed `HttpClient` (`IHttpClientFactory`) | Standard DI services needing full control | Ad-hoc `new HttpClient` per request | Stale DNS if bypassing factory/lifetime | Built-in, AOT-safe |
| Source-gen `Refit` (DI factory) | Greenfield `.NET 8--10` declarative REST APIs | Dynamic runtime reflection interfaces | Requires interface-to-API parity tests | Native AOT friendly |
| Standalone `Refit` (`ForGenerated`) | Short-lived AOT CLIs / tests disposing `HttpClient` | Long-lived servers needing DNS rotation | Misses factory pooling & rotation | Clean `IDisposable` |
| `Flurl.Http` (`IFlurlClientCache`) | Existing non-AOT apps invested in fluent URLs | Native AOT, greenfield `.NET 10`, static `FlurlHttp` | `TryAdd` race / managed redirects | Avoid for greenfield AOT |
| `RestSharp` v107+ (factory-wrapped) | Existing RestSharp apps needing incremental hardening | New AOT services or unpooled `new RestClient` | `.Result` auth traps / unbounded downloads | Migrate incrementally |
| `AddStandardResilienceHandler` | Default outbound HTTP via `IHttpClientFactory` | Unparsed `Retry-After` or non-HTTP calls | Retry storms on unsafe `POST` | Built-in MIT |
| Custom Polly v8 pipeline | Non-HTTP calls or clamped `Retry-After` rules | Standard HTTP defaults suffice | Inverted timeout layers | BSD-3-Clause, AOT-safe |
| `AddStandardHedgingHandler` | Multi-endpoint idempotent `GET`/`HEAD` | Any mutating or billed-per-call API | Doubled tail traffic / duplicate writes | Built-in MIT |
| Explicit `WebProxy` + `BypassList` | Corporate egress proxy requirements | mTLS/DPoP through MITM TLS inspection | Hardcoded creds / broken cert binding | OS CA trust store |
| Staging chaos (`IChaosManager`) | Controlled staging/load-test drills | Unconditional prod enablement | Self-inflicted outage | Flag + authZ gated |
| `Testcontainers` + `Respawn` | CI integration tests needing SQL dialect parity | `:latest` tags; 1 container per test | Slow CI without `IClassFixture` | Pin exact image tag |
| In-memory SQLite | Fast local smoke tests without Docker | Postgres/SQL Server locks or migrations | False green on SQL dialect bugs | Quick fallback only |

## 3. Anti-Patterns to Reject Explicitly

- `[-]` Mutating `DefaultRequestHeaders` per request on a shared `HttpClient`.
- `[-]` Unbounded `int.Parse(Retry-After)` delays or retrying non-idempotent mutations blindly.
- `[-]` Accepting unvalidated user URLs (block `169.254.169.254`, private CIDRs, non-HTTPS schemes).
- `[-]` Static `FlurlHttp.Clients` global caches, sync-over-async `.Result` token fetches, or production chaos handlers.

## 4. Copyable MADR ADR + EARS Template

```markdown
# ADR-NNN: Outbound HTTP Client, Resilience & Testing Strategy

- **Status**: Proposed (awaiting sign-off)
- **Target Framework**: `.NET 8` | `.NET 9` | `.NET 10`
- **Host Model**: Generic Host / ASP.NET Core DI | Standalone AOT CLI

## Context & Decision Drivers

- Upstream APIs & idempotency guarantees: <fill>
- Latency / retry / total-timeout SLA: <fill>
- Egress proxy / mTLS / SSRF trust boundaries: <fill>
- CI Docker availability for `Testcontainers`: <fill>

## Considered Options

1. Typed `HttpClient` + `AddStandardResilienceHandler`
2. Source-generated `Refit` + `IHttpClientFactory`
3. Existing `Flurl.Http` via startup-configured `IFlurlClientCache` (non-AOT only)
4. Existing `RestSharp` v107+ wrapping `IHttpClientFactory`

## Decision & Trade-Offs

- **Chosen Option**: <option>
- **Why Not Alternatives**: <1-2 concise sentences>
- **Accepted Downsides**: <trade-off>

## Requirements (EARS + RFC 2119)

- **REQ-01 (Ubiquitous)**: All outbound calls MUST propagate `CancellationToken` and enforce finite per-attempt and total timeouts.
- **REQ-02 (Unwanted Behavior)**: IF an upstream returns `Retry-After` exceeding the configured cap, THEN the client MUST clamp or abort the retry instead of sleeping unboundedly.
- **REQ-03 (Unwanted Behavior)**: IF a target URL resolves to loopback, link-local (`169.254.169.254`), or disallowed private ranges, THEN the egress handler MUST reject the call.
- **REQ-04 (Where)**: WHERE chaos fault injection is configured, it MUST remain disabled outside staging/load-test environments.

## Sign-Off Gate

- [ ] Client abstraction, resilience caps, and proxy/TLS constraints confirmed.
- [ ] CI testing tier (`Testcontainers` vs. SQLite fallback) confirmed.
- [ ] Approved for implementation.
```
