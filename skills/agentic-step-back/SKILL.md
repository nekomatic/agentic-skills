---
name: agentic-step-back
description: >-
  Break out of repetitive debugging or research dead ends using the 5-step
  Step-Back Protocol, 3-Retry Tunnel-Vision Trigger, lateral pivot patterns,
  and Chain of Hindsight (CoH) failure-recovery records. USE FOR: 3-retry
  dead-end recovery, first-principles abstraction, spotting same-approach
  retreading, lateral pivot design, and structured CoH failure logging. DO NOT
  USE FOR: initial feature brainstorming, multi-phase SDD/RPI planning,
  automated CI circuit-breaker scripts, or 8-step approval-gate governance.
license: MIT
compatibility: "Stack-agnostic workflow discipline (research and coding). Passive technical reference; no shell execution required."
metadata:
  style: tech
---

# Step-Back Anti-Tunnel-Vision Protocol

This skill provides a reactive anti-tunnel-vision discipline for research and
coding workflows. It interrupts unproductive retry spirals, forces abstraction
away from failing implementation details, reasons from first principles, and
captures structured Chain of Hindsight (CoH) failure-recovery records so future
sessions never repeat the same dead end.

## How to use this skill

1. Check the **3-Retry Trigger** below whenever a hypothesis is refuted, a fix
   fails repeatedly, or you notice yourself making slight variations of the
   same edit.
2. Read the **Mental model** and immediately **halt tactical patching** once
   the trigger fires.
3. Open the matching reference from the **Capability index** and execute all
   five steps of the protocol in strict order.
4. For complete, realistic failure-recovery walkthroughs showing how the
   protocol turns a 3-retry dead end into a clean pivot, inspect `examples/`.
5. Complete the **Pre-flight checklist** before resuming implementation.

Never suppress failing tests, weaken assertions, or widen permissions just to
escape a retry spiral.

## Reactive boundary

- **Trigger pauses tactical edits immediately.** Once three variations of the
  same fundamental approach fail without progress, stop modifying code or
  running blind experiments until Step 5 (Record CoH Entry) is complete.
- **Same approach counts toward 3; structural pivot resets to 0.** Swapping
  regex A for regex B is retry #2 of the same approach; switching from regex to
  a proper parser resets the counter.
- **Evidence over speculation.** Distinguish raw observations from
  interpretation inside every CoH record. Never guess flags, schemas, or APIs
  without reading authoritative docs or source files directly.

## Mental model -- five invariants you must hold

1. **Abstract before diagnosing.** Strip file names, variable names, and error
   patches until only the governing domain or computer-science principle
   remains.
2. **Reason from first principles without anchoring on the failure.** Answer
   the abstract question purely from established rules and invariants before
   looking back at the broken code.
3. **Reconcile against global state.** Compare the first-principles answer to
   specs, ADRs, architecture docs, and existing evidence to pinpoint the exact
   broken assumption.
4. **Pivot laterally, never incrementally.** Choose a structurally different
   mechanism that satisfies both first principles and repository constraints.
5. **Turn failures into durable CoH records.** Document the failed trajectory,
   root cause, general insight, and pivot direction so fresh-context sessions
   never rediscover the same dead end.

## Capability index

Start with the single most specific reference matching your situation:

- [step-back-protocol.md](references/step-back-protocol.md): Complete 5-step procedure (`ABSTRACT -> FIRST-PRINCIPLES -> RECONCILE -> LATERAL PIVOT -> RECORD CoH`) and workflow integration points.
- [tunnel-vision-trigger.md](references/tunnel-vision-trigger.md): Exact 3-Retry Rule definitions comparing *same approach* vs *different approach*, what counts as progress, and trigger locations across research and coding.
- [coh-record-template.md](references/coh-record-template.md): Mandatory Chain of Hindsight templates for both research investigations and coding step-backs, with recommended storage paths and tags.
- [anti-tunnel-vision-patterns.md](references/anti-tunnel-vision-patterns.md): Recurring tunnel-vision traps (local-optimum patching, premature generalization, stale mental models, symptom masking), concrete pivot patterns, and escalation criteria when a lateral pivot is unavailable.

## Quick decision matrix

| Situation | Same Approach? | Action |
| --- | --- | --- |
| Regex A failed, regex B failed, regex C failed | Yes (`3/3` retries) | **STOP** -- execute Steps 1--5 immediately |
| Error count rose after patch #3 | Yes (regressing) | **STOP** -- revert churn and execute Steps 1--5 |
| Patch A breaks test B; patch B breaks test A | Yes (oscillation) | **STOP** -- abstract shared invariant in Step 1 |
| Switched from regex to explicit state machine | No (structural pivot) | Counter resets to `0`; validate with minimal repro test |
| Tests went from `0/10` to `7/10` passing | No (real progress) | Counter resets to `0`; continue investigating remaining `3` |
| Missing external credential or broken contract | Blocked (external) | Write CoH record and escalate directly to user |

## Five-step sequence at a glance

```text
3-Retry Trigger Fires
  -> 1. ABSTRACT          (generic domain question, zero file/code refs)
  -> 2. FIRST-PRINCIPLES  (answer from established rules alone)
  -> 3. RECONCILE         (compare against specs, ADRs, and global state)
  -> 4. LATERAL PIVOT     (structurally distinct mechanism + fast test)
  -> 5. RECORD CoH ENTRY  (trajectory, root cause, insight, pivot direction)
```

## High-signal replacements

| Do (`[+]`) | Never (`[-]`) |
| --- | --- |
| Halt edits after 3 variations of the same hypothesis | Attempt #4 with another ad-hoc special-case branch |
| Profile component boundaries before tuning | Blindly sweep thread counts or chunk sizes |
| Read authoritative source/docs before pivoting | Patch from stale mental model of an API or flag |
| Separate raw observations from root cause in CoH | Log vague summaries like "tried several fixes" |
| Escalate cleanly when pivot violates a contract | Suppress tests or loosen checks to force green |

## Workflow integration points

| Workflow Context | How Step-Back Applies | Stored Artifact |
| --- | --- | --- |
| Research investigation | Fires after 3 refuted experiments targeting the same hypothesis | Experiment CoH entry (`refuted`) |
| Coding & debugging | Fires after 3 failed compile/test cycles on the same strategy | Coding step-back CoH note |
| Gated execution policy | Structured recovery cycle inside Review / Correct steps | Lesson + CoH link |
| Autonomous CI loops | Triggered on `HALF_OPEN` or repeated error fingerprint before reset | Loop ledger dead-end note |

## Pre-flight checklist before resuming work

Walk every item after firing the Step-Back Protocol:

- [ ] Tactical edits and blind retries were halted immediately upon hitting retry #3.
- [ ] Step 1 (`ABSTRACT`) states a generic domain question referencing zero specific failing files.
- [ ] Step 2 (`FIRST-PRINCIPLES`) derives governing constraints independently of the broken attempt.
- [ ] Step 3 (`RECONCILE`) cites exact specs, ADRs, or source evidence pinpointing the violated assumption.
- [ ] Step 4 (`LATERAL PIVOT`) selects a structurally different approach (not a fourth tweak of the old one).
- [ ] Step 5 (`RECORD CoH`) writes a complete Chain of Hindsight record separating raw observations from root cause.
- [ ] Zero tests deleted, skipped, or weakened to make the failure disappear.
- [ ] If no safe pivot exists within project constraints, escalate cleanly to the user with the CoH summary.

Report the step-back status clearly (`[+]` pivoted and verified, `[ ]` awaiting
human decision, or `[-]` blocked) with exact evidence from the CoH record.

## Conventions used across this skill

- `[+]` = verified pivot / progress; `[-]` = dead end / anti-pattern; `[ ]` = pending assessment.
- Recommended persistent memory tag for saved CoH entries: `step-back, workspace:{folder-name}`.
- Keep CoH entries concise and factual; cite exact commands and error messages rather than vague prose ("it didn't work").

## Where to look inside this skill

This skill is self-contained -- references define the protocol, triggers, and
templates, while `examples/` demonstrates real failure-to-recovery narratives:

- `references/` -- preserved protocol, trigger, and CoH templates plus anti-tunnel-vision pivot patterns.
- `examples/coding_coh_recovery.md` -- complete coding 3-retry dead end (regex parsing of nested config values) pivoted cleanly via state-machine parsing.
- `examples/research_coh_recovery.md` -- complete research 3-hypothesis dead end (optimizing the wrong bottleneck) pivoted via boundary profiling.

When a fresh context window resumes the task later, pass the CoH record as an
explicit constraint so the dead end is not retried.
