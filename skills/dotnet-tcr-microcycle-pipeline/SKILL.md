---
name: dotnet-tcr-microcycle-pipeline
description: >-
  Execute a capped, safety-gated TCR (Test and Commit or Revert) micro-step workflow
  for .NET 8, 9, or 10 small deterministic changes. USE FOR: tiny single-behavior
  edits and safe refactors on clean git working trees where passing dotnet test
  auto-commits and failing runs revert ONLY the current micro-step after an explicit
  safety stop-gate. DO NOT USE FOR: multi-file architectural refactors, dirty
  working trees with uncommitted user work, standard Red-Green-Refactor, passive
  testing lookups, or .NET 11+ targets.
license: MIT
allowed-tools: Read Grep Glob Edit Write Bash
metadata:
  style: pipeline
  domain: observability-and-testing
  dotnet-target: "8.0-10.0"
compatibility: Requires .NET 8, 9, or 10 SDK (max .NET 10) and git. NEVER run revert on uncommitted user work.
---

# Capped TCR (*Test && Commit || Revert*) Micro-Cycle Pipeline (.NET <= 10)

Experimental, high-discipline 6-phase workflow for tiny, deterministic
`.NET 8--10` edits where every micro-step either passes tests and commits
immediately, or reverts cleanly -- **guarded by mandatory git safety gates**.

## Phase Flow

`1. Discover -> 2. Plan -> 3. Implement (TCR Micro-Step) -> 4. Verify -> 5. Hardening -> 6. Sign-Off`

**HARD SAFETY RULE**: NEVER execute `git checkout --`, `git restore`, or
`git reset` on a dirty working tree containing uncommitted user work. Check
cleanliness and clear **GATE-1** before enabling any revert step. See
[references/phase-checklists.md](references/phase-checklists.md) for full
per-phase `[ ]` exit checklists.

| Phase | Core Activity | Exit Gate |
| --- | --- | --- |
| 1. Discover | Check `git status`, active branch (never `main`/`master` directly), fast deterministic test filter (`< 5s`), and confirm task fits micro-steps (not a multi-file refactor). | Clean branch + fast test command verified. |
| 2. Plan | Choose **Relaxed TCR** (keep tests on fail, revert prod only) vs. **Strict TCR** (revert both), decompose into 5--20 line micro-steps, and set cycle cap. | **GATE-1** safety approval before first step. |
| 3. Implement | Per micro-step: edit **one** tiny change -> run targeted `dotnet test --no-restore` -> **PASS**: `git commit` small message; **FAIL**: revert ONLY scoped tracked step files (never user work!). | Max **5** micro-steps per session; max **2** reverts per step. |
| 4. Verify | After micro-step series completes, run full test project, `ArchUnitNET`, and Roslyn analyzer build on target `.NET 8/9/10`. | Full suite green; clean commit log. |
| 5. Hardening | Review commit sequence for accidental test weakening, skipped assertions, dead code, or `Task.Delay` flakiness; optionally squash only with human approval. | **GATE-2** / **GATE-3** approved. |
| 6. Sign-Off | Summarize committed micro-steps, reverted attempts (lessons learned), final test output, and push/merge readiness (never force-push!). | Clean `git status`; all items `[+]`. |

## HITL Hard Stop-Gates

Stop immediately and obtain explicit human confirmation before:

| Gate | Trigger | Required Before Proceeding |
| --- | --- | --- |
| **GATE-1** (Clean Tree & Revert Safety) | Starting TCR on ANY repo -- ESPECIALLY if `git status` shows uncommitted/untracked user files, or `HEAD` is on `main`/`master`/protected branch. | Human confirms clean working tree (or dedicated branch/stash) AND approves exact revert scope (`prod-only` vs. `all step files`). |
| **GATE-2** (Double-Revert Escalation) | A single micro-step fails and reverts **2** consecutive times (signals step is too big, assumption is wrong, or test harness is flaky). | Human reviews failure diagnostics and approves smaller decomposition or switch to classical or mockist TDD. |
| **GATE-3** (History / Push) | Squashing commits, rebasing, pushing to a remote, or running `git clean` / destructive branch operations. | Explicit human confirmation of exact git command and target branch. |

## Retry Caps & Rollback Protocol

- **Per-Step Revert Cap**: Max **2** consecutive reverts on the same micro-step before **STOPPING** (**GATE-2**).
- **Session Cap**: Max **5** committed micro-steps (or **10** total TCR cycles) per turn/checkpoint before pausing for human review of progress.
- **Scoped Revert Rule**: ONLY revert the exact file(s) edited in the current micro-step (`git restore -- <step-files>`). NEVER run `git reset --hard`, `git clean -fd`, or `git checkout.` blindly.
- **Wrong-Tool Escape**: If the task requires coordinated edits across `> 3` files, schema migrations, or temporary red states, **STOP** TCR and switch to the matching domain pipeline or TDD skill.

## Core .NET <= 10 Invariants

| Do (Safe TCR) | Never (Anti-Pattern) |
| --- | --- |
| Work on a dedicated feature/work branch with a clean `git status` verified before Step 1 (`GATE-1`). | Run TCR directly on `main`/`master` or revert over uncommitted user work. |
| Default to **Relaxed TCR** (revert production edits on fail, keep the new test) so failing tests survive to guide the next step. | Discard carefully written edge-case tests silently in multi-file edits. |
| Keep each micro-step tiny (1 assertion / 5--20 lines) with fast deterministic tests (`FakeTimeProvider`, zero `Task.Delay`) (Best Practice). | Run TCR over slow `Testcontainers` suites or flaky wall-clock tests (causes bogus reverts). |
| Record commit SHA of every green step with a concise intent message. | Run `git reset --hard`, `git clean -fd`, or force-push automatically. |

## Exit Criteria Reference

Execute every applicable check in [references/phase-checklists.md](references/phase-checklists.md) before advancing past each phase gate.

## Sign-Off & Escalation Template

```markdown
### Pipeline Summary: dotnet-tcr-microcycle-pipeline
- Target TFM: net8.0 | net9.0 | net10.0 | Mode: Relaxed | Strict
- Phase Reached: <1..6> | Status: [+] COMPLETE | [ ] AWAITING GATE-<1|2|3> | [-] ESCALATED
- Micro-Steps Committed: <N>/5 | Total Cycles: <M>/10 | Consecutive Reverts: <R>/2
- Stop-Gates Cleared: GATE-1 [ ] GATE-2 [ ] GATE-3 [ ]
- Branch / Base Anchor SHA: <branch> @ <base_sha> -> <head_sha>
- Reverted Attempts (Reason): <list or none>
- Working Tree Clean: [ ] YES
- Next Step: Continue batch, switch to TDD/domain pipeline, or review diff
```
