# Gated 6-Phase RPI Pipeline & Exit Checklists

## Contents

- [Phase Flow & Stop-Gates](#phase-flow--stop-gates)
- [Phase 1: Research [RO]](#phase-1-research-ro)
- [Phase 2: Specify / Clarify (<= 5)](#phase-2-specify--clarify--5)
- [Phase 3: Plan (Consumes / Produces)](#phase-3-plan-consumes--produces)
- [Phase 4: Worktree Isolate (START_HEAD)](#phase-4-worktree-isolate-start_head)
- [Phase 5: Implement (Fresh Subagent + 3 Iron Laws)](#phase-5-implement-fresh-subagent--3-iron-laws)
- [Phase 6: Verify [RO] & Doc-Sync](#phase-6-verify-ro--doc-sync)
- [Sign-Off & Escalation Template](#sign-off--escalation-template)

## Phase Flow & Stop-Gates

```text
1. Research [RO] -> 2. Specify/Clarify (<=5) -> 3. Plan (Consumes/Produces)
   -> 4. Worktree Isolate (START_HEAD) -> 5. Implement (Fresh Subagent + 3 Iron Laws)
   -> 6. Verify [RO] & Doc-Sync
```

| Gate | Trigger | Required Before Proceeding |
| --- | --- | --- |
| GATE-1 (`review-spec`) | Finishing `spec.md` + `<= 5` clarifications or picking SDD tier | Human approval of vertical slices, acceptance criteria, and scope |
| GATE-2 (`review-plan`) | Completing `plan.md`, `tasks [P]`, and read-only `analyze` | Approved `Consumes`/`Produces`, `Review Focus`, zero `CRITICAL` conflicts |
| GATE-3 (`merge & cleanup`) | Merging worktree commits or removing isolated workspaces | Passing independent read-only verifier report and fresh verification output |

Retry cap: maximum **3** compact-error retries per task during Phase 5 before
pivoting or escalating.

## Phase 1: Research [RO]

- [ ] Proportional sizing checked (trivial 1-line edit takes fast-path).
- [ ] Existing repository files inspected read-only before asking any question.
- [ ] Zero code, config, or constitution modifications made during discovery.
- [ ] Findings distilled into compact `research.md` (`40--60%` context budget).

## Phase 2: Specify / Clarify (<= 5)

- [ ] Constitution/governance rules checked; policy edits separated from feature specs.
- [ ] `spec.md` slices work vertically (`P1..P3`) with `Given/When/Then` and `SC-###`.
- [ ] Ambiguities marked `[NEEDS CLARIFICATION]`; at most `5` questions asked and resolved.
- [ ] SDD maturity tier selected (`Spec-First`, `Spec-Anchored`, or `Spec-As-Source`).
- [ ] **GATE-1** explicitly approved before planning or coding.

## Phase 3: Plan (Consumes / Produces)

- [ ] Fresh context started from approved `research.md` + `spec.md`.
- [ ] Self-contained `plan.md` names exact `Owns`, `Consumes`, `Produces`, and top-5 `Review Focus`.
- [ ] `tasks.md` uses `[ID] [P?] [Story] Description` with strictly disjoint `[P]` file sets.
- [ ] Strictly read-only `analyze` consistency check passed (zero `CRITICAL` conflicts).
- [ ] **GATE-2** explicitly approved before creating workspaces or editing code.

## Phase 4: Worktree Isolate (START_HEAD)

- [ ] Folder trust verified before loading project hooks, MCP servers, or sandboxes.
- [ ] Detect-first `git worktree` check done and `START_HEAD` SHA recorded.
- [ ] Always-on instruction budget respected (`<= 24 KB` / `20k` tokens).
- [ ] Mandatory policy hooks (`optional: false`) verified fail closed.
- [ ] Parallel workers assigned strictly disjoint file allowlists; shared indexes deferred.

## Phase 5: Implement (Fresh Subagent + 3 Iron Laws)

- [ ] Execution mode chosen: fresh subagent-per-task vs inline ledger.
- [ ] Iron Law 1: failing test observed before writing production code.
- [ ] Iron Law 2: root cause confirmed from evidence before patching.
- [ ] Iron Law 3: fresh verification command output and exit code captured after final edit.
- [ ] Deviations logged as `Ruling:` entries; retry cap `<= 3` honored.
- [ ] Zero falsified checkboxes, scope creep, or edits outside owned paths.

## Phase 6: Verify [RO] & Doc-Sync

- [ ] Independent read-only verifier checked disk state, links, tests, and spec traceability.
- [ ] Indexes and documentation synced to shipped behavior.
- [ ] **GATE-3** approved before merging commits or deleting isolated workspaces.
- [ ] Completed commits/patches verified landed in target branch prior to cleanup.

## Sign-Off & Escalation Template

```markdown
### RPI Pipeline Summary
- Task / Slice: {ID or title} | SDD Tier: Spec-First | Spec-Anchored | Spec-As-Source
- Phase Reached: {1..6} | Status: [+] COMPLETE | [ ] AWAITING GATE-{1|2|3} | [-] ESCALATED
- Worktree / START_HEAD: {path} @ {sha} | Checkpoints: research [ ] spec [ ] plan [ ]
- Stop-Gates Cleared: GATE-1 [ ] GATE-2 [ ] GATE-3 [ ]
- 3 Iron Laws: Failing-Test-First [ ] | Root-Cause-First [ ] | Fresh-Verify-Output [ ]
- Verifier [RO] Verdict: PASS | FAIL | Doc-Sync: DONE | N/A | Worktree Landed: YES | NO
```
