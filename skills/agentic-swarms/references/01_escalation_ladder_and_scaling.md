# 8-Rung Escalation Ladder, Query Classification & Budget Stops

Every extra agent adds token cost, latency, handoff loss, and coordination
bugs. Start at **Rung 1** and escalate only when independence, context
isolation, verifier separation, or dynamic negotiation earns the overhead.

## Eight-Rung Orchestration Escalation Ladder

| Rung | Pattern | Control Flow | Best-Fit Workload | Avoid When |
| ---: | --- | --- | --- | --- |
| 1 | Single Prompt / Agent | One loop | Lookup, small 1-file edit | Multiple independent streams |
| 2 | Prompt Chaining / Routing | Deterministic code | Fixed `Draft -> Check -> Format` | Needs adaptive replanning |
| 3 | Parallel Subagents | Fan-out / join | Independent reads, disjoint edits | Coupled shared-file edits |
| 4 | Orchestrator-Workers | Lead delegates & synthesizes | Dynamic breadth/depth research | Simple 1-source query |
| 5 | Evaluator-Optimizer | Author-critic (`max_iterations`) | Rubric refinement, fix loops | Vague exit criteria |
| 6 | Code-Driven DAG | Scripted `parallel`/`pipeline`/`phase` | 10+ homogeneous slices, model tiering | Free-form peer negotiation |
| 7 | Message-Board Swarm | `@mention` peers + monitor | Multi-role build, verify, governance | Short linear task |
| 8 | ADK / SDK Graph Handoffs | Runtime SDK + guardrails | Production tool-using agent apps | Ad-hoc coding tasks |

Five composable blocks -- *Chaining*, *Routing*, *Parallelization*,
*Orchestrator-Workers*, and *Evaluator-Optimizer* -- cover most reliable
automation without fragile open-ended autonomy.

## Query Classification & Subagent Scaling

Classify every request **before** spawning workers:

| Query Type | Shape | Subagent Count | Example |
| --- | --- | --- | --- |
| `straightforward` | Single fact, known file, narrow fix | `1` (often zero fan-out) | Rename helper, read config key |
| `breadth-first` | Independent slices across N modules/repos | `2--3` parallel | Compare 3 frameworks or audit 3 modules |
| `depth-first` | Multi-layer synthesis & cross-check | `3--5` parallel | Architecture RFC, cross-repo census |

Scale down and serialize whenever slices share heavy mutable state.

## Delegation Brief Template

```text
Delegation Brief:
- Role & Scope:   Own ONLY {exact paths/modules}. Do NOT edit {excluded paths}.
- Input Facts:    Attach verified commit SHAs, file paths, or prior findings
                  (workers start cold with zero parent conversation history).
- Deliverable:    Exact output schema/file format and verification command.
- Stop Budget:    Stop spawning tool calls/subagents once core criteria are
                  satisfied or max_turns / max_budget_usd is reached.
- Escalation:     Report blockers immediately instead of guessing or looping.
```

## Hard Budget & Synthesis-Reserve Stop Rule

```text
if remaining_budget < reserve_for_synthesis:
    spawn_enabled = false
    return synthesize(completed_findings, open_gaps=pending_slices)
```

Reserve synthesis budget upfront so runs degrade gracefully with flagged gaps
instead of timing out with zero output.

## Checklist

- [+] Lowest sufficient rung selected on the 8-rung ladder.
- [+] Query classified (`straightforward`, `breadth-first`, `depth-first`) before spawning.
- [+] Disjoint scope, output schema, and stop budget stated in every worker brief.
- [-] Never assign overlapping vague prompts ("research everything about X") to 4 peers.
