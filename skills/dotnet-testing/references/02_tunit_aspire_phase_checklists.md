# Phase Checklists: TUnit, AwesomeAssertions, Verify & Aspire Testing Pipeline

## Contents

- [Phase 1: Discover](#phase-1-discover)
- [Phase 2: Plan](#phase-2-plan)
- [Phase 3: Implement](#phase-3-implement)
- [Phase 4: Aspire Isolated Smoke](#phase-4-aspire-isolated-smoke)
- [Phase 5: Slopwatch & Verify Gate](#phase-5-zero-shortcut check--verify-gate)
- [Phase 6: Sign-Off & Rollback Verification](#phase-6-sign-off--rollback-verification)

## Phase 1: Discover

- [ ] Target TFM confirmed within `.NET 8.0`, `.NET 9.0`, or `.NET 10.0` (zero post-.NET 10 targets).
- [ ] Existing test runner(s), `global.json` test-runner config (`Microsoft.Testing.Platform`), and test counts recorded as parity baseline.
- [ ] Assertion library licensing audited (`FluentAssertions` v8+ commercial risk vs. Apache-2.0 `AwesomeAssertions` / MIT `Shouldly`).
- [ ] Existing `Aspire` `AppHost` / `ServiceDefaults` projects and Docker/Aspire CLI availability checked (note: never run Docker/tests inside untrusted third-party reference checkouts).
- [ ] High-`CRAP` (`CC^2 * (1 - cov)^3 + CC`) functions identified for prioritized integration/snapshot testing.

## Phase 2: Plan

- [ ] **GATE-1** approved for test-runner migration (`TUnit`), assertion library switch (`AwesomeAssertions`/`Shouldly`), and `Aspire.Hosting.Testing` adoption.
- [ ] Migration scoped project-by-project with legacy test count parity required before deleting old packages.
- [ ] `Verify` snapshot scrubbing rules defined (GUIDs, timestamps, tokens, headers, machine paths).
- [ ] `aspire start --isolated` / `DistributedApplicationTestingBuilder` dynamic port & teardown strategy documented.
- [ ] Rollback branch/commit recorded prior to edits.

## Phase 3: Implement

- [ ] `TUnit` tests use `[Test]` + source-generated discovery (compatible with Native AOT / trimming where enabled).
- [ ] Assertions use `AwesomeAssertions` (Apache-2.0) or `Shouldly` (MIT) with clear failure messages.
- [ ] `Verify` snapshot tests register global scrubbers and reject raw secrets, tokens, or timestamps.
- [ ] `Aspire.Hosting.Testing` fixtures wait on explicit resource health notifications (never fixed `Task.Delay`!).
- [ ] Zero test-only auth/password shortcuts leaked into production `Program.cs` or `AppHost`.

## Phase 4: Aspire Isolated Smoke

- [ ] Retry counter tracked (max **3** fix cycles before escalating).
- [ ] Isolated topology booted cleanly (`aspire start --isolated` or `DistributedApplicationTestingBuilder`) with zero fixed host-port collisions.
- [ ] Smoke checks verify HTTP/gRPC readiness, `401`/`403` fail-closed authZ, and service-discovery connectivity over HTTPS.
- [ ] Isolated resources/containers torn down cleanly after run (confirmed zero orphaned containers/processes).

## Phase 5: Slopwatch & Verify Gate

- [ ] **C# hygiene gate**: Zero `null!` / `!.` suppressions (use `Option<T>`, `Result<T, E>`, `Try*`, `required init`, or `[]`); internal test classes/fixtures/AppHost helpers are `internal sealed` (`public` only for exported APIs); DTOs/snapshots are immutable (`sealed record`, `readonly record struct`, `IReadOnlyList<T>`); byte/string assertions avoid extra `.ToArray`/`Substring` allocations.
- [ ] Retry counter tracked (max **3** fix cycles before escalating).
- [ ] **Slopwatch check**: Zero newly added `[Skip]`/`Ignore` attributes to hide failing tests.
- [ ] **Slopwatch check**: Zero newly added `#pragma warning disable` / `<NoWarn>` hiding warnings or errors.
- [ ] **Slopwatch check**: Zero empty `catch {}` blocks swallowing exceptions in production or test code.
- [ ] **Slopwatch check**: Zero flaky `Task.Delay(...)` sleeps or ambient `DateTime.UtcNow` calls in unit tests.
- [ ] **Slopwatch check**: Zero commented-out/weakened assertions or unreviewed `*.verified.*` baselines (**GATE-2**).
- [ ] Full `dotnet test` suite passes with new test count `>=` legacy parity baseline.
- [ ] **GATE-3** approved before removing legacy runner packages or waiving any finding.

## Phase 6: Sign-Off & Rollback Verification

- [ ] Summary lists parity test counts (`legacy -> new`), verified OSS licenses, snapshot baselines approved, and high-`CRAP` coverage delta.
- [ ] Rollback branch/commit verified cleanly revertible.
- [ ] Pass 2 read-only review handed off to an independent read-only Pass 2 audit independent read-only Pass 2 audit.
