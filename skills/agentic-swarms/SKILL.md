---
name: agentic-swarms
description: >-
  Architect and coordinate multi-agent workflows, code-driven DAGs, runtime SDK
  guardrails, and message-board swarms. USE FOR: 8-rung orchestration
  escalation ladder, straightforward vs breadth-first vs depth-first query
  classification, subagent budget stops, Google ADK Workflow graph migration,
  _BranchPath and ContextVar state-write tracking, OpenAI Agents
  tripwire_triggered and 3-state tool guardrails, bounded retry backoff,
  schema-validated code DAGs with model tiering, disjoint swarm ownership,
  read-only stall monitors, and LoopAgent escalate trap fixes. DO NOT USE FOR:
  AGENTS.md and hook configs, plugin manifests, SDD or RPI feature planning,
  autonomous Ralph CI loops and evals, or persistent memory stores.
license: MIT
compatibility: "Stack-agnostic (Google ADK, OpenAI Agents SDK, Python DAGs, message-board swarms, coding-agent harnesses). Passive technical reference; no shell execution required."
metadata:
  style: tech
---

# Multi-Agent Orchestration, Code DAGs & Swarms

This skill consolidates the stack-agnostic engineering discipline for
choosing the lowest reliable orchestration topology, enforcing runtime SDK
guardrails, structuring deterministic code-driven DAGs, and coordinating
event-driven multi-role swarms without stalls, races, or lost edits.

## How to use this skill

1. Classify the task shape (`straightforward`, `breadth-first`, or
   `depth-first`) and check the **8-rung escalation ladder** before spawning
   any subagent or workflow. Read the **Coordination boundary** and **Mental
   model** below.
2. Pick the single most specific reference file from the **Capability index**.
   Do not bulk-read every reference.
3. For concrete delegation briefs, DAG pipelines, and ADK/guardrail skeletons,
   inspect `examples/`.
4. Before launching a multi-agent workflow or tearing down isolated workers,
   walk the **Pre-flight checklist**.

Do not spawn a swarm or graph workflow for work a single prompt, deterministic
script, or fixed two-step pipeline completes reliably.

## Coordination boundary

- **Disjoint file ownership.** Two concurrent writers must never edit the same
  file in a shared workspace. Defer shared index, manifest, and rollup files
  (`README.md`, `INDEX.md`, `llms.txt`) to one sequential governance step.
- **Independent read-only verifier.** Authors must never self-certify
  completion on multi-step or high-risk work. Assign a separate read-only
  verifier with zero edit permissions.
- **Land ephemeral workspaces before teardown.** Never kill or delete a worker
  running in an isolated `share` or `branch` workspace until its commits or
  patches are verified merged/exported into the target branch.
- **Hard stop budgets.** Every lead agent, DAG, and evaluator-optimizer loop
  must carry explicit `max_iterations`, token, or wall-clock caps that stop
  new spawns while reserving budget to synthesize partial findings.

## Mental model -- five invariants you must hold

1. **Start on the lowest rung of the escalation ladder.** Every extra agent
   adds token cost, latency, handoff loss, and coordination failure surface.
   Escalate only when context isolation, parallelism, verifier separation, or
   dynamic negotiation earns the overhead.
2. **Isolate concurrent branches and state deltas.** Fork each parallel child's
   execution branch (`_BranchPath.create_sub_branch`) and audit `state_delta`
   writes via task-local `ContextVar` tracking so sibling intersections surface
   immediately.
3. **Separate recoverable tool hints from hard tripwires.** Use
   `tripwire_triggered` for hard boundary halts, `reject_content` so models can
   recover from benign policy hints, and `raise_exception` for security
   violations. Combine jittered exponential backoff with clamped `retry_after`
   and immediate `is_abort` short-circuits.
4. **Use code DAGs for deterministic fan-out.** When orchestration itself is
   code (10+ homogeneous slices, map-reduce, filter-verify-synthesize), run a
   scripted DAG with mandatory JSON `schema` handoffs and intentional model
   tiering instead of natural-language coordinator narration.
5. **Treat `@mention` as a doorbell, never a CC.** Unaddressed swarm handoffs
   sleep forever; `@all` and coordinator CCs waste quota. Pair async swarms
   with a strictly read-only stall monitor (`<= 1 alert / 3 ticks`, dormant on
   `[done]`) and park workers on the highest *read* sequence number.

## Capability index

Start with the single most specific reference matching your task:

- [01_escalation_ladder_and_scaling.md](references/01_escalation_ladder_and_scaling.md): 8-rung orchestration escalation ladder, five composable blocks, query classification (`straightforward`, `breadth-first`, `depth-first`), subagent count scaling, delegation brief template, and budget stop rules.
- [02_adk_graphs_and_state_tracking.md](references/02_adk_graphs_and_state_tracking.md): Migrating legacy `SequentialAgent`/`ParallelAgent`/`LoopAgent` chains to unified graph `Workflow` APIs, `_BranchPath` isolation, scoped escalation unwinding, `LoopAgent` `before_agent_callback` `escalate` trap fix, and `ContextVar` state-write tracking.
- [03_openai_guardrails_and_retries.md](references/03_openai_guardrails_and_retries.md): Hard input/output `tripwire_triggered`, three-state `tool_guardrails` (`allow`, `reject_content`, `raise_exception`), and bounded exponential backoff with jitter, clamped `retry_after`, and `is_abort` short-circuiting.
- [04_code_dags_and_model_tiering.md](references/04_code_dags_and_model_tiering.md): Deterministic code-driven DAGs (`parallel`/`pipeline`/`phase`), mandatory JSON `schema` validation at stage boundaries, host-side zero-token fan-in, fast/balanced/reasoning model tiering, and ephemeral workspace landing rules.
- [05_message_board_swarms_and_monitors.md](references/05_message_board_swarms_and_monitors.md): Peer-to-peer `@mention` protocol, `since={last_read_seq}` sleep cursor, read-only stall monitor (`<= 1 alert / 3 ticks`, dormant on `[done]`), six critical swarm failure modes and fixes, and RFC 2119 style checklist.
- [06_automation_patterns_and_intake.md](references/06_automation_patterns_and_intake.md): Socratic orchestration architecture intake (`Q1--Q8`), red-flag rejections, and recurring non-LLM task automation patterns (idempotency, file watchers, lock files, UTC cron, backoff, and checkpointing).

## Common task playbooks

| Task | Load Reference | Exit Evidence |
| --- | --- | --- |
| Choose single vs parallel vs swarm | `01_escalation_ladder_and_scaling.md` | Query classified + lowest sufficient rung documented |
| Build a concurrent ADK workflow | `02_adk_graphs_and_state_tracking.md` | Isolated sub-branches + disjoint `ContextVar` write keys |
| Add SDK guardrails and retry policy | `03_openai_guardrails_and_retries.md` | `tripwire_triggered`, 3-state tools, jitter + `is_abort` |
| Run 10+ homogeneous extraction slices | `04_code_dags_and_model_tiering.md` | Typed JSON schemas, zero-token host dedupe, tiered models |
| Coordinate multi-role peer delivery | `05_message_board_swarms_and_monitors.md` | Disjoint paths, `@next-actor`, `1 alert / 3 ticks` monitor |

## High-signal replacements

| Do (`[+]`) | Never (`[-]`) |
| --- | --- |
| Lowest viable rung on the 8-rung ladder | Spawning 5 agents for a 1-file lookup |
| Unified graph `Workflow` + pre-node exit check | `LoopAgent` callback setting `escalate` with no content |
| `tripwire_triggered` + 3-state `tool_guardrails` | Prompt-only safety reminders on tool boundaries |
| Disjoint file ownership + single index rollup | Two parallel writers mutating `README.md` or `INDEX.md` |
| Land `share`/`branch` edits before worker teardown | Deleting isolated workspaces with unmerged commits |
| Single `@next-actor` wakeup + RO stall monitor | Unaddressed handoff posts or coordinator CC storms |

## Reusable template asset

- [assets/workflow-decision-record.md](assets/workflow-decision-record.md): 1-page ADR and EARS governance record template for locking down orchestration rung, disjoint ownership, guardrails, and verification rules before spawning workers.

## Pre-flight checklist before declaring work done

Walk every item before spawning or closing a multi-agent workflow:

- [ ] Lowest sufficient rung on the 8-rung escalation ladder selected (zero 5-agent swarms on 1-file tasks).
- [ ] Query classified (`straightforward`, `breadth-first`, or `depth-first`) with explicit worker counts and stop budget.
- [ ] Every worker brief states owned paths, excluded paths, verified input facts, output schema, and escalation rule.
- [ ] Concurrent authors own strictly disjoint files; shared indexes deferred to one sequential governance step.
- [ ] Parallel runtime branches use isolated sub-branches and `ContextVar`-tracked `state_delta` keys reset in `finally`.
- [ ] Early-exit `LoopAgent` callbacks either use pre-node graph edges or return explicit terminal content alongside `escalate = True`.
- [ ] Runtime SDK guardrails distinguish `tripwire_triggered`, `reject_content`, and `raise_exception`; retries honor `jitter`, clamped `retry_after`, and `is_abort`.
- [ ] Code DAGs validate typed JSON schemas at every boundary and tier models intentionally.
- [ ] Async swarms address handoffs with a single `@next-actor`, park on `last_read_seq`, and attach a read-only stall monitor (`<= 1 alert / 3 ticks`, dormant on `[done]`).
- [ ] All `share` / `branch` worker commits or patches are verified landed before teardown; spawned helpers tracked and cleaned up.
- [ ] Independent read-only verifier checked final outputs and disk state.

Report each check as passed (`[+]`), failed (`[-]`), or not assessed (`[ ]`)
with the exact evidence.

## Conventions used across this skill

- `[+]` = pass / recommended; `[-]` = fail / anti-pattern; `[ ]` = not yet assessed.
- Code snippets use Python standard library only (`contextlib`, `contextvars`, `dataclasses`, `random`).
- Model tier labels (`fast`, `balanced`, `reasoning`) are vendor-neutral; map them to your active provider's authorized tier table.

## Where to look inside this skill

This skill is self-contained -- references explain the *why*, assets hold the
decision record template, and `examples/` shows concrete *how* skeletons:

- `references/` -- capability-indexed playbooks for escalation, ADK graphs, OpenAI guardrails, code DAGs, swarms, and automation.
- `assets/workflow-decision-record.md` -- ADR + EARS sign-off template.
- `examples/code_dag_pipeline/` -- conceptual typed Python DAG combining parallel extraction, zero-token host fan-in, synthesis, and read-only verification.
- `examples/swarm_brief_and_handoff/` -- clean message-board delegation brief, peer handoff, and stall-monitor charter.

Stop and simplify down one rung whenever coordination overhead exceeds the
value of parallelism.
