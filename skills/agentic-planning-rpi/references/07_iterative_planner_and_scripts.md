# Iterative Planner State Machine & Bundled Scripts

## Contents

- [Five-State Iterative Machine](#five-state-iterative-machine)
- [Blast-Radius Tiers & Complexity Control](#blast-radius-tiers--complexity-control)
- [Decision Anchoring, Pre-Mortems & Root-Cause Methods](#decision-anchoring-pre-mortems--root-cause-methods)
- [Bundled Helper Scripts (`scripts/`)](#bundled-helper-scripts-scripts)
- [Checklist](#checklist)

For complex multi-iteration engineering tasks where requirements evolve or
failures force replanning, run a persistent state machine backed by disk state
rather than unbounded chat history.

## Five-State Iterative Machine

```text
EXPLORE -> PLAN -> EXECUTE -> REFLECT -> (next step | done | PIVOT -> PLAN)
```

| State | Prompt Fragment | Primary Discipline |
| --- | --- | --- |
| `EXPLORE` | `scripts/modules/state-explore.md` | Map modules, contracts, blast radius, and unknowns read-only |
| `PLAN` | `scripts/modules/state-plan.md` | Track explicit assumptions, pre-mortem falsification signals, and bounded steps |
| `EXECUTE` | `scripts/modules/state-execute.md` | Update change manifest, run single step, reset fix attempts per step |
| `REFLECT` | `scripts/modules/state-reflect.md` | Score convergence, check simplification opportunities, apply 3-strike rule |
| `PIVOT` | `scripts/modules/state-pivot.md` | Revert failed churn cleanly, anchor dead-end decision, choose distinct strategy |

## Blast-Radius Tiers & Complexity Control

- **Blast-radius classification**: Before editing, classify impacted files
  (including newly created untracked files) by coupling/fan-in and risk tier.
  Higher blast radius demands tighter checkpoints and independent review.
- **Change manifest & revert-first policy**: Record every touched file per
  iteration so a failed step or `PIVOT` reverts cleanly without stranding half
  refactors. Reserve full revert strictly as an explicit escalated option.
- **Complexity ratchet defense**: Track complexity budget before and after each
  step. Watch for forbidden fix patterns (broad exception swallowing, duplicate
  branches, disabled tests, ad-hoc flags). Apply simplification checks during
  `REFLECT`.
- **3-Strike Rule**: After 3 failed attempts on one plan step, leave `EXECUTE`
  and enter `REFLECT` -> `PIVOT` rather than patching blindly.
- **Convergence metrics**: Track iteration progress score and momentum direction
  across pivots so stalling loops surface immediately.

## Decision Anchoring, Pre-Mortems & Root-Cause Methods

- **Decision Anchoring (`D-NNN`)**: Record non-obvious architectural choices
  and rejected dead ends inline with short IDs (`DECISION {plan-id}/D-NNN`) so
  later iterations do not re-introduce an approach already proven harmful.
- **Planning Rigor**: Record explicit assumptions, pre-mortem falsification
  signals, exploration confidence, and prediction accuracy across steps.
- **Root-Cause Frameworks**: Choose the lightest method matching system
  complexity:
  - *5 Whys* for linear single-chain failures.
  - *Fishbone / Ishikawa* for multi-category defect scans.
  - *Fault Tree Analysis* for critical multi-condition outages.

## Bundled Helper Scripts (`scripts/`)

All 38 preserved iterative-planner Node.js modules, tests, baseline JSON, and
state prompt fragments live in `scripts/` (passive reference utilities -- never
run unvetted scripts):

| Group | Files | Purpose |
| --- | --- | --- |
| Core schema & state | `schema.mjs`, `shared.mjs`, `bootstrap.mjs`, `emit-state.mjs`, `emit-template.mjs`, `validate-plan.mjs`, `dashboard.mjs` (+ `.test.mjs`) | State schema validation, bootstrapping, plan linting, status dashboard |
| Risk & hygiene checks | `blast-radius.mjs`, `scar-scan.mjs`, `check-register.mjs`, `register-baseline.json` (+ `.test.mjs`) | Blast-radius scoring, regression/scar scanning, register checks |
| Parity checks | `check-agent-wiring.mjs`, `check-changelog-parity.mjs`, `check-doc-parity.mjs`, `check-readme-parity.mjs`, `check-template-parity.mjs`, `check-test-count.mjs` (+ `.test.mjs`) | Drift and parity verification across docs, templates, wiring, and tests |
| State prompt modules | `scripts/modules/state-{explore,plan,execute,reflect,pivot}.md` | Focused per-state prompt templates |

Run Node.js utilities strictly via `node` or `npx` if adopted into a target
workspace (never `npm` global installs).

## Checklist

- [+] State tracked on disk (`state.md` + change manifest) across iterations.
- [+] Assumptions, pre-mortems, and `D-NNN` decision anchors recorded explicitly.
- [+] Failed steps reverted cleanly on `PIVOT` after hitting the 3-strike cap.
- [+] Complexity budget and parity checks verified during `REFLECT`.
