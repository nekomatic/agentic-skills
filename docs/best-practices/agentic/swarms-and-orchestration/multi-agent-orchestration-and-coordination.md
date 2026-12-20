# Multi-Agent Orchestration, Subagents, Swarms & Staged Workflows (Stack-Agnostic)

- **Domain**: `agentic-workflows` (Stage 3, stack-agnostic)
- **Target Scope**: General AI agent orchestration ("how work is done") -- independent of language or runtime stack
- **Side**: Orchestration / Tooling / Multi-Agent Systems (single prompt, subagents, DAGs, swarms, runtime SDKs)
- **Justification Rubric**: [`../methodology.md`](../../methodology.md) (5-Pillar Rubric)
- **Primary Evidence**: `INV-016/04` (`P01`--`P16`) (`google/adk-python @ 0a39bd4` Apache-2.0, `openai/openai-agents-python @ c671013` MIT, `anthropics/claude-cookbooks @ 6456e20` MIT, plus local Antigravity `run-workflow` / `swarm_monitor` specs)
- **License Hygiene**: All three newly cloned upstream repos are permissive OSS (`Apache-2.0` / `MIT`); illustrative snippets below are minimal and original.

---

## 1. Context & When to Apply

Apply this document when deciding **whether** to spawn multiple agents, choosing
the right coordination topology, enforcing disjoint file and state ownership,
bounding loops/budgets, adding input/tool guardrails, or preventing silent
swarm deadlocks. Always start on the **lowest rung** that reliably completes
the task -- multi-agent coordination multiplies token cost, latency, and
failure surface.

### The 8-Rung Orchestration Escalation Ladder

| Rung | Pattern | Control Flow | Context Isolation | Best-Fit Workload | Avoid When |
| ---: | --- | --- | --- | --- | --- |
| 1 | **Single Prompt / Agent** | One loop | Shared window | Small edit, direct lookup, 1-file fix | Multiple independent workstreams or self-audit bias |
| 2 | **Prompt Chaining / Routing** | Fixed code pipeline | Fresh step I/O | `Draft -> Check -> Format` or intent routing | Open-ended research needing adaptive replanning |
| 3 | **Parallel Subagents** | Fan-out / join | Isolated child windows | Breadth-first reads, reviews, disjoint edits | Coupled edits sharing files or invariants |
| 4 | **Orchestrator-Workers** | Lead splits -> delegates -> merges | Lead holds plan; workers hold slice | Dynamic multi-angle research/implementation | Trivial 1-source lookup (overhead wastes tokens) |
| 5 | **Evaluator-Optimizer** | Author <-> critic w/ `max_iterations` | Separate author & critic turns | Strict rubric/spec refinement, test-fix loops | Unbounded loops with vague exit criteria |
| 6 | **Code-Driven DAG** | `parallel`/`pipeline`/`phase` + JSON `schema` | Explicit schema-validated handoffs | 10+ homogeneous slices, model tiering | Free-form peer-to-peer negotiation |
| 7 | **Message-Board Swarm** | Event-driven peers + `@mention` + monitor | Per-worker history + shared board | Long multi-role delivery (build -> verify -> merge) | Short linear tasks (coordinator overhead dominates) |
| 8 | **Graph / SDK Handoffs** | Specialist delegation w/ guardrails & sessions | Explicit branch/session state | Production conversational/tool-using multi-agent apps | Ad-hoc coding tasks without runtime SDK needs |

---

## 2. Decision & Justification Matrix (`[+]`, `[ ]`, `[-]`)

| ID | Status | Decision Summary | 5-Pillar Rationale Summary |
| --- | --- | --- | --- |
| `BP-01` | `[+]` | Classify queries (`straightforward` / `breadth-first` / `depth-first`) and escalate strictly up the 8-rung ladder | `[P3/P5]` Prevents wasteful fan-out and token bloat (`claude-cookbooks` `P01`--`P03`) |
| `BP-02` | `[+]` | Enforce budget/time stop rules, `max_iterations`, and model tiering on fan-out work | `[P3/P5]` Eliminates runaway loops and lowers cost cleanly (`P04`, `P13`) |
| `BP-03` | `[+]` | Enforce disjoint file ownership, sub-branch isolation (`_BranchPath`), and `ContextVar` state-write tracking | `[P1/P4]` Eliminates concurrent edit clobbering and hidden shared-state races (`P06`, `P08`) |
| `BP-04` | `[+]` | Separate read-only verifier from author, and pair async swarms with a read-only stall monitor | `[P1/P2/P4]` Kills self-certification bias and silent deadlocks (`P15`) |
| `BP-05` | `[+]` | Enforce hard `tripwire_triggered` guardrails + 3-state tool guardrails (`allow` / `reject_content` / `raise_exception`) | `[P1/P2]` Short-circuits unsafe inputs/tools cleanly without brittle prompt-only pleas (`P10`, `P11`) |
| `BP-06` | `[+]` | Use bounded, normalized retry backoff (`initial_delay`, `max_delay`, `multiplier`, `jitter`, `retry_after`) + schema-validated handoffs | `[P1/P3/P4]` Prevents thundering-herd retries and malformed inter-agent payloads (`P12`, `P13`) |
| `CP-01` | `[ ]` | Migrate linear ADK classes (`SequentialAgent`/`ParallelAgent`/`LoopAgent`) to unified graph `Workflow` engines | `[P4/P5]` Preferred for complex evolving topologies; legacy classes still work for simple static flows (`P05`) |
| `CP-02` | `[ ]` | Scoped escalation unwinding (only direct sub-agent escalations exit enclosing parallel workflows) | `[P1/P4]` Needed in nested parallel graphs so leaf errors do not abort unrelated branches unexpectedly (`P07`) |
| `CP-03` | `[ ]` | Choose message-board swarms over code DAGs only when roles negotiate dynamically | `[P3/P4/P5]` Swarms fit multi-role delivery; DAGs beat swarms on deterministic homogeneous fan-out |
| `AP-01` | `[-]` | Over-orchestrating trivial queries (spawning 3--5 agents for a 1-file lookup) | `[P3/P5]` Multiplies latency, cost, and synthesis hallucinations (`P02`, `P03`) |
| `AP-02` | `[-]` | Concurrent shared-file edits or untracked shared state mutations across parallel workers | `[P1/P4]` Produces silent overwrites, broken indexes, and non-deterministic failures (`P06`, `P08`) |
| `AP-03` | `[-]` | `LoopAgent` `before_agent_callback` setting `escalate` without returning content | `[P1/P3]` Trap: sub-agent still executes once despite escalation signal (`adk-python` `P09`) |
| `AP-04` | `[-]` | Deleting ephemeral `share`/`branch` worker workspaces before landing patches/commits | `[P1/P4]` Permanently loses completed worker edits (`run-workflow` `P14`) |
| `AP-05` | `[-]` | Unaddressed board posts / missing `@mention` wakeup (silent stall trap) | `[P1/P5]` Waiting peers sleep indefinitely until manually nudged (`swarm_monitor` `P16`) |

---

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### `[+] BP-01`: Classify Work & Climb the Ladder Minimally
- **Why Best Practice**: Classifying incoming requests as `straightforward`, `breadth-first`, or `depth-first` *before* delegating stops needless agent spawning (`anthropics/claude-cookbooks @ 6456e20`, `patterns/agents/prompts/research_lead_agent.md` L12--L29). Typical scaling bounds: `1` worker for simple lookups, `2--3` for standard comparisons, `3--5` for medium multi-angle investigations -- each with crisp, non-overlapping boundaries (`P03`).
- **Why Not Alternatives**: Defaulting every task to a swarm or orchestrator burns 4--10x tokens and adds merge errors with zero quality gain on single-file work.

### `[+] BP-02`: Budget Stop Rules, `max_iterations` & Model Tiering
- **Why Best Practice**: Define explicit stopping criteria before launch: cease spawning new workers when nearing budget/time limits and synthesize gathered findings immediately (`P04`). In code-driven DAGs (`P13`), pin lightweight fast models for high-fan-out extraction/triage and reserve frontier reasoning models for synthesis, planning, and final adversarial review.
- **Why Not Alternatives**: Unbounded evaluator-optimizer loops oscillate endlessly on subjective rubrics and exhaust API quotas.

### `[+] BP-03`: Disjoint File Ownership, Branch Isolation & State-Write Auditing
- **Why Best Practice**: Give every concurrent worker an explicit disjoint file allowlist (and defer shared indexes like `README.md`, `INDEX.md`, or manifests to a single governance step). At runtime inside agent frameworks, isolate concurrent branches via dedicated sub-branch paths (`_BranchPath.create_sub_branch`, `google/adk-python @ 0a39bd4`, `parallel_agent.py` L54--L65) and audit written keys via `ContextVar`-scoped state trackers (`_state_write_tracker.py` L25--L51).
- **Why Not Alternatives**: Optimistic concurrent writes to the same file or state key silently drop earlier updates and create unreproducible race bugs.

```python
# Minimal original illustration: ContextVar-scoped write-ownership audit (inspired by P08)
from contextvars import ContextVar

_allowed_keys: ContextVar[frozenset[str]] = ContextVar("allowed_keys", default=frozenset())

def record_state_write(key: str, value: object, store: dict[str, object]) -> None:
    allowed = _allowed_keys.get()
    if key not in allowed:
        raise PermissionError(f"Worker attempted write to unowned state key: {key!r}")
    store[key] = value
```

### `[+] BP-04`: Separate Read-Only Verifier & Timer-Based Stall Monitor
- **Why Best Practice**: Authors suffer confirmation bias and cannot reliably certify their own output. Route completed artifacts to an independent **read-only verifier** checking disk state, links, tests, schemas, and policy gates. On asynchronous swarms, attach a dedicated read-only **stall monitor** that checks member states (`waiting`/`stopped`/`working`), never edits code or takes over work, sends **at most 1 nudge per 3 ticks**, and goes dormant once `[done]` posts (`swarm_monitor/SKILL.md` L17--L26, L53--L100).
- **Why Not Alternatives**: Polling loops in the coordinator waste context/quota; letting authors self-certify ships broken links, skipped checks, and hallucinated completions.

### `[+] BP-05`: Hard Tripwires & Three-State Tool Guardrails
- **Why Best Practice**: Enforce safety policies structurally in code rather than begging inside system prompts. Input/output guardrails expose a hard **`tripwire_triggered: bool`** that halts execution immediately (`openai/openai-agents-python @ c671013`, `src/agents/guardrail.py` L20--L80). Tool guardrails distinguish three explicit outcomes (`src/agents/tool_guardrails.py` L48--L79):
  - **`allow`**: execute the tool call normally.
  - **`reject_content`**: skip execution and return a structured soft-rejection message so the model can recover safely.
  - **`raise_exception`**: halt the run immediately on severe policy violations or prompt-injection attempts.
- **Why Not Alternatives**: Boolean-only tool checks force a bad choice between crashing recoverable user mistakes or silently ignoring critical security violations.

```yaml
# Minimal original illustration: structured handoff & guardrail policy contract
workflow:
  max_iterations: 4
  budget_stop_rule: "synthesize immediately at 80% budget or deadline"
  verifier: read_only_separate_agent
  guardrails:
    input_tripwire: fail_closed
    tool_outcomes: [allow, reject_content, raise_exception]
  retry:
    initial_delay_s: 0.5
    max_delay_s: 15.0
    multiplier: 2.0
    jitter: true
    respect_retry_after: true
```

### `[+] BP-06`: Normalized Retry Backoff & Schema-Validated DAG Handoffs
- **Why Best Practice**: Model/API retry policies should normalize `is_abort` and server `retry_after` headers alongside bounded exponential backoff with jitter (`initial_delay`, `max_delay`, `multiplier`, `jitter`; `openai-agents-python @ c671013`, `src/agents/retry.py` L16--L80). In code-driven DAGs (`P13`), require a strict JSON `schema` on every step handoff so downstream stages receive typed, validated payloads rather than brittle prose.
- **Why Not Alternatives**: Free-form text handoffs force downstream regex parsing and silently propagate missing fields or formatting drift.

### `[ ] CP-01`: Migrating Linear ADK Agents to Graph-Based `Workflow` Engines
- **Apply Only When**: Building new multi-step orchestrations with branching, loops, or resumable state (`google/adk-python @ 0a39bd4`, `loop_agent.py` L58--L61 notes linear workflow classes transitioning toward graph `Workflow` engines).
- **Do NOT Apply When**: Maintaining tiny, stable two-step sequences where migration adds churn without benefit.
- **Why Conditional**: Graph workflows give explicit edge control and observability at the cost of a slightly heavier definition model.

### `[ ] CP-02`: Scoped Escalation Unwinding in Nested Parallel Flows
- **Apply Only When**: Parallel sub-branches run independently and a leaf abort should unwind *only* its direct enclosing workflow unless explicitly propagated (`parallel_agent.py` L68--L74).
- **Do NOT Apply When**: A critical security/tripwire violation must abort the entire run globally.
- **Why Conditional**: Preserves partial progress on transient branch faults while risking silent partial failure if callers ignore branch error statuses.

### `[ ] CP-03`: Message-Board Swarms vs. Code-Driven DAGs
- **Apply Only When**: Heterogeneous roles (analysts, builders, governance, verifier) must dynamically request clarifications, hand off artifacts, and adapt mid-flight.
- **Do NOT Apply When**: Running 10+ identical file/module slices or strict CI pipelines (use a code DAG `Rung 6` for lower overhead and deterministic retries).
- **Why Conditional**: Swarms excel at adaptive coordination; DAGs excel at repeatable throughput.

---

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### `[-] AP-01`: Over-Orchestrating Trivial Queries
- **What It Looks Like**: Spawning a coordinator plus 3--5 workers for a 1-file edit or direct fact lookup.
- **Why It Is a Bad Practice**: Coordination latency, token spend, and conflicting summaries degrade outcomes compared to a single focused prompt (`P02`, `P03`).
- **Replace With**: Apply the query-type check first; keep `straightforward` work on Rung 1.

### `[-] AP-02`: Concurrent Shared-File Edits & Untracked State Mutations
- **Why It Is a Bad Practice**: Produces last-writer-wins corruption and broken cross-references (`P06`, `P08`).
- **Replace With**: Partition strictly disjoint file lists; isolate shared indexes into a single post-build governance step; enforce `ContextVar` state-write ownership checks.

### `[-] AP-03`: `LoopAgent` `before_agent_callback` `escalate` Trap (`P09`)
- **What It Looks Like**: Setting `escalate` inside `before_agent_callback` **without returning content** (`google/adk-python @ 0a39bd4`, `loop_agent.py` L68--L71).
- **Why It Is a Bad Practice**: The framework still executes the sub-agent once before exiting the loop, risking unintended side effects or wasted tool/model calls.
- **Replace With**: Return explicit short-circuit content when setting `escalate`, or enforce exit checks via an explicit graph condition edge before entering the node.

### `[-] AP-04`: Ephemeral `share`/`branch` Workspace Loss (`P14`)
- **What It Looks Like**: Killing or tearing down a worker running in an isolated `share`/`branch` workspace before merging/landing its commits or patches (`run-workflow/SKILL.md` L75--L81).
- **Why It Is a Bad Practice**: Cleanup deletes the ephemeral copy permanently, erasing verified edits.
- **Replace With**: Require explicit patch-export / branch-merge confirmation before terminating any isolated worker.

### `[-] AP-05`: Missing `@mention` Wakeup / Silent Stall Trap (`P16`)
- **What It Looks Like**: Posting a result or handoff to a shared board without tagging `@next-actor` (`swarm_monitor/SKILL.md` L61--L86).
- **Why It Is a Bad Practice**: Event-driven waiting peers ignore unaddressed messages and sleep indefinitely.
- **Replace With**: Always tag the single next actor (`@verifier`, `@author`, or `@coordinator [done]` on final delivery) and keep a read-only stall monitor active on long swarms.

---

## 5. Production Hardening & Review Checklist

- `[ ]` Query classified (`straightforward` / `breadth-first` / `depth-first`) and placed on the **lowest viable rung** of the 8-rung ladder.
- `[ ]` Explicit `max_iterations`, budget/time stop rule, and model tiering defined before fan-out.
- `[ ]` Every concurrent worker owns a **disjoint** set of files (shared indexes reserved for a single governance pass).
- `[ ]` Ephemeral `share`/`branch` workspaces explicitly landed/merged before worker cleanup.
- `[ ]` Separate **read-only verifier** validates final artifacts independently of the author.
- `[ ]` Guardrails implement hard `tripwire_triggered` short-circuits and 3-state tool outcomes (`allow` / `reject_content` / `raise_exception`).
- `[ ]` Model retries apply bounded exponential backoff + jitter + `retry_after`/`is_abort` normalization.
- `[ ]` Every handoff message explicitly `@mentions` the next acting role, with a read-only stall monitor (`max 1 alert / 3 ticks`, dormant on `[done]`).

---

## 6. Source Citations

- Methodology & 5-Pillar Rubric: [`../methodology.md`](../../methodology.md)
- Primary Investigation: `INV-016/04` (`04-multi-agent-orchestration-and-coordination.md`, `P01`--`P16`)
- Attributed Upstream Repos & Specs:
  - `anthropics/claude-cookbooks` (`main @ 6456e20`, MIT): `patterns/agents/README.md`, `patterns/agents/prompts/research_lead_agent.md`
  - `google/adk-python` (`main @ 0a39bd4`, Apache-2.0): `src/google/adk/agents/loop_agent.py`, `parallel_agent.py`, `_state_write_tracker.py`
  - `openai/openai-agents-python` (`main @ c671013`, MIT): `src/agents/guardrail.py`, `tool_guardrails.py`, `retry.py`
  - Local Antigravity builtin skill specs (read-only): `builtin/skills/run-workflow/SKILL.md`, `builtin/skills/swarm_monitor/SKILL.md`
