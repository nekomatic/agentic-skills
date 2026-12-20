---
name: dotnet-tdd-london-pipeline
description: >-
  Execute a gated 6-phase Mockist (London/GOOS) outside-in TDD pipeline for .NET 8,
  9, or 10 using NSubstitute interaction tests at collaborator boundaries. USE FOR:
  outside-in Red-Green-Refactor cycles designing thin orchestrators, command
  handlers, and outbound adapter contracts where exact boundary calls (Received)
  must be verified. DO NOT USE FOR: Classical state-based TDD with real
  collaborators and Testcontainers (mutually exclusive with Classical state-based TDD
  -- install strictly one per repo), auto-revert TCR micro-steps, passive testing
  lookups, read-only test reviews, or .NET 11+ targets.
license: MIT
allowed-tools: Read Grep Glob Edit Write Bash
metadata:
  style: pipeline
  domain: observability-and-testing
  dotnet-target: "8.0-10.0"
  conflict-group: tdd-school
compatibility: Requires .NET 8, 9, or 10 SDK (max .NET 10) and NSubstitute in test project. Mutually exclusive with classical Chicago TDD.
---

# Mockist (London / GOOS) Outside-In TDD Pipeline (.NET <= 10)

**CONFLICT WARNING**: Mutually exclusive with classical state-based (Chicago) TDD. Install
strictly **one** TDD school per repository or test profile so rules never
contradict. Reserve outside-in interaction mocking primarily for
**thin orchestrators and outbound adapters** -- pair with real
contract/integration verification before shipping.

## Phase Flow

`1. Discover -> 2. Plan -> 3. Implement (Outside-In R-G-R) -> 4. Verify -> 5. Hardening -> 6. Sign-Off`

**Iron Law**: Do NOT implement an orchestrator or collaborator until an
outside-in failing interaction/contract test has been watched fail first. See
[references/phase-checklists.md](references/phase-checklists.md) for complete
per-phase `[ ]` exit checklists.

| Phase | Core Activity | Exit Gate |
| --- | --- | --- |
| 1. Discover | Check repo for conflicting classical state-based TDD rules, verify `NSubstitute` setup, identify entry-point orchestrator + immediate collaborator roles, and check contract-drift risks. | Confirm single TDD school + collaborator graph. |
| 2. Plan | Define narrow port interfaces (ISP), exact expected interaction contracts (arguments, call counts, `CancellationToken`, ordering), and failure/retry paths. | **GATE-1** approved for new port interfaces/scope. |
| 3. Implement | Work **outside-in**: Red interaction test (`Substitute.For`) -> minimal Green handler -> Refactor -> recurse inward to concrete adapters. | Every role watched fail -> minimal green -> clean. |
| 4. Verify | Run `NSubstitute` + `AwesomeAssertions` unit interaction suite, real boundary/contract check, `ArchUnitNET`, and zero-shortcut check (zero `[Skip]`, `#pragma`, empty `catch`, `Task.Delay`). | Unit + contract + zero-shortcut checks green. |
| 5. Hardening | Audit for brittle call-count assertions on pure value objects, unverified `Arg.Any` over-use, missed `DidNotReceive` security paths, and mock drift. | **GATE-2** / **GATE-3** cleared as needed. |
| 6. Sign-Off | List verified collaborator contracts, contract-test coverage preventing mock drift, rollback commit, and Pass 2 review (`testing & observability read only review checks`). | All items `[+]` or waived. |

## HITL Hard Stop-Gates

Stop immediately and obtain explicit human confirmation before:

| Gate | Trigger | Required Before Proceeding |
| --- | --- | --- |
| **GATE-1** (Conflict / Speculative Ports) | Repository already uses classical state-based TDD rules, OR outside-in design would create single-use pass-through interfaces around trivial CRUD (Anti-Pattern). | Human chooses **one** school (`London` vs. `Chicago`) and confirms new port interfaces earn their keep. |
| **GATE-2** (Contract Verification Gap) | Shipping mocked interaction tests for a DB, auth policy, or payment gateway with **zero** matching real adapter/contract test (Anti-Pattern). | Either add real boundary/contract verification or record explicit waiver from human owner. |
| **GATE-3** (Delete / Loosen Assertions) | Deleting or relaxing `Received(1)` / `DidNotReceive` assertions solely to silence refactoring breakage, or modifying production interfaces just for mocking. | Explicit review confirming contract semantics remain enforced. |

## Retry Caps & Rollback Protocol

- **Red->Green Cap**: Max **3** attempts per outside-in slice to turn a single failing interaction test Green. After 3 failed attempts, **STOP** and escalate with the actual vs. expected received-calls trace.
- **Refactor Cap**: Max **2** refactor-and-retest cycles per green slice. If a refactor repeatedly breaks brittle mock expectations, reconsider whether the class should be a pure state-tested core instead of an interaction-mocked service.
- **Iron Law Enforcement**: Never write concrete orchestrator code before watching the outer failing test run.

## Core .NET <= 10 Invariants

| Do (Mockist / London) | Never (Anti-Pattern) |
| --- | --- |
| Use `NSubstitute` (`Substitute.For`) on narrow role/port interfaces for thin orchestrators and outbound adapters (Trade-Off). | Mock concrete classes, BCL primitives, `DbContext` internals, or pure value objects/calculators (Anti-Pattern). |
| Assert exact meaningful boundary contracts (`Received(1)`, `DidNotReceive` on auth/validation failure, matching `CancellationToken`) (Trade-Off). | Spam `Arg.Any` everywhere (hides wrong IDs/amounts) or assert private helper call ordering. |
| Inject `TimeProvider` (`FakeTimeProvider`) instead of mocking static time (Best Practice). | Call `DateTime.UtcNow` or `Task.Delay` inside mocked orchestrator tests (Anti-Pattern). |
| Pair every mocked port contract with at least one real adapter/contract/HTTP-pipeline check so mocks cannot drift stale (Best Practice, Anti-Pattern). | Ship mock-only green suites that skip real routing, authZ, or SQL translation (Anti-Pattern, Anti-Pattern). |
| Enforce `ArchUnitNET` inward port dependencies and Roslyn CI gates (Best Practice, Best Practice). | Mix `Chicago` and `London` rules in one unit-test project (Anti-Pattern). |
| Pair `NSubstitute` with `AwesomeAssertions` (Apache-2.0) / `Shouldly` and run zero-shortcut checks (Best Practice). | Suppress red tests with `[Skip]`, `#pragma`, empty `catch`, or `Task.Delay`. |

## Exit Criteria Reference

Execute every applicable check in [references/phase-checklists.md](references/phase-checklists.md) before advancing past each phase gate.

## Sign-Off & Escalation Template

```markdown
### Pipeline Summary: dotnet-tdd-london-pipeline  (conflict-group: tdd-school)
- Target TFM: net8.0 | net9.0 | net10.0
- Phase Reached: <1..6> | Status: [+] COMPLETE | [ ] AWAITING GATE-<1|2|3> | [-] ESCALATED
- Cycles Used: Red->Green <N>/3 | Refactor <N>/2
- Stop-Gates Cleared: GATE-1 [ ] GATE-2 [ ] GATE-3 [ ]
- Ports Mocked (NSubstitute): <list>
- Matching Real Contract / Adapter Tests: <list or GATE-2 waiver>
- Rollback Commit: <sha>
- Next Step: Run independent Pass 2 read-only audit against domain invariants
```
