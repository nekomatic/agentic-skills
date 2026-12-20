# Step-Back Protocol

Mandatory 5-step procedure for breaking out of tunnel vision. Fires when the
3-Retry Trigger activates or on manual invocation.

## Prerequisites

Before executing this protocol, the agent must have:
- A clearly identified failed approach (or `3` failed variations).
- Access to the project's specifications, documentation, and codebase.

## Step 1: ABSTRACT

Strip the specific problem down to its underlying principle.

- **Action**: Formulate a generic, high-level question about the domain rule or
  computer science principle that governs the problem. Do NOT reference the
  specific bug, file, or current implementation.
- **Example**:
  - Specific problem: "ValueTree serialization fails with nested elements"
  - Abstraction: "What are the rules governing recursive tree serialization with variant-typed leaf nodes?"
- **Output**: A single abstract question documented in the step-back record.

## Step 2: FIRST-PRINCIPLES REASONING

Answer the abstract question from domain knowledge alone.

- **Action**: Reason about the abstract question using established engineering
  principles, domain rules, or mathematical properties. Do NOT reference the
  current codebase, the failing approach, or prior experiment results.
- **Output**: A set of principles or constraints documented in the step-back record.

## Step 3: RECONCILE WITH GLOBAL STATE

Cross-reference principles against the project's actual state.

- **Action**:
  1. Read relevant project architecture docs, specs, and ADRs.
  2. Check active task/change states for related work.
  3. Review existing investigation evidence if available.
  4. Identify WHERE previous approaches violated the first-principles answer.
- **Output**: A reconciliation analysis showing the gap between principles and the failed approach.

## Step 4: LATERAL PIVOT

Generate a fundamentally new approach.

- **Action**: Using the principles from Step 2 and the reconciliation from Step 3,
  design a new approach that satisfies the identified first principles, aligns with
  global project state, and is structurally different from the failed approach.
- **Output**: A new approach documented in the step-back record (or a new hypothesis entry during research).

## Step 5: RECORD CoH ENTRY

Document the full trajectory using the Chain of Hindsight template.

- **Action**: Create a CoH record (see [CoH Record Template](coh-record-template.md))
  capturing the failed trajectory, root cause, step-back insight, and pivot direction.
- **Output**: A complete CoH record stored in the project's experiment log,
  lessons-learned folder, or persistent agent memory (tagged `step-back`).

## Integration Points

| Workflow Context | How Step-Back Integrates |
| --- | --- |
| Investigation / Research | Fires on consecutive refuted hypotheses; records experiment CoH entry |
| Execution Governance | Serves as a structured Review/Correct recovery cycle on blocked steps |
| Implementation Pipelines | Fires after `3` consecutive failed compile/test cycles on the same strategy |
| Documentation Sync | Flags tunnel-vision risk when repeated attempts fail on the same target |
