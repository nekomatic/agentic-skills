---
name: agentic-execution-policy
description: >-
  Apply the 8-step approval-gated execution governance discipline (Recall,
  Propose, Brainstorm, Approve, Record, Execute, Review, Correct) with strict
  role boundaries, implementation freeze gates, quality checkpoints, and
  lessons-learned capture. USE FOR: approval-gated execution policy, role
  boundary enforcement, atomic acceptance-criteria task templates, local commit
  gates, memory recall/record discipline, and lessons-learned logs. DO NOT USE
  FOR: 3-retry tunnel-vision recovery, CI shell safety scanners, AGENTS.md and
  hook configs, plugin manifests, or multi-agent swarm protocols.
license: MIT
compatibility: "Stack-agnostic execution governance discipline. Passive technical reference; no shell execution required."
metadata:
  style: tech
---

# Eight-Step Execution Policy & Governance

This skill defines the approval-gated 8-step execution discipline, role
boundaries, atomic task structure, implementation freeze gates, persistent
memory cadence, and reusable lessons-learned capture for structured agentic
workflows.

## How to use this skill

1. Identify your assigned role (**Observer / Auditor**, **Planning**, or
   **Implementation**) and confirm which subset of the 8 steps applies. Read
   the **Governance boundary** and **Mental model** below before acting.
2. Open the matching reference file from the **Capability index** for detailed
   checkpoints, task templates, or lessons-learned schemas.
3. For worked examples showing clean step progression and lessons capture,
   inspect `examples/`.
4. Walk the **Pre-flight checklist** before transitioning across approval or
   commit gates.

Never mutate production files, configs, or tests before the task definition is
validated and explicitly approved by the user.

## Governance boundary

- **Role boundaries are hard limits.** Operate strictly within the assigned
  workflow role. Refuse out-of-scope mutations and point to the appropriate
  workflow instead.
- **Implementation freeze until explicit approval.** Planning encouragement
  ("looks reasonable") does not unlock Step 6 (`Execute`). Wait for clear
  confirmation before touching production files.
- **Memory discipline is continuous.** Query persistent memory at Step 1
  (`Recall`) before taking action, and persist approved decisions at Step 5
  (`Record`) immediately -- never defer to the end of a session.
- **Self-review precedes user review.** Complete Step 7 (`Review`) and Step 8
  (`Correct`) against measurable acceptance criteria before presenting work
  as ready.

## Mental model -- five invariants you must hold

1. **Every role owns an exact step slice.** Observer/Auditor roles stop after
   Step 3 (`Recall -> Brainstorm`); Planning roles stop after Step 5
   (`Recall -> Record`); Implementation roles run all 8 steps
   (`Recall -> Correct`).
2. **Propose before executing.** Concise proposals surface assumptions,
   trade-offs, and blast radius while changes are still cheap to adjust.
3. **Define measurable acceptance criteria upfront.** Every task step states
   verifiable outcomes and atomic, independently completable sub-tasks with
   zero hidden prerequisites.
4. **Pause at every approval and local commit gate.** After drafting a plan,
   design, or verified phase diff, stop and prompt the user to confirm or
   commit the clean baseline before advancing.
5. **Convert surprises into indexed lessons.** Whenever an unexpected failure
   was resolved, a workflow missed expectations, or a pitfall was uncovered,
   record a structured lesson at Step 8 and index it so future work avoids the
   same trap.

## Capability index

Start with the single most specific reference matching your governance step:

- [01_eight_step_lifecycle_and_roles.md](references/01_eight_step_lifecycle_and_roles.md): Full breakdown of Steps 1--8 (`Recall`, `Propose`, `Brainstorm`, `Approve`, `Record`, `Execute`, `Review`, `Correct`), entry/exit conditions, and role boundary matrix (`Observer/Auditor`, `Planning`, `Implementation`).
- [02_task_templates_and_checkpoints.md](references/02_task_templates_and_checkpoints.md): Atomic task structure standard, measurable acceptance criteria rules, step-by-step approval gates, implementation freeze enforcement, and local commit gate checkpoints.
- [03_memory_discipline_and_lessons.md](references/03_memory_discipline_and_lessons.md): Continuous Step 1 `Recall` and Step 5 `Record` memory rules, workspace tagging, Step 8 lessons-learned triggers, structured template, and index maintenance.

## Eight-step overview at a glance

| Step | Name | Core Action | Authorized Roles |
| ---: | --- | --- | --- |
| 1 | `Recall` | Query persistent memory and repo context first | Observer, Planning, Implementation |
| 2 | `Propose` | Share concise technical proposal and trade-offs | Observer, Planning, Implementation |
| 3 | `Brainstorm` | Pause for feedback, alternatives, and questions | Observer, Planning, Implementation |
| 4 | `Approve` | Fold approved changes; lift freeze for scope only | Planning, Implementation |
| 5 | `Record` | Persist approved decisions immediately | Planning, Implementation |
| 6 | `Execute` | Implement approved atomic sub-tasks only | Implementation |
| 7 | `Review` | Verify output fresh against acceptance criteria | Implementation |
| 8 | `Correct` | Fix standards, log lessons, prompt commit gate | Implementation |

## Task structure quick template

```markdown
## Step N: {Title}

**Acceptance Criteria:**
- {Measurable, verifiable outcome}

### Sub-tasks
- [ ] {Atomic, independently verifiable sub-task}
```

## High-signal replacements

| Do (`[+]`) | Never (`[-]`) |
| --- | --- |
| Query memory at Step 1 and record at Step 5 | Defer all decision capture to end of session |
| Hold implementation freeze until explicit approval | Treat "looks reasonable" as execution permission |
| State measurable acceptance criteria per step | Use vague verbs ("clean up", "improve") |
| Refuse mutations outside assigned role slice | Edit production code while acting as Observer/Planner |
| Prompt local commit gate after verified phase | Roll unreviewed phases into one giant diff |

## Pre-flight checklist before declaring work done

Walk every item matching your active role:

- [ ] Active role and authorized step subset (`1--3`, `1--5`, or `1--8`) confirmed explicitly.
- [ ] Step 1 (`Recall`): persistent memory and workspace context searched before taking action.
- [ ] Steps 2--3 (`Propose` / `Brainstorm`): concise technical proposal shared with open questions and alternatives.
- [ ] Step 4 (`Approve`): explicit user approval received before lifting the implementation freeze.
- [ ] Step 5 (`Record`): approved decisions persisted immediately with workspace tags (not deferred).
- [ ] Step 6 (`Execute`): only approved atomic sub-tasks executed with zero hidden prerequisites or scope creep.
- [ ] Step 7 (`Review`): output self-evaluated against every measurable acceptance criterion using fresh evidence.
- [ ] Step 8 (`Correct`): workspace standards verified and reusable lessons captured and indexed when warranted.
- [ ] Local commit gate surfaced after phase verification so the user can review and commit cleanly.

Report each check as passed (`[+]`), failed (`[-]`), or not assessed (`[ ]`)
with exact artifact paths and verification evidence.

## Conventions used across this skill

- `[+]` = pass / done; `[-]` = fail / not done; `[ ]` = not yet assessed.
- Tag persisted decisions and lessons with `workspace:{folder-name}`.
- Keep task sub-items atomic and testable; avoid vague verbs ("improve", "clean up") without measurable acceptance criteria.

## Where to look inside this skill

This skill is self-contained -- references define the governance rules, while
`examples/` shows concrete filled artifacts:

- `references/` -- granular rules covering the 8-step lifecycle, task/checkpoint templates, and memory/lessons capture.
- `examples/gated_step_walkthrough.md` -- complete worked example stepping a small configuration change through Steps 1--8 with role checks and approval gates.
- `examples/lesson_learned_example.md` -- filled Step 8 lessons-learned record with root cause, resolution, and prevention rules.

Adapt approval gate verbosity to match task risk while preserving the core
role boundary and implementation freeze invariants.
