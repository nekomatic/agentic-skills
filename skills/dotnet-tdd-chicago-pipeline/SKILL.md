---
name: dotnet-tdd-chicago-pipeline
description: >-
  Execute a gated 6-phase Classical (Chicago/Detroit) state-based TDD pipeline
  for .NET 8, 9, or 10 using real collaborators, WebApplicationFactory,
  Testcontainers, and FakeTimeProvider. USE FOR: Red-Green-Refactor cycles asserting
  observable state and HTTP/DB outcomes with minimal mocking at external I/O
  boundaries only. DO NOT USE FOR: Mockist outside-in interaction testing with
  NSubstitute interaction testing (mutually exclusive with state-based Classical TDD --
  install strictly one per repo), auto-revert TCR micro-steps, passive testing
  lookups, read-only test reviews, or .NET 11+ targets.
license: MIT
allowed-tools: Read Grep Glob Edit Write Bash
metadata:
  style: pipeline
  domain: observability-and-testing
  dotnet-target: "8.0-10.0"
  conflict-group: tdd-school
compatibility: Requires .NET 8, 9, or 10 SDK (max .NET 10). Testcontainers needs Docker in external CI. Mutually exclusive with mockist London TDD.
---

# Classical (Chicago/Detroit) TDD Pipeline (.NET <= 10)

**CONFLICT WARNING**: Mutually exclusive with mockist outside-in (London) TDD. Install
strictly **one** TDD school per repository or test profile so rules never
contradict.

Strict 6-phase gated **state-based Red-Green-Refactor** workflow anchored on
real in-process collaborators, `FakeTimeProvider`, `WebApplicationFactory`,
and pinned `Testcontainers` databases.

## Phase Flow

`1. Discover -> 2. Plan -> 3. Implement (Red-Green-Refactor) -> 4. Verify -> 5. Hardening -> 6. Sign-Off`

**Iron Law**: Do NOT write production code until a failing test has been
written and watched fail for the expected reason. See
[references/phase-checklists.md](references/phase-checklists.md) for complete
per-phase `[ ]` exit checklists.

| Phase | Core Activity | Exit Gate |
| --- | --- | --- |
| 1. Discover | Check repo for conflicting mockist outside-in TDD rules, map existing `Testcontainers`/`WebApplicationFactory` fixtures, `FakeTimeProvider`, and identify true external I/O boundaries vs. internal domain classes. | Confirm single TDD school + boundary list. |
| 2. Plan | List observable behaviors/invariants (happy, boundary, `401`/`403`, error states) ordered simplest-first; mock ONLY slow/external I/O boundaries. | **GATE-1** approved for schema/public-API scope. |
| 3. Implement | Run capped **Red -> Green -> Refactor** loop using REAL internal collaborators; assert final returned values, DB rows, or HTTP status/JSON state. | Every slice watched fail -> minimal green -> clean. |
| 4. Verify | Run full affected unit + `WebApplicationFactory` + `Testcontainers` + `ArchUnitNET` suite (supporting `xUnit` or `TUnit` + `AwesomeAssertions`); run a zero-shortcut check (zero `[Skip]`, `#pragma`, empty `catch`, `Task.Delay`). | Suite green; zero test shortcuts. |
| 5. Hardening | Inspect diff for tautological tests, accidental internal mocks, leaked test shortcuts in prod startup, or unpinned `:latest` container tags. | **GATE-2** / **GATE-3** cleared as needed. |
| 6. Sign-Off | Summarize behaviors proved, external boundaries stubbed, mutation/coverage notes (if run), rollback commit, and Pass 2 review (`testing & observability read only review checks`). | All items `[+]` or waived. |

## HITL Hard Stop-Gates

Stop immediately and obtain explicit human confirmation before:

| Gate | Trigger | Required Before Proceeding |
| --- | --- | --- |
| **GATE-1** (Conflict / Scope) | Repository already contains mockist outside-in TDD instructions or mockist-only conventions, OR feature requires breaking public contracts or schema changes. | Human chooses **one** school (`Chicago` vs. `London`) and confirms API/schema scope. |
| **GATE-2** (Test Infrastructure) | Adding `Testcontainers` Docker fixtures, `Respawn`, or `Stryker .NET` mutation ratchets to CI, or modifying shared `WebApplicationFactory` base classes. | CI Docker availability, runtime budget, and pinned container image tags approved. |
| **GATE-3** (Delete / Rewrite Tests) | Deleting or weakening existing passing tests to make a change turn green, or altering production auth/DB code solely to accommodate a test seam. | Explicit justification reviewed; test shortcuts kept strictly inside `*.Tests` assemblies. |

## Retry Caps & Rollback Protocol

- **Red->Green Cap**: Max **3** attempts per micro-slice to turn a single failing Red test Green. After 3 failed attempts, **STOP**, revert only the broken micro-slice draft (after checking `git status` so user work is never lost), and escalate with the failing assertion output.
- **Refactor Cap**: Max **2** refactor-and-retest cycles per green step; never change assertions during Refactor unless fixing an uncovered spec gap (**GATE-3**).
- **Iron Law Enforcement**: If production code was written before watching a test fail, stop, revert the premature production code (preserving user changes), write the failing test first, and re-run Red -> Green.

## Core .NET <= 10 Invariants

| Do (Classical / Chicago) | Never (Anti-Pattern) |
| --- | --- |
| Construct REAL domain collaborators (`new OrderCalculator(new LoyaltyDiscountPolicy)`) and assert final state/output (Best Practice). | Mock every internal class/policy with `NSubstitute`/`Moq` and assert internal call counts (Anti-Pattern). |
| Stub ONLY external I/O boundaries: `FakeTimeProvider`, stub `HttpMessageHandler`, or fake payment/email ports (Best Practice). | Call real `DateTime.UtcNow`, `Task.Delay`, or live external networks in unit tests (Anti-Pattern). |
| Test HTTP routing, authZ (`401`/`403`), validation (`400`/`422`), and SQL constraints via `WebApplicationFactory` + pinned `Testcontainers` (Best Practice). | Rely solely on `EF Core InMemory` or call controller methods directly skipping middleware (Anti-Pattern, Anti-Pattern). |
| Isolate test-only shortcuts (`EphemeralDataProtectionProvider`, relaxed Identity options) strictly inside `*.Tests` (Best Practice httpclient). | Leak test auth bypasses or password relaxations into production `Program.cs` (Anti-Pattern httpclient). |
| Keep `ArchUnitNET`, Roslyn CI gates, and zero-shortcut checks green using `AwesomeAssertions`/`Shouldly` on `xUnit` or `TUnit` (Best Practice). | Mix `Chicago` and `London` rules in one unit-test project, or bypass failures with `[Skip]`/`#pragma`/empty `catch` (Anti-Pattern). |

## Exit Criteria Reference

Execute every applicable check in [references/phase-checklists.md](references/phase-checklists.md) before advancing past each phase gate.

## Sign-Off & Escalation Template

```markdown
### Pipeline Summary: dotnet-tdd-chicago-pipeline  (conflict-group: tdd-school)
- Target TFM: net8.0 | net9.0 | net10.0
- Phase Reached: <1..6> | Status: [+] COMPLETE | [ ] AWAITING GATE-<1|2|3> | [-] ESCALATED
- Cycles Used: Red->Green <N>/3 | Refactor <N>/2
- Stop-Gates Cleared: GATE-1 [ ] GATE-2 [ ] GATE-3 [ ]
- External Boundaries Stubbed: <FakeTimeProvider, StubHttpMessageHandler, ...>
- Real Integration Verified: WebApplicationFactory [ ] Testcontainers [ ] ArchUnitNET [ ]
- Rollback Commit: <sha>
- Next Step: Run independent Pass 2 read-only audit against domain invariants
```
