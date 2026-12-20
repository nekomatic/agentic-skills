# Systematic Four-Phase Root-Cause Debugging

**Iron Law:** NO FIXES WITHOUT ROOT CAUSE INVESTIGATION FIRST. Symptom fixes
are failure and create cascading regressions.

## Contents

- [When to Apply](#when-to-apply)
- [Phase 1: Root Cause Investigation](#phase-1-root-cause-investigation)
- [Phase 2: Pattern Analysis](#phase-2-pattern-analysis)
- [Phase 3: Hypothesis & Minimal Test](#phase-3-hypothesis--minimal-test)
- [Phase 4: Fix, Verify & 3-Failure Reset](#phase-4-fix-verify--3-failure-reset)
- [Red Flags & Common Rationalizations](#red-flags--common-rationalizations)

## When to Apply

Apply to every test failure, production bug, build error, performance issue,
or integration break -- **especially** under time pressure, when a quick fix
looks obvious, or after previous attempts failed.

## Phase 1: Root Cause Investigation

1. **Read error messages completely.** Do not skim stack traces, line numbers,
   paths, or error codes.
2. **Reproduce consistently.** Capture exact deterministic steps. If not
   reproducible yet, gather more evidence instead of guessing.
3. **Inspect recent changes.** Review `git diff`, recent commits, dependency
   bumps, config tweaks, and environment differences.
4. **Instrument multi-component boundaries.** When failures cross layers
   (CI -> build -> signing, API -> service -> DB), log inputs, outputs, and env
   state at every boundary **once** to pinpoint the exact failing layer before
   proposing fixes.
5. **Trace data flow backward.** Find where the bad value originated and fix
   at the source rather than masking the symptom downstream.

## Phase 2: Pattern Analysis

1. Locate a similar working example in the same repository.
2. Read the full reference implementation without skimming.
3. List every difference between working and failing paths, however small.
4. Verify all required dependencies, configs, and preconditions.

## Phase 3: Hypothesis & Minimal Test

1. State one clear, falsifiable hypothesis: *"X is the root cause because Y."*
2. Test with the **smallest possible single-variable change**.
3. Verify before moving on. If falsified, form a **new** hypothesis -- do not
   stack speculative fixes on top.
4. When uncertain, state explicitly what is unknown and inspect further.

## Phase 4: Fix, Verify & 3-Failure Reset

1. Create the simplest possible failing reproduction test before editing
   production code.
2. Apply **one** focused fix at the root cause (no bundled refactoring).
3. Run the verification command fresh and confirm all tests pass.
4. **Three-failure architectural reset:** If **3+ fixes fail**, stop patching
   and question fundamentals:
   - Is the underlying pattern fundamentally sound?
   - Are we fixing symptoms out of inertia?
   - Discuss an architectural pivot with the user before attempt #4.
5. **If no local root cause exists** (environmental, timing, or external):
   document what was checked, add bounded timeout/retry/error handling, and
   add diagnostic logging.

## Red Flags & Common Rationalizations

Stop and return to Phase 1 whenever you notice:

| Excuse / Signal | Reality |
| --- | --- |
| "Quick fix now, investigate later" | First fix sets the pattern; shortcuts compound rework |
| "Change two things and rerun tests" | Cannot isolate what fixed or broke behavior |
| "Skip the repro test, I checked manually" | Untested fixes silently regress |
| "One more try" (after 2+ failed fixes) | 3+ failures signal an architectural or assumption flaw |
| "Reference is long, I will skim it" | Partial understanding guarantees missed invariants |
| User says "stop guessing" or "we're stuck?" | Immediately drop tactics and return to Phase 1 evidence |

Supporting techniques: backward root-cause tracing, multi-layer input
validation (defense-in-depth after fixing source), and condition-based waiting
instead of arbitrary sleep timeouts.
