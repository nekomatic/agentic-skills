# Observability, Ops & Testing Audit Rubric (`.NET 8--10`)

Distilled from cross-source engineering best practices and official documentation.

## Contents

- [1. OpenTelemetry, FinOps, Health Probes & Shutdown](#1-opentelemetry-finops-health-probes--shutdown)
- [2. Testing Pyramid, TDD Schools & Architecture Tests](#2-testing-pyramid-tdd-schools--architecture-tests)
- [3. Conditional Boundary Checks](#3-conditional-boundary-checks)
- [4. Pass 2 False-Positive Filter Checklist](#4-pass-2-false-positive-filter-checklist)

## 1. OpenTelemetry, FinOps, Health Probes & Shutdown

| Category | Severity | Anti-Pattern | Pass 2 Verification | Recommended Fix |
| --- | --- | --- | --- | --- |
| Anti-Pattern | `CONCERNS` | `SetSampler(new AlwaysOnSampler)` in production services | Check `IsDevelopment` or low-volume internal tooling context | `ParentBasedSampler(new TraceIdRatioBasedSampler(0.05))` or collector tail-based sampling |
| Anti-Pattern | `BLOCK` | Plaintext `http://collector:4317` over untrusted network, or tagging spans with `Authorization`, raw query strings, emails, or tokens | Confirm whether sidecar runs on loopback/mTLS mesh | TLS/mTLS `https://` OTLP endpoint + strict attribute allowlist / redaction |
| Anti-Pattern | `BLOCK` | Kubernetes `livenessProbe` wired to an endpoint querying Postgres/Redis/brokers | Inspect both `Program.cs` `MapHealthChecks` and K8s manifests | `/healthz/live` (`Predicate = _ => false`) + `/healthz/ready` (`tags.Contains("ready")`) |
| Anti-Pattern | `CONCERNS` | Global `ResponseCompressionOptions.EnableForHttps = true` on endpoints returning CSRF/secrets/reflected input (`BREACH`), or missing `preStop` / `HostOptions.ShutdownTimeout` tuning | Check whether routes contain secrets/reflected inputs and inspect deploy grace period | Keep `EnableForHttps = false` by default; align `preStop` sleep + `ShutdownTimeout` + `terminationGracePeriodSeconds` |

## 2. Testing Pyramid, TDD Schools & Architecture Tests

| Category | Severity | Anti-Pattern | Pass 2 Verification | Recommended Fix |
| --- | --- | --- | --- | --- |
| Anti-Pattern | `CONCERNS` | `UseInMemoryDatabase` in `WebApplicationFactory` integration tests, or `Task.Delay(5s)` / `DateTime.UtcNow` inside unit tests | Confirm whether test asserts constraints, transactions, SQL translation, or expiry logic | `Testcontainers` real DB (shared fixture + `Respawn`) and `TimeProvider` / `FakeTimeProvider.Advance(...)` |
| Anti-Pattern | `CONCERNS` | Invoking controller/endpoint methods directly in unit tests while skipping HTTP routing, model binding, filters, CORS, and authZ | Check if complementary `WebApplicationFactory` tests exist for the same route | Drive endpoint assertions through `WebApplicationFactory<Program>.CreateClient` |
| Anti-Pattern | `CONCERNS` | Over-mocking every internal service/policy with `NSubstitute`/`Moq` and asserting exact call counts inside domain tests, **or** mixing opposing `Chicago` ("real collaborators") and `London` ("mock every collaborator") rules in one suite/skill | Distinguish true external I/O boundary mocks (payment/email/SMS) from internal domain mocks | Default to Classical (`Chicago`) state-based tests against real collaborators; keep any opt-in `London` adapter tests explicitly scoped |
| Anti-Pattern | `CONCERNS` | Documenting Clean/Hexagonal/layer rules solely in docs/wikis with no automated test | Search test projects for `ArchUnitNET` or NetArchTest | Add executable `ArchUnitNET` dependency assertions in CI |

### Minimal Bad -> Good Diff (Original `.NET 10` Probe Split + Chicago State Test)

```diff
- app.MapHealthChecks("/health"); // Wired to both liveness and readiness!
+ app.MapHealthChecks("/healthz/live", new() { Predicate = _ => false });
+ app.MapHealthChecks("/healthz/ready", new() { Predicate = c => c.Tags.Contains("ready") });
```

## 3. Conditional Boundary Checks

- **Shared `Testcontainers` Fixtures**: Flag `CONCERNS` if tests share a container without per-test cleanup (`Respawn`, unique IDs, or transaction rollback).
- **Snapshot / Public API Tests**: Flag `INFO` if dynamic IDs/timestamps/secrets are not scrubbed before snapshot comparison.
- **Specialized Testing Schools (`London`, `Reqnroll`, `FsCheck`/`CsCheck`, `Stryker .NET`, `TCR`)**: Flag `CONCERNS` if `TCR` auto-revert is forced on multi-file refactors or `Stryker .NET` runs globally on huge repos instead of changed files.

## 4. Pass 2 False-Positive Filter Checklist

- `[ ]` Confirm mocks in unit tests actually replace *internal* domain classes (not external HTTP/SMTP/payment gateways) before filing.
- `[ ]` Confirm `AlwaysOnSampler` is NOT strictly inside `IsDevelopment` before filing.
- `[ ]` Confirm `http://localhost:4317` is NOT an in-pod mTLS sidecar before filing.
- `[ ]` Confirm integration tests don't already cover routes before flagging direct controller unit tests.
