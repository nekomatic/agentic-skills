# `RPI` Checkpoints, `40--60%` Compaction & Worktree Isolation

In large or brownfield codebases, long continuous chat histories suffer
**context rot** as exploratory dead ends and raw tool outputs crowd out the
original goal. **Frequent Intentional Compaction (FIC)** keeps each phase sharp
by writing compact disk artifacts and restarting in a fresh context window.

## Three-Phase Checkpoint Handoff Flow

```text
[Phase 1: Research]  (fresh window, read-only)
        |  Target 40-60% context budget -> write compact facts & paths
        v
   research.md  <--- Human sanity check (5 min beats hours of rework)
        |
        v  WIPE CHAT / START FRESH
[Phase 2: Plan]      (fresh window, read-only)
        |  Input: ONLY research.md + goal -> write exact file/interface plan
        v
     plan.md    <--- Human approval gate
        |
        v  WIPE CHAT / START FRESH
[Phase 3: Implement] (fresh window, write tools enabled)
        |  Input: ONLY plan.md -> mechanical execution + fresh verification
        v
  Verified Diff
```

## Artifact Separation

- **`research.md`**: Exact file paths, line ranges, current data flow, existing
  conventions, exact test commands, and open risks. **Zero speculative edits.**
- **`plan.md`**: Ordered minimal edit list, exact interface changes, explicit
  test cases, and rollback/edge-case notes. **Zero copy-pasted raw logs.**

## Detect-First `git worktree` Isolation & `START_HEAD` Guard

Running parallel features or risky refactors inside one shared working copy
causes dirty-tree conflicts and lost edits. Follow detect-first isolation:

```text
1. Check if already in a linked worktree:
     GIT_DIR != GIT_COMMON
   AND check for submodule superproject:
     git rev-parse --show-superproject-working-tree
        |
        +--> Already isolated? Reuse current worktree. Do NOT nest worktrees.
        |
2. Need new isolation?
   - Ask user consent if isolation was not explicitly requested.
   - Prefer the harness's NATIVE worktree tool over raw `git worktree add`.
        |
3. Record START_HEAD BEFORE spawning, then inside the new worktree verify:
     HEAD == START_HEAD
   - Equal? Safe to proceed.
   - Behind (fast-forwardable)? Fast-forward explicitly.
   - DIVERGED? STOP and alert user (prevents dropping local plan commits).
```

### Cross-Platform Inspection Checks

```powershell
# PowerShell read-only check
$gitDir = git rev-parse --git-dir
$commonDir = git rev-parse --git-common-dir
if ($gitDir -ne $commonDir) { Write-Output "LINKED_WORKTREE" }
git rev-parse --show-superproject-working-tree
git rev-parse HEAD
```

## Checklist

- [+] Trigger compaction and reset context as utilization approaches `40--60%`.
- [+] Review `research.md` and `plan.md` before writing any production code.
- [+] Verify `GIT_DIR != GIT_COMMON` and `HEAD == START_HEAD` before editing isolated branches.
- [+] Preserve uncommitted edits on exit; never delete a dirty worktree or nest inside submodules.
