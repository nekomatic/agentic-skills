# Phase Checklists: Classical (Chicago/Detroit) TDD Pipeline

## Contents

- [Phase 1: Discover](#phase-1-discover)
- [Phase 2: Plan](#phase-2-plan)
- [Phase 3: Implement (Red-Green-Refactor)](#phase-3-implement-red-green-refactor)
- [Phase 4: Verify](#phase-4-verify)
- [Phase 5: Hardening](#phase-5-hardening)
- [Phase 6: Sign-Off & Rollback Verification](#phase-6-sign-off--rollback-verification)

## Phase 1: Discover

- [ ] Target TFM confirmed within `.NET 8.0`, `.NET 9.0`, or `.NET 10.0` (zero post-.NET 10 targets).
- [ ] **Conflict check**: Confirmed mockist outside-in TDD is NOT simultaneously installed/active for this project.
- [ ] Existing `WebApplicationFactory<Program>`, `Testcontainers`, `Respawn`, and `FakeTimeProvider` helpers cataloged.
- [ ] Internal pure domain collaborators separated from true external I/O boundaries (DB, HTTP, broker, clock, filesystem).
- [ ] Existing `EF Core InMemory`, `Task.Delay`, `DateTime.UtcNow`, and over-mocked domain tests flagged.

## Phase 2: Plan

- [ ] **GATE-1** cleared if any conflicting `London`/mockist instruction or breaking contract change exists.
- [ ] **GATE-2** approved before adding Docker `Testcontainers`, `Respawn`, or `Stryker .NET` CI steps.
- [ ] Behavior checklist drafted from simplest happy path -> edge/boundary -> invalid/unauthorized (`400`/`401`/`403`/`422`) -> persistence/transaction cases.
- [ ] Mock/stub allowlist restricted strictly to external I/O boundaries (`FakeTimeProvider`, stub `HttpMessageHandler`, external payment/mail gateway).
- [ ] Container reuse/reset strategy defined (`ICollectionFixture` + `Respawn` or unique IDs per test, pinned image tag, never `:latest`).

## Phase 3: Implement (Red-Green-Refactor)

- [ ] **Red**: Wrote ONE focused failing test asserting observable state/output using real collaborators.
- [ ] **Red Watched Fail**: Executed test and confirmed it failed for the expected behavioral reason (not a typo or compile accident).
- [ ] **Green**: Wrote minimal production code to pass the failing test (max **3** attempts before escalating).
- [ ] **Refactor**: Cleaned duplication/naming while keeping behavior green (max **2** cycles); internal refactors did NOT break existing state assertions.
- [ ] Time-dependent logic injects `TimeProvider` and advances `FakeTimeProvider` (zero `Task.Delay`).
- [ ] Outbound HTTP tests intercept at `HttpMessageHandler.SendAsync` (never mocking non-virtual `HttpClient` internals).
- [ ] Integration slices boot `WebApplicationFactory<Program>` with `EphemeralDataProtectionProvider` and real containerized DB.
- [ ] Negative security tests verify `401`/`403` and cross-tenant IDOR rejection over real HTTP.

## Phase 4: Verify

- [ ] Full affected unit + integration + `ArchUnitNET` suite passes cleanly.
- [ ] Repeated/randomized test run confirms zero order-dependent DB leakage across `ICollectionFixture` reuse.
- [ ] Roslyn CI gates (`BannedApiAnalyzers`, `VSTHRD*`, `MA0009`/`MA0040`/`MA0074`) stay clean.
- [ ] `TUnit` (source-generated, AOT-friendly) and Apache-2.0 `AwesomeAssertions` (or MIT `Shouldly`) pass cleanly when adopted -- zero unapproved commercial `FluentAssertions` v8+.
- [ ] **Zero-shortcut check**: Zero newly added `[Skip]`/`Ignore`, `#pragma warning disable`, empty `catch {}`, `Task.Delay`, or weakened assertions in the diff.
- [ ] Zero `EF Core InMemory` reliance for SQL constraints, unique indexes, transactions, or RLS.
- [ ] Optional `Stryker .NET` differential mutation check run on changed critical domain files (if approved in **GATE-2**).

## Phase 5: Hardening

- [ ] **C# hygiene gate**: Zero `null!` / `!.` suppressions in prod or test code (prefer `Option<T>`, `Result<T, E>`, `ErrorOr<T>`, `Try*`, `required init`, or `[]`); internal services/test fixtures are `internal sealed` (`public` only for exported contracts); domain DTOs/value objects are immutable (`sealed record`, `readonly record struct`, `ImmutableArray<T>`); buffer-handling slices use `Span<T>`/`ReadOnlySpan<T>` without extra `.ToArray`/`Substring` copies.
- [ ] **GATE-3** approved if any existing test was deleted or weakened.
- [ ] Zero internal domain mocks (`NSubstitute`/`Moq`) asserting private call counts crept into the diff.
- [ ] Zero test-only password relaxations, `EphemeralDataProtectionProvider`, or fake token minters leaked into production `Program.cs`.
- [ ] Container tags pinned explicitly (never `:latest`).

## Phase 6: Sign-Off & Rollback Verification

- [ ] Summary lists every proved behavior, every stubbed external boundary, and any deferred edge cases.
- [ ] Atomic rollback commit noted before merging.
- [ ] Pass 2 read-only test audit handed off to an independent reviewer.
