# ADRs (`MADR`), `EARS` Specifications & Phased Refactoring

## Contents

- [1. `MADR` / ADR Template & `RFC 2119` Rules](#1-madr--adr-template--rfc-2119-rules)
- [2. `EARS` Requirements Syntax](#2-ears-requirements-syntax)
- [3. Six-Phase Incremental Refactoring Pipeline](#3-six-phase-incremental-refactoring-pipeline)
- [4. Anti-Patterns & Checklist](#4-anti-patterns--checklist)

## 1. `MADR` / ADR Template & `RFC 2119` Rules

Use lightweight `MADR` ADRs for high-blast-radius, multi-team, licensing, or
hard-to-reverse decisions (do not write full essays for trivial patch bumps).

```markdown
# ADR-NNN: [Concise Decision Title]

- **Status**: Proposed (change to Accepted only on sign-off)
- **Date**: YYYY-MM-DD
- **Target Scope**: .NET 8 | .NET 9 | .NET 10

## Context & Problem Statement
Concrete engineering problem and why a decision is needed now.

## Decision Drivers
- Measurable driver 1 (e.g., Native AOT cold start < 150 ms)
- Security/license driver 2 (e.g., MIT/Apache-2.0 only; zero static secrets)
- Ops/team driver 3 (e.g., <= 2-person on-call burden)

## Considered Options
1. Option A -- built-in .NET default
2. Option B -- alternative library/pattern
3. Option C -- keep current / defer

## Decision Outcome
- Chosen Option: <Option X>, matching <key drivers>.
- Rejected Options: <Option Y> rejected because <reason>.
- Accepted Consequences:
  - [+] positive outcome
  - [-] accepted trade-off / follow-up cost

## Normative Constraints (RFC 2119)
- Implementations MUST <non-negotiable invariant>.
- Implementations MUST NOT <prohibited pattern>.
- Teams SHOULD <default with documented exception path>.
```

`RFC 2119` discipline:
- `MUST` / `MUST NOT`: Security, data-loss, AOT, or protocol invariants.
- `SHOULD` / `SHOULD NOT`: Recommended defaults with documented exception path.
- `MAY`: Truly optional alternatives.
- Never mix casual lowercase "must/should" with formal normative requirements,
  and always list **rejected options** so teams do not re-litigate later.

## 2. `EARS` Requirements Syntax

Convert vague goals into single, testable, unit-bound clauses before coding:

| Pattern | Keyword | Template | `.NET <= 10` Example |
| --- | --- | --- | --- |
| Ubiquitous | *(none)* | The `<system>` MUST `<invariant>`. | The API MUST emit RFC 9457 `ProblemDetails` on all errors. |
| Event-Driven | `WHEN` | WHEN `<trigger>`, the `<system>` MUST `<response>`. | WHEN an expired JWT arrives, the API MUST return HTTP `401`. |
| State-Driven | `WHILE` | WHILE `<state>`, the `<system>` MUST `<behavior>`. | WHILE the circuit breaker is open, calls MUST fail fast without hitting upstream. |
| Optional Feature | `WHERE` | WHERE `<feature>`, the `<system>` MUST `<behavior>`. | WHERE L2 Redis is enabled, `HybridCache` MUST cap payload at `1 MiB`. |
| Unwanted Behavior | `IF...THEN` | IF `<fault>`, THEN the `<system>` MUST `<safe action>`. | IF upload size exceeds `4 MiB`, THEN the endpoint MUST return HTTP `413`. |
| Complex | `WHERE -> WHILE -> WHEN` | Combine strictly in order. | WHERE caching is on, WHILE degraded, WHEN a miss occurs, the API MUST serve stale data up to `60s`. |

Quality rules:
- One testable behavior per ID (`REQ-01`, `REQ-02`). Split chained `"and"` clauses.
- Replace vague words (`"fast"`, `"large"`, `"gracefully"`, `"appropriate"`)
  with numeric units (`p99 <= 150 ms`, `> 4 MiB`, exact HTTP status code).
- Flag missing SLAs or limits explicitly as `<TBD>` for sign-off before coding.

## 3. Six-Phase Incremental Refactoring Pipeline

1. **Phase 1 -- Baseline & Characterization**: Record target TFM (`net8.0--10.0`),
   license constraints, and failing/passing baseline. Add golden characterization
   tests capturing current behavior *before* moving code.
2. **Phase 2 -- Boundary & Hygiene Pass**: Add CPM (`Directory.Packages.props`),
   `.slnx`, `<Nullable>enable</Nullable>`, and remove dead code without changing
   observable behavior.
3. **Phase 3 -- Extract Pure Core & Value Objects**: Isolate pure calculations
   behind explicit inputs/timestamps; introduce `Vogen` or `readonly record struct`
   parsing at edges and `ErrorOr`/`Dunet` outcomes.
4. **Phase 4 -- Replace Runtime Magic**: Migrate reflection mappers to `Mapperly`,
   manual factories to Keyed DI, `Scrutor.Scan` to explicit `Decorate` or
   `Pure.DI`, and `DateTime.Now`/`UtcNow` to `TimeProvider`/`IClock`.
5. **Phase 5 -- Harden & Verify**: Add `Ordinal*`/`InvariantCulture`, bounded
   `HybridCache` caps, cancellation propagation, and `ArchUnitNET` boundary tests.
   Run an independent read-only Pass 2 audit on the diff.
6. **Phase 6 -- Sign-Off & Rollback Check**: Verify alerts/telemetry, retain
   compatibility gates until in-flight state drains, and confirm each commit
   is atomically revertible.

## 4. Anti-Patterns & Checklist

- [ ] ADR records rejected alternatives and accepted downsides explicitly.
- [ ] `EARS` clauses use one behavior per ID, strict clause order, and numeric units.
- [ ] Refactoring starts with golden characterization tests and proceeds in small revertible steps.
- [ ] No speculative rewrites mixing feature additions with structural refactors in one commit.
