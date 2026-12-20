---
name: agentic-planning-rpi
description: >-
  Structure ambiguous goals into verified diffs using Spec-Driven Development
  (SDD), Research-Plan-Implement (RPI) checkpoints, Socratic brainstorming,
  requirements clarity scoring, and iterative state-machine planning. USE FOR:
  spec-first/anchored/source tiers, Spec-Kit constitution and <=5 clarifications,
  FIC 40-60% context resets, Consumes/Produces plans with Review Focus,
  detect-first git worktree and START_HEAD guards, 3 Iron Laws execution,
  systematic plan-design vs plan-execute gates, and 100-point PRD scoring.
  DO NOT USE FOR: AGENTS.md and hook sandbox configs, multi-harness plugin
  manifests, autonomous Ralph CI loops, multi-agent swarms, or persistent
  memory stores.
license: MIT
compatibility: "Stack-agnostic (all languages, repositories, and coding-agent harnesses). Optional Node.js helper scripts bundled in scripts/ for iterative-planner workflows."
metadata:
  style: tech
---

# Planning, Spec-Driven Development & RPI Execution

This skill consolidates the stack-agnostic engineering discipline required to
turn ambiguous requests into verified, minimal diffs without vibe coding,
context rot, or premature implementation. It unifies `Spec-Kit` phased specs,
`RPI` (`40--60%` intentional compaction), `Superpowers` worktree and Iron Laws
execution, Socratic brainstorming, 100-point PRD clarity scoring, plan-design vs
plan-execute gating, and iterative state-machine planning.

## How to use this skill

1. Size the request first. A trivial single-file edit with clear scope takes the
   fast-path (state assumptions concisely and execute). Non-trivial or ambiguous
   work enters the phased workflow below.
2. Read the **Planning boundary** and **Mental model** before drafting specs,
   creating worktrees, or calling write tools.
3. Pick the single most specific reference file from the **Capability index**.
   Do not bulk-read every reference.
4. For concrete, ready-to-copy templates of `research.md`, `spec.md`, `plan.md`,
   and `tasks.md`, open the matching folder under `examples/`.
5. Before declaring implementation done, walk the **Pre-flight checklist**.

Never modify production source files, configs, or tests while inside a
planning, brainstorming, or specification phase. Encouragement ("looks good so
far") keeps the planning gate closed; only explicit authorization ("proceed",
"implement", "execute the plan") unlocks write tools.

## Planning boundary

- **Read before asking.** Inspect relevant repository files, specs, and tests
  first. Never ask the user a question that the existing project already
  answers.
- **Hard stop-gates before mutation.** Stop and obtain explicit approval at
  `GATE-1` (`review-spec` / design doc approval), `GATE-2` (`review-plan` +
  read-only consistency analysis), and `GATE-3` (merge / worktree cleanup).
- **Strict artifact cleanliness.** Never insert internal tool telemetry
  (`Skills used:` / `MCPs used:`) inside plan documents, PRDs, source code
  comments, or commit messages. Report telemetry solely in the conversational
  response.
- **Fail-closed mandatory workflow hooks.** Convenience hooks (`optional: true`)
  may warn on parse errors; mandatory policy/security hooks (`optional: false`)
  must fail closed and abort until fixed.

## Mental model -- five invariants you must hold

1. **Match ceremony to risk.** Select `Spec-First` (drafted pre-code, archived
   post-merge), `Spec-Anchored` (living spec kept in sync), or `Spec-As-Source`
   (only where deterministic codegen exists). Never impose full SDD governance
   on a one-line fix or throwaway spike.
2. **Compact at `40--60%` and reset context between phases.** Long chat threads
   suffer context rot. Write compact, path-cited `research.md` -> `spec.md` ->
   `plan.md` artifacts and start each major `RPI` phase in a fresh context
   window.
3. **Write self-contained plans with explicit contracts.** Every non-trivial task
   names exact owned files (`Owns:`), explicit `Consumes:` and `Produces:`
   signatures, verbatim constraints, and a top-5 `Review Focus:` edge-case list.
4. **Isolate work detect-first and guard `START_HEAD`.** Check
   `GIT_DIR != GIT_COMMON` and superproject status before creating a worktree;
   prefer native harness isolation; record `START_HEAD` and verify
   `HEAD == START_HEAD` inside the new worktree so local commits never vanish.
5. **Execute under the Three Iron Laws.** (1) Watch a failing test fail for the
   right reason before writing production code; (2) identify root cause before
   proposing a fix; (3) run fresh verification commands in the current turn and
   read their exact output and exit code before claiming completion.

## Capability index

Start with the single most specific reference matching your active phase:

- [01_sdd_tiers_and_speckit.md](references/01_sdd_tiers_and_speckit.md): Three SDD maturity tiers (`Spec-First`, `Spec-Anchored`, `Spec-As-Source`), `Spec-Kit` seven-phase pipeline (`constitution`, `specify`, `clarify <= 5`, `plan`, `tasks [P]`, `analyze [RO]`, `implement`), and task line syntax.
- [02_rpi_fic_and_worktrees.md](references/02_rpi_fic_and_worktrees.md): `RPI` (`Research -> Plan -> Implement`) with `40--60%` Frequent Intentional Compaction handoffs, `research.md` vs `plan.md` rules, detect-first `git worktree` isolation, and `START_HEAD` verification.
- [03_brainstorming_and_clarity_scoring.md](references/03_brainstorming_and_clarity_scoring.md): Socratic brainstorming (open questions first, 2--3 approaches with trade-offs, builder check, visual companion triggers) and 100-point PRD requirements clarity rubric (`>= 90` gate).
- [04_self_contained_plans_and_iron_laws.md](references/04_self_contained_plans_and_iron_laws.md): Proportional sizing fast-path, `Owns`/`Consumes`/`Produces`/`Review Focus` contracts, Three Iron Laws, fresh subagent-per-task vs inline ledger, `Ruling:` entries, and 4 hard escalation gates.
- [05_plan_design_execute_review_gates.md](references/05_plan_design_execute_review_gates.md): Multi-turn `plan-design` vs `plan-execute` state machine, read-only plan review rules, prominent plan-path notification, telemetry separation, and mandatory response footers.
- [06_hitl_micro_agents_and_extensions.md](references/06_hitl_micro_agents_and_extensions.md): Tool-pause human-in-the-loop control flow, `3--20` step agent scope, `<= 3` self-healing retries, and fail-closed mandatory hook handling in `.specify/extensions.yml`.
- [07_iterative_planner_and_scripts.md](references/07_iterative_planner_and_scripts.md): State-machine iterative planner (`EXPLORE`, `PLAN`, `EXECUTE`, `REFLECT`, `PIVOT`), blast-radius tiers, complexity ratchet control, decision anchoring, root-cause methods, and index of the 38 bundled scripts in `scripts/`.
- [08_gated_rpi_pipeline_checklists.md](references/08_gated_rpi_pipeline_checklists.md): End-to-end 6-phase gated RPI pipeline, per-phase exit checklists, `GATE-1/2/3` stop criteria, retry caps, and sign-off template.

## Common task playbooks

| Task | Load Reference | Exit Evidence |
| --- | --- | --- |
| Clarify a vague feature request | `03_brainstorming_and_clarity_scoring.md` | Approved design doc or PRD clarity score `>= 90/100` |
| Run a brownfield multi-file refactor | `02_rpi_fic_and_worktrees.md`, `04_self_contained_plans_and_iron_laws.md` | Approved `research.md`, `plan.md`, and `HEAD == START_HEAD` |
| Execute an approved `Spec-Kit` feature | `01_sdd_tiers_and_speckit.md`, `08_gated_rpi_pipeline_checklists.md` | Read-only `analyze` clean + `GATE-1/2/3` cleared |
| Govern multi-turn plan vs execute | `05_plan_design_execute_review_gates.md` | Explicit approval gate; telemetry kept outside plan file |
| Recover an evolving multi-step plan | `07_iterative_planner_and_scripts.md` | `state.md` checkpoint, `D-NNN` anchors, 3-strike pivot |

## High-signal replacements

| Do (`[+]`) | Never (`[-]`) |
| --- | --- |
| Fast-path trivial 1-line edits; SDD for features | Vibe coding features or heavy SDD on one-liners |
| Compact at `40--60%` into `research.md` / `plan.md` | Endless single-window chat past context-rot threshold |
| `Owns` / `Consumes` / `Produces` + top-5 `Review Focus` | Vague tasks missing paths, contracts, or edge cases |
| Detect-first `git worktree` + `HEAD == START_HEAD` | Blind manual worktrees or nested submodule worktrees |
| Failing test first + root cause + fresh verify output | Speculative patching or `"should pass"` done claims |
| Fail-closed mandatory `.specify/extensions.yml` hooks | Warning and skipping `optional: false` policy gates |

## Pre-flight checklist before declaring work done

Walk every applicable item before closing a feature or refactor slice:

- [ ] Sizing matches risk (fast-path for trivial edits; SDD/RPI for multi-file features).
- [ ] Codebase inspected read-only before asking clarifying questions (`<= 5` targeted questions in `clarify`, or clarity score `>= 90/100` for PRDs).
- [ ] Explicit `GATE-1` approval received on the design doc / `spec.md` before planning or coding.
- [ ] Self-contained `plan.md` defines `Owns`, `Consumes`, `Produces`, and top-5 `Review Focus` edge cases; read-only `analyze` reports zero `CRITICAL` constitution conflicts.
- [ ] `GATE-2` approved before creating edits; `GIT_DIR != GIT_COMMON` checked and `HEAD == START_HEAD` verified in any new worktree.
- [ ] Parallel `[P]` tasks touch strictly disjoint file paths; shared indexes deferred to a single integration step.
- [ ] Mandatory policy hooks (`optional: false`) verified fail closed on parse/runtime errors.
- [ ] Three Iron Laws honored: failing test first, root cause verified first, fresh command output and exit code captured in the current turn.
- [ ] Minor deviations logged as `Ruling:` entries; max `3` consecutive retries respected before pivoting or escalating.
- [ ] Independent read-only verifier checked disk state, links, tests, and spec traceability; zero falsified checkboxes.
- [ ] `GATE-3` approved before merging worktree commits or deleting isolated workspaces; plan telemetry kept strictly outside code and plan files.

Report each check as passed (`[+]`), failed (`[-]`), or not assessed (`[ ]`)
with the exact command, artifact path, and observed output.

## Conventions used across this skill

- `[+]` = pass / recommended; `[-]` = fail / anti-pattern; `[ ]` = not yet assessed.
- Plan documents live under project-chosen directories (for example `specs/{feature}/` or `plans/{topic}-plan.md`).
- Bundled Node.js helper scripts under `scripts/` are **passive reference utilities**; inspect before running and invoke strictly via `node` or `npx` if explicitly needed in a target workspace (never execute unvetted scripts).

## Where to look inside this skill

This skill is self-contained -- references explain the *why*, examples show
ready-to-adapt *how* artifacts, and `scripts/` holds the iterative-planner
utilities:

- `references/` -- capability-indexed playbooks spanning SDD, RPI, brainstorming, PRD clarity, plan/execute gates, HITL hooks, and iterative planning.
- `scripts/` -- 38 preserved iterative-planner modules, tests, baseline JSON, and state prompt fragments (`scripts/modules/`).
- `examples/rpi_feature_bundle/` -- minimal linked `research.md`, `spec.md`, `plan.md`, and `tasks.md` for a bounded feature slice.
- `examples/socratic_prd_brief/` -- concise 100-point scored PRD clarity walkthrough and approved design brief.
- `examples/iterative_plan_state/` -- compact `state.md` and `Ruling:` ledger demonstrating a clean `EXECUTE -> REFLECT` checkpoint with blast-radius and decision anchoring.

When existing repository instructions define a stricter planning gate or path
layout, follow the repository contract over generic defaults.
