# SDD Maturity Tiers & `Spec-Kit` Phased Pipeline

Not every repository needs the same specification permanence. Select the
lightest Spec-Driven Development (SDD) tier that matches change risk and
maintenance horizon.

## Three SDD Maturity Tiers

| Tier | Spec Lifecycle Post-Merge | Best Fit | Maintenance Cost | Primary Risk |
| --- | --- | --- | --- | --- |
| Spec-First | Drafted before coding; archived or deleted after merge | One-off features, prototypes, small agile teams | Low | Spec drifts from future code edits |
| Spec-Anchored | Kept updated alongside code (`specs/{feat}/`) | Long-lived products, regulated/multi-team systems | Medium | Requires PR discipline to prevent stale specs |
| Spec-As-Source | Code treated purely as generated output from specs | Narrow DSLs, schemas, strict codegen pipelines | High (tooling) | Regeneration churn & human hotfix divergence |

### Selection Rules

- Choose **Spec-First** when code and tests become authoritative truth after merge.
- Choose **Spec-Anchored** when cross-team contracts, compliance auditability, or
  recurring AI feature work require living requirements synced with code.
- Choose **Spec-As-Source** **only** when deterministic generators exist
  (OpenAPI, Protobuf, schema compilers) -- never treat unconstrained LLM output
  as a deterministic compiler over hand-maintained logic.
- Record the chosen tier in root `AGENTS.md` and never impose Spec-Anchored
  ceremony on disposable spikes or one-line typo fixes.

## `Spec-Kit` Seven-Phase Flow

| Phase | Primary Artifact | Mode / Constraint | Stop Gate |
| --- | --- | --- | --- |
| `constitution` | `.specify/memory/constitution.md` | SemVer principles; zero feature coding | Governance review |
| `specify` | `specs/{feat}/spec.md` | Prioritized stories (`P1..P3`), `Given/When/Then`, `SC-###`, `[NEEDS CLARIFICATION]` | `review-spec` gate |
| `clarify` | Updated `spec.md` | 9-category scan; **cap at `<= 5` targeted questions** | Answers folded into spec |
| `plan` | `specs/{feat}/plan.md` | Architecture, contracts, constraints | Feeds `tasks` |
| `tasks` | `specs/{feat}/tasks.md` | `[ID] [P?] [Story] Description` + exact paths | Setup -> Foundational -> Stories |
| `analyze` | Consistency report | **Strictly read-only**; constitution conflicts = `CRITICAL` | `review-plan` gate |
| `implement` | Code + tests | Execute after gates approve; independent reviewer checks | Fresh verification proof |

### Nine `clarify` Scan Categories

Scope, Data Model, UX, Non-Functional Requirements, Integrations, Edge Cases,
Constraints, Terminology, and Completion Signals.

### Minimal Task Line Syntax

```markdown
- [ ] T001 Setup shared error contract in `src/errors.py` (blocking)
- [ ] T002 [P] [P1] Add parser module in `src/parser.py`
- [ ] T003 [P] [P1] Add parser unit tests in `tests/test_parser.py`
- [ ] T004 [P2] Wire CLI command in `src/cli.py` (depends on T002)
```

## Checklist

- [+] Document the chosen SDD tier in root `AGENTS.md`.
- [+] Tag parallel tasks `[P]` only when touched file sets are strictly disjoint.
- [+] Run `analyze` read-only before invoking any write tools in `implement`.
- [-] Never silently alter constitution principles just to justify a conflicting plan.
