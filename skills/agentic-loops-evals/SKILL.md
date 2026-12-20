---
name: agentic-loops-evals
description: >-
  Design bounded autonomous coding loops, headless CI agent runners, root-cause
  debugging protocols, and tiered evaluation suites. USE FOR: Ralph fresh-context
  loops, atomic tmp+mv ledgers, 1 MiB JSONL stream caps, CLOSED/HALF_OPEN/OPEN
  circuit breakers (3/5/70%/2), 0600 external credentials, docker exec orphan
  reaping, headless CLI exit codes 0-5, Plan and Act shadow-Git checkpoints,
  systematic four-phase debugging, promptfoo tiered graders, pass@k vs pass^k
  metrics, reward-hacking defenses, and transcript auditing. DO NOT USE FOR:
  AGENTS.md and hook configs, plugin manifests, SDD or RPI feature planning,
  multi-agent swarms and ADK graphs, or persistent memory stores.
license: MIT
compatibility: "Stack-agnostic (Linux/macOS/Windows, ephemeral container/VM runners, claude -p, codex exec, gemini -p, promptfoo). Passive technical reference; no shell execution required."
metadata:
  style: tech
---

# Autonomous Loops, Headless CI & Agent Evals

This skill consolidates the stack-agnostic engineering discipline for running
bounded, restartable autonomous coding loops, unattended CI/CD coding agents,
hypothesis-driven root-cause debugging, and rigorous tiered evaluation suites.

## How to use this skill

1. Identify whether you are building a batch loop controller, a headless CI
   workflow, debugging a repeating failure, or grading agent reliability. Read
   the **Safety boundary** and **Mental model** below before changing loop
   configs, container mounts, or eval rubrics.
2. Pick the single most specific reference file from the **Capability index**.
   Do not bulk-read every reference.
3. For lint-clean starter configs demonstrating safe Ralph loops, container
   reaping, and tiered eval suites, inspect `examples/`.
4. Before enabling any unattended schedule or promoting a loop to CI, walk the
   **Pre-flight checklist**.

Never weaken circuit breakers, widen sandbox approvals, place API keys inside
bind-mounted workspaces, or ship an autonomous workflow on `pass@k` alone.

## Safety boundary

- **Externalize permissions and budgets.** Enforce turn caps (`--max-turns`),
  spend caps (`--max-budget-usd`), wall-clock timeouts, and argv allowlists in
  deterministic host code. Never trust model self-assigned `requires_approval`
  flags as a security gate.
- **Keep credentials strictly outside `/workspace`.** Store API keys in a
  host-side `0600` env-file injected outside bind-mounted working trees so
  prompt-injected agents cannot read, print, or commit them.
- **Isolate elevated execution.** Never run `YOLO Mode` or auto-approve flags
  on a developer host or persistent runner. Confine them strictly to ephemeral
  `--rm` containers/VMs with egress firewall allowlists and shadow-Git
  checkpoints.
- **Protect graders and tests from reward hacking.** Mount test harnesses and
  CI workflows read-only (or run hidden holdout tests after agent exit) and
  lock tool-using eval judges to `sandbox_mode: read-only` with
  `approval_policy: never`.

## Mental model -- five invariants you must hold

1. **One micro-task per fresh context kills context rot.** Chat history is
   disposable scratchpad; disk + Git commit history are durable memory. Persist
   loop ledgers atomically (`tmp + os.replace`), cap JSONL parsing at `1 MiB`
   (`1,048,576` bytes), and hash-check protected files before every tick.
2. **Circuit breakers stay `OPEN` until triaged.** Arm `CLOSED` / `HALF_OPEN` /
   `OPEN` transitions at `no_progress = 3`, `same_error = 5`,
   `output_decline = 70%`, and `perm_denial = 2`. Keep `CB_AUTO_RESET = false`.
3. **Host timeouts must reap container processes.** Killing host `docker exec`
   stops only the CLI client; inner processes keep mutating `/workspace`. Use
   one ephemeral container per iteration and kill/stop it explicitly on expiry.
4. **No fixes without root cause.** Complete evidence gathering, pattern
   comparison, and a single falsifiable hypothesis before editing code. After
   `3` failed fix attempts, question the architecture rather than patching a
   fourth time.
5. **Measure consistency (`pass^k`), not just lucky hits (`pass@k`).** A `75%`
   agent scores `pass@3 = 98.4%` yet fails more than half of 3-step autonomous
   sequences (`pass^3 = 42.2%`). Pair `assert-set` -> `llm-rubric` -> read-only
   `agent-rubric` with full transcript audits of both failures and unexpected
   passes.

## Capability index

Start with the single most specific reference matching your task:

- [01_ralph_loops_and_atomic_ledgers.md](references/01_ralph_loops_and_atomic_ledgers.md): Fresh-context Ralph micro-task loop architecture, atomic `tmp + mv` ledger writes, `1 MiB` JSONL stream guard, and pre-loop protected-file integrity checks.
- [02_circuit_breakers_and_antipatterns.md](references/02_circuit_breakers_and_antipatterns.md): `CLOSED`/`HALF_OPEN`/`OPEN` state machine, default thresholds (`3/5/70%/2`), Python breaker helper, and diffs fixing `CB_AUTO_RESET=true`, `YOLO Mode`, and self-assigned `requires_approval`.
- [03_credentials_docker_and_headless_ci.md](references/03_credentials_docker_and_headless_ci.md): `0600` out-of-workspace credentials, `docker exec` timeout orphan reaping, compound-shell command heuristics, headless CLI matrix (`claude -p`, `codex exec`, `gemini -p`, Copilot), deterministic exit codes `0--5`, and `Plan & Act` shadow-Git checkpoints.
- [04_systematic_debugging_four_phases.md](references/04_systematic_debugging_four_phases.md): Four-phase root-cause debugging (`Root Cause -> Pattern Analysis -> Hypothesis & Testing -> Implementation`), multi-component boundary instrumentation, 3-failure architectural reset, red flags, and rationalization table.
- [05_eval_taxonomy_and_tiered_graders.md](references/05_eval_taxonomy_and_tiered_graders.md): Outcome-over-trajectory grading, capability vs regression suites, full transcript reading, tiered `promptfoo` ladder (`assert-set`, structured JSON `llm-rubric`, read-only `agent-rubric`), `copy_working_dir` isolation, and prompt-injection defense.
- [06_pass_k_reward_hacking_and_governance.md](references/06_pass_k_reward_hacking_and_governance.md): `pass@k` vs `pass^k` math and Python helper, reward-hacking and test-tampering diff-delta scanner rules, token/cost/latency budget governance, redacted tracing, code vs prose slop separation, and read-only verifier separation.
- [07_gated_iteration_pipeline_checklists.md](references/07_gated_iteration_pipeline_checklists.md): End-to-end 6-phase autonomous iteration, CI, and eval pipeline with `GATE-1/2/3`, per-phase `[ ]` exit checklists, and sign-off template.

## Common task playbooks

| Task | Load Reference | Exit Evidence |
| --- | --- | --- |
| Build a fresh-context batch loop | `01_ralph_loops_and_atomic_ledgers.md`, `02_circuit_breakers_and_antipatterns.md` | Atomic `tmp + mv` ledger, `1 MiB` cap, `CB_AUTO_RESET=false` |
| Harden a headless CI agent job | `03_credentials_docker_and_headless_ci.md` | `0600` external creds, `--max-turns`, orphan reap, exit `0--5` |
| Diagnose a stubborn defect | `04_systematic_debugging_four_phases.md` | Boundary logs, single hypothesis, repro test, 3-failure check |
| Benchmark agent reliability | `05_eval_taxonomy_and_tiered_graders.md`, `06_pass_k_reward_hacking_and_governance.md` | `assert-set` -> `llm-rubric` -> RO `agent-rubric`, `pass^k`, transcripts |

## High-signal replacements

| Do (`[+]`) | Never (`[-]`) |
| --- | --- |
| 1 micro-task per fresh process + `tmp + mv` ledger | Growing single loop chat or in-place JSON overwrite |
| `CLOSED`/`HALF_OPEN`/`OPEN` (`3/5/70%/2`), `CB_AUTO_RESET=false` | Blind auto-reset loops burning unbounded budget |
| `0600` external env-file + `--rm` container reap | Secrets inside `/workspace` or bare `timeout docker exec` |
| Host-enforced argv allowlists + egress firewall | Model self-assigned `requires_approval` or host `YOLO Mode` |
| Tiered graders + `pass^k` + full transcript review | `pass@k`-only metrics with unread transcripts |
| Read-only test mounts + diff-delta suppression check | Reward hacking via deleted/skipped tests or early `exit 0` |

## Pre-flight checklist before declaring work done

Walk every item before launching an unattended loop, CI agent job, or eval run:

- [ ] Loop executes one micro-task per fresh process exit; progress ledger writes use atomic `tmp + os.replace`.
- [ ] Streaming JSONL parsing is capped at `1 MiB` (`1,048,576` bytes) with safe text fallback.
- [ ] Protected harness, test, and CI workflow files are hash-checked or mounted read-only.
- [ ] Circuit breaker armed (`no_progress=3`, `same_error=5`, `output_decline=70%`, `perm_denial=2`) with `CB_AUTO_RESET=false`.
- [ ] Credentials live in a host-side `0600` env-file strictly outside bind-mounted `/workspace`.
- [ ] Timed-out container executions stop/kill/recreate the container so zero orphan writers remain.
- [ ] Headless CLI uses stateless flags (`--bare`, `--no-session-persistence`, ephemeral `exec`), `--max-turns`, `--max-budget-usd`, outer `timeout-minutes`, and distinct exit codes `0--5`.
- [ ] Auto-approve / `YOLO Mode` is absent outside ephemeral `--rm` containers/VMs with egress allowlists; `requires_approval` is never model-assigned.
- [ ] Eval trials run in isolated copies (`copy_working_dir`), execute deterministic `assert-set` first, and lock `agent-rubric` judges to `sandbox_mode: read-only` + `approval_policy: never`.
- [ ] Both `pass@k` and `pass^k` are reported, and full transcripts are sampled for failed and unexpectedly passing runs.
- [ ] Autonomous diffs are scanned for deleted tests, skip/ignore injections, lint suppressions, and CI tampering.
- [ ] Telemetry redacts raw prompts, PII, and secrets by default.

Report each check as passed (`[+]`), failed (`[-]`), or not assessed (`[ ]`)
with exact command, target directory, and observed output.

## Conventions used across this skill

- `[+]` = pass / recommended; `[-]` = fail / anti-pattern; `[ ]` = not yet assessed.
- Exit-code convention (`0--5`): check the exact mapping in your loop controller (see `references/03_credentials_docker_and_headless_ci.md` and `references/07_gated_iteration_pipeline_checklists.md` for standard CI routing).
- Code snippets use Python standard library only (`dataclasses`, `json`, `math`, `os`, `pathlib`, `tempfile`).

## Where to look inside this skill

This skill is self-contained -- references explain the *why* and `examples/`
shows lint-clean *how* skeletons:

- `references/` -- capability-indexed playbooks for Ralph loops, circuit breakers, containers, headless CI, debugging, and evals.
- `examples/ralph_loop_controller/` -- safe fresh-context loop shell wrapper with external `0600` env-file, `CB_AUTO_RESET=false`, `1 MiB` JSONL guard, bounded caps, and container orphan reaping.
- `examples/promptfoo_tiered_eval/` -- minimal tiered eval config combining `assert-set`, structured JSON `llm-rubric`, read-only `agent-rubric`, `repeat`/`pass^k`, and transcript output capture.
- `examples/atomic_ledger_helper/` -- tiny stdlib Python module implementing atomic `tmp + os.replace` ledger writes, circuit-breaker evaluation, and `pass@k` / `pass^k` reporting.

Stop and escalate to a human whenever a circuit breaker opens, a diff triggers
reward-hacking rules, or three systematic debugging attempts fail on the same
root cause.
