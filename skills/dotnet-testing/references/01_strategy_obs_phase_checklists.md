# Phase Checklists: Observability, FinOps & Production Readiness Pipeline

## Contents

- [Phase 1: Discover](#phase-1-discover)
- [Phase 2: Plan](#phase-2-plan)
- [Phase 3: Implement](#phase-3-implement)
- [Phase 4: Verify](#phase-4-verify)
- [Phase 5: Hardening](#phase-5-hardening)
- [Phase 6: Sign-Off & Rollback Verification](#phase-6-sign-off--rollback-verification)

## Phase 1: Discover

- [ ] Target TFM confirmed within `.NET 8.0`, `.NET 9.0`, or `.NET 10.0` (`DATAS` default in `.NET 9/10`; zero post-.NET 10).
- [ ] Existing OTel/APM config audited for `AlwaysOnSampler`, plaintext `http://` OTLP endpoints, and secret/PII span attributes.
- [ ] Existing `/healthz` probes audited for DB checks wired to Kubernetes `livenessProbe` or verbose internal output.
- [ ] Kubernetes manifests audited for `preStop` delay, `terminationGracePeriodSeconds`, and `HostOptions.ShutdownTimeout`.
- [ ] `ResponseCompressionOptions.EnableForHttps` checked across auth/HTML/API hosts.
- [ ] Test suite audited for `UseInMemoryDatabase`, `Task.Delay`, `DateTime.UtcNow`, skipped middleware/auth tests, and over-mocked/mixed TDD schools ().
- [ ] Missing `ArchUnitNET`, `BannedApiAnalyzers`, `VSTHRD*`, and `MA*` CI gates listed.

## Phase 2: Plan

- [ ] **GATE-1** approved for OTel sampling ratio, collector tail-sampling tier, or commercial APM licensing.
- [ ] **GATE-2** approved before enabling `EnableForHttps = true` or changing K8s probe paths/grace periods.
- [ ] Drain timing math verified: `terminationGracePeriodSeconds >= preStopSleep + HostOptions.ShutdownTimeout + safetyBuffer`.
- [ ] Integration test fixture plan chosen: pinned `Testcontainers` image tags (`ICollectionFixture` + `Respawn`/tx reset).
- [ ] Testing school policy explicit: Classical (`Chicago`) default; any `London`/`Reqnroll`/`CsCheck`/`Stryker .NET` suite isolated in separate folder/project.
- [ ] Cost estimate and rollback YAML snapshot recorded.

## Phase 3: Implement

- [ ] OTel uses `ParentBasedSampler(new TraceIdRatioBasedSampler(ratio))` driven by env var, TLS/mTLS OTLP endpoint, and `RecordException = false`.
- [ ] `/healthz/live` uses `Predicate = _ => false`; `/healthz/ready` filters `tags.Contains("ready")` with tight timeouts (e.g., 2s) and minimal status output.
- [ ] `HostOptions.ShutdownTimeout` configured to match K8s `preStop` + `terminationGracePeriodSeconds`.
- [ ] `.NET 8` workloads set `<GarbageCollectionAdaptationMode>1</GarbageCollectionAdaptationMode>` (`DATAS`; default on `.NET 9/10`).
- [ ] Response compression leaves `EnableForHttps = false` unless scoped strictly to non-secret public routes with `CompressionLevel.Fastest`.
- [ ] `WebApplicationFactory<Program>` tests swap real DBs via pinned `Testcontainers` (never `:latest`) and cover `401`/`403`/`400`/`422` over real HTTP.
- [ ] Unit tests inject `FakeTimeProvider` and stub `HttpMessageHandler.SendAsync`.
- [ ] `ArchUnitNET` enforces Clean/SOLID/namespace boundaries inside `dotnet test`.
- [ ] Roslyn gates (`BannedApiAnalyzers`, `VSTHRD002`/`100`/`110`, `MA0009`/`MA0040`/`MA0074`) enabled.
- [ ] Optional contract approval snapshots scrub dynamic IDs/timestamps/secrets.

## Phase 4: Verify

- [ ] Retry counter tracked (max **3** fix cycles before escalating).
- [ ] DB-blip simulation confirms `/healthz/live` stays `200` (no pod restart loop) while `/healthz/ready` returns `503`.
- [ ] Graceful shutdown drill confirms zero dropped in-flight HTTP/gRPC requests under `SIGTERM`.
- [ ] OTel trace inspection confirms W3C `traceparent` continuity and ZERO `Authorization`/cookie/email/token attributes.
- [ ] Shared `Testcontainers` suite passes in randomized/repeated order (zero state leakage).
- [ ] `dotnet test` runs `ArchUnitNET` and negative authZ/validation HTTP tests with zero `Task.Delay` flakiness.

## Phase 5: Hardening

- [ ] **C# hygiene gate**: Zero `null!` / `!.` suppressions in prod or test helpers (use `Option<T>`, `Result<T, E>`, `required init`, or `[]`); internal health checks/telemetry processors/fixtures are `internal sealed` (`public` only for exported APIs); DTOs/snapshots are immutable (`sealed record`, `init`, `IReadOnlyList<T>`); redaction/telemetry avoids extra string/byte copies (`ReadOnlySpan<char>`/`ReadOnlySpan<byte>`).
- [ ] Zero `AlwaysOnSampler` in production configs.
- [ ] Zero plaintext `http://` OTLP endpoints outside verified loopback/mTLS sidecar.
- [ ] Zero `EF Core InMemory` sole reliance for relational/transaction/RLS tests.
- [ ] Zero mixed `Chicago`/`London` mocking rules inside the same test project.
- [ ] **GATE-3** approved before production launch or flipping `ArchUnitNET`/`Stryker .NET` gates to blocking.

## Phase 6: Sign-Off & Rollback Verification

- [ ] Dashboards and alerts live for error rate, p99 latency, RSS/GC, OTLP drop rate, and readiness failures.
- [ ] `OTEL_SAMPLE_RATIO` kill-switch and previous K8s manifest verified for rapid rollback.
- [ ] Pass 2 read-only audit handed off to an independent read-only Pass 2 audit independent read-only Pass 2 audit.
- [ ] Final summary documents probe URLs, drain timings, sampling ratio, TFM (`<= .NET 10`), and CI gate status.
