# Phase Checklists: Mockist (London / GOOS) Outside-In TDD Pipeline

## Contents

- [Phase 1: Discover](#phase-1-discover)
- [Phase 2: Plan](#phase-2-plan)
- [Phase 3: Implement (Outside-In R-G-R)](#phase-3-implement-outside-in-r-g-r)
- [Phase 4: Verify](#phase-4-verify)
- [Phase 5: Hardening](#phase-5-hardening)
- [Phase 6: Sign-Off & Rollback Verification](#phase-6-sign-off--rollback-verification)

## Phase 1: Discover

- [ ] Target TFM confirmed within `.NET 8.0`, `.NET 9.0`, or `.NET 10.0` (zero post-.NET 10 targets).
- [ ] **Conflict check**: Confirmed classical state-based TDD is NOT simultaneously installed/active for this project.
- [ ] Verified `NSubstitute` is present and aligned with project conventions (do not mix multiple mocking libraries).
- [ ] Entry-point orchestrator and immediate external/collaborator roles mapped cleanly (outside-in boundary).
- [ ] Pure calculation/value-object helpers identified (warn if interaction mocking would over-couple them).
- [ ] Matching contract/integration test locations identified to prevent false-green mock drift.

## Phase 2: Plan

- [ ] **GATE-1** cleared if any conflicting `Chicago` instruction or speculative single-use port interface would be introduced.
- [ ] Narrow ISP port interfaces defined (only methods the orchestrator actually requires).
- [ ] Interaction matrix drafted: happy path (`Received(1)` with exact values), failure/unauthorized path (`DidNotReceive` on side-effect port), timeout/cancellation (`CancellationToken` forwarded), and exception/error mapping.
- [ ] **GATE-2** plan confirmed for how each mocked port's real implementation will be verified (contract test / adapter test / `WebApplicationFactory`).

## Phase 3: Implement (Outside-In R-G-R)

- [ ] **Red**: Wrote ONE failing outside-in test using `Substitute.For<TPort>` verifying exact collaborator contract.
- [ ] **Red Watched Fail**: Executed test and confirmed failure reflects missing orchestrator behavior (not setup typo).
- [ ] **Green**: Wrote minimal orchestrator implementation delegating through ports (max **3** attempts before escalating).
- [ ] **Refactor**: Extracted clean helpers/naming without breaking contract assertions (max **2** cycles).
- [ ] Negative security/validation paths explicitly assert side-effect ports `DidNotReceive` calls when guard fails.
- [ ] `CancellationToken` forwarding asserted where async ports accept tokens (`MA0040`).
- [ ] Time-sensitive logic injects `TimeProvider` / `FakeTimeProvider` (zero `Task.Delay`).
- [ ] Recurred inward to implement and verify each newly discovered concrete adapter port.

## Phase 4: Verify

- [ ] Unit interaction suite passes cleanly with zero `Task.Delay` or ambient wall-clock calls.
- [ ] Real adapter/contract tests confirm mocked port signatures, error codes, and JSON/SQL behavior match actual implementations (**GATE-2**).
- [ ] `ArchUnitNET` confirms ports live inward with no infrastructure leakage.
- [ ] Roslyn gates (`BannedApiAnalyzers`, `VSTHRD*`, `MA0009`/`MA0040`/`MA0074`) stay clean.
- [ ] Assertions use Apache-2.0 `AwesomeAssertions` (or MIT `Shouldly`) alongside `NSubstitute` -- zero unapproved commercial `FluentAssertions` v8+.
- [ ] **Zero-shortcut check**: Zero newly added `[Skip]`/`Ignore`, `#pragma warning disable`, empty `catch {}`, `Task.Delay`, or weakened `Received`/`DidNotReceive` assertions.

## Phase 5: Hardening

- [ ] **C# hygiene gate**: Zero `null!` / `!.` suppressions in prod or test code (prefer `Option<T>`, `Result<T, E>`, `ErrorOr<T>`, `Try*`, `required init`, or `[]`); internal orchestrators/adapters/test helpers are `internal sealed` (`public` only for exported port interfaces/contracts); DTOs/commands are immutable (`sealed record`, `readonly record struct`, `IReadOnlyList<T>`).
- [ ] **GATE-3** approved if any `Received(1)` / `DidNotReceive` assertion was removed or loosened.
- [ ] Zero mocks of `DbContext` internals, concrete DTOs, `HttpClient` non-virtual methods, or static types.
- [ ] `Arg.Any<T>` replaced with exact predicates (`Arg.Is<T>(...)`) on security/amount/tenant-sensitive arguments.
- [ ] Zero test-only shortcuts leaked into production `Program.cs`.

## Phase 6: Sign-Off & Rollback Verification

- [ ] Summary lists every mocked port contract, its matching real contract/adapter test, and any waived verification gap.
- [ ] Atomic rollback commit noted before merging.
- [ ] Pass 2 read-only test audit handed off to an independent reviewer.
