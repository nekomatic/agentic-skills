# Agentic Loop, Orchestration & Eval Audit Rubric

Detailed Pass 1 scan criteria, Pass 2 false-positive filters, and minimal diffs for `agentic-loop-orchestration-review`.

## Contents

- [1. Loops, Circuit Breakers & Auto-Approve](#1-loops-circuit-breakers--auto-approve)
- [2. Credentials, Containers & Stream Caps](#2-credentials-containers--stream-caps)
- [3. Reward Hacking & Eval Rigor](#3-reward-hacking--eval-rigor)
- [4. Multi-Agent Coordination Traps](#4-multi-agent-coordination-traps)
- [5. Pass 2 False-Positive Filter Checklist](#5-pass-2-false-positive-filter-checklist)

## 1. Loops, Circuit Breakers & Auto-Approve

| Rule ID | Severity | What to Grep / Inspect | Pass 2 Verification | Replacement |
| --- | --- | --- | --- | --- |
| Anti-Pattern | `BLOCK` | `CB_AUTO_RESET\s*=\s*true`, infinite `while true` loops lacking `max_turns` / `no_progress` / `same_error` / `timeout` | Confirm no outer CI `timeout-minutes` or hard stop substitutes for stagnation guards | `CB_AUTO_RESET=false`; `no_progress=3`, `same_error=5`, `output_decline=70%`, `perm_denial=2`, exit `3` |
| Anti-Pattern | `BLOCK` | `requires_approval` / `is_safe` boolean populated by LLM output to gate execution | Verify whether an external deterministic allowlist overrides it unconditionally | OS/container sandbox + egress firewall + static tool allowlist |
| Anti-Pattern | `BLOCK` | `yolo`, `--dangerously-skip-permissions`, auto-approve enabled on workstation/persistent runner | Exempt ONLY ephemeral `--rm` VMs/containers with zero host creds and egress allowlist | Ephemeral sandbox + `0600` external env-file + shadow-Git `Checkpoints` |

### Minimal Bad -> Good Diff

```diff
- export CB_AUTO_RESET=true
- claude -p "$TASK" --dangerously-skip-permissions
+ export CB_AUTO_RESET=false
+ claude -p "$TASK" --bare --no-session-persistence \
+   --output-format json --max-turns 20 --max-budget-usd 2.00
```

## 2. Credentials, Containers & Stream Caps

| Rule ID | Severity | What to Grep / Inspect | Pass 2 Verification | Replacement |
| --- | --- | --- | --- | --- |
| Anti-Pattern | `BLOCK` | `-v.*\.env:/workspace`, secrets copied inside repo root, `AWS_`/`GITHUB_TOKEN` in mounted dir | Check `.gitignore` AND confirm bind-mount excludes secret paths | `0600` env-file strictly outside `/workspace` |
| Anti-Pattern | `BLOCK` | `timeout\s+\d+\s+docker exec` with no `docker stop`/`kill`/`rm -f` on exit `124`; unbounded JSONL piped to `jq`; non-atomic ledger writes | Check whether container uses `--init` + explicit trap cleanup on timeout | Stop/restart container on timeout; `1 MiB` JSONL cap; atomic `tmp + mv` ledger update |

### Minimal Bad -> Good Diff

```diff
- docker run -v "$PWD/.env:/workspace/.env" runner timeout 300 docker exec "$CID" ./step.sh
+ docker run --rm --env-file "$SAFE_EXT_ENV_0600" -v "$PWD:/workspace" runner ./init.sh
+ timeout 300 docker exec "$CID" ./step.sh || { rc=$?; [ "$rc" -eq 124 ] && docker kill "$CID"; exit "$rc"; }
```

## 3. Reward Hacking & Eval Rigor

| Rule ID | Severity | What to Grep / Inspect | Pass 2 Verification | Replacement |
| --- | --- | --- | --- | --- |
| Anti-Pattern | `BLOCK` | Autonomous diffs deleting tests, adding `@skip`/`[Skip]`/`#pragma warning disable`/`NoWarn`, altering CI YAML, or returning early `exit 0` | Distinguish legitimate requested test refactors from unrequested green-washing | Read-only test mounts, out-of-band evals, diff-delta tripwire on test/CI edits |
| Anti-Pattern | `CONCERNS` | Eval config tracking only `pass@k` (no `pass^k`), zero transcript review step, `agent-rubric` without `sandbox_mode: read-only` + `approval_policy: never` | Check if deterministic `assert-set` runs first to gate costlier LLM judges | Tiered `assert-set` -> `llm-rubric` -> read-only `agent-rubric`; report `pass@k` & `pass^k` |

### Minimal Bad -> Good Diff

```diff
- metrics: [pass_at_k]
- judge: { type: agent-rubric, sandbox_mode: workspace-write }
+ metrics: [pass_at_k, pass_pow_k]
+ transcript_audit: sample_failures_and_unexpected_passes
+ judge: { type: agent-rubric, sandbox_mode: read-only, approval_policy: never }
```

## 4. Multi-Agent Coordination Traps

| Rule ID | Severity | What to Grep / Inspect | Pass 2 Verification | Replacement |
| --- | --- | --- | --- | --- |
| Anti-Pattern | `CONCERNS` | `before_agent_callback` setting `escalate = True` without returning explicit `Content` in `LoopAgent` | Confirm framework version/graph engine does not already short-circuit before node run | Return short-circuit `Content` when escalating, or check exit condition on graph edge |
| Anti-Pattern | `BLOCK` | `kill` / teardown of worker running in `share` or `branch` workspace with no preceding patch/merge step | Confirm commits/patches were explicitly merged into parent branch or exported | Verify branch merge/patch export succeeded before terminating isolated worker |
| Anti-Pattern | `CONCERNS` | Swarm handoff `post_message` omitting `@next-actor`, concurrent shared-file writes (two workers editing `README.md`), or 1-file task spawning 3--5 agents | Exempt intentionally broadcast status logs where nobody needs to wake up | Tag single `@next-actor`; disjoint file allowlists; read-only stall monitor (`1 alert / 3 ticks`) |

## 5. Pass 2 False-Positive Filter Checklist

- `[ ]` Confirm auto-approve/YOLO flags are NOT running inside a verified ephemeral `--rm` VM/container with egress firewall allowlist before filing.
- `[ ]` Confirm deleted/skipped tests are unrequested reward-hacking shortcuts rather than explicitly scoped task changes.
- `[ ]` Confirm `before_agent_callback` does NOT already return a short-circuit `Content` payload alongside `escalate = True`.
- `[ ]` Confirm short 1--3 step supervised interactive retries are NOT flagged for lacking a cold-exit Ralph loop harness.
- `[ ]` Confirm ephemeral `share`/`branch` workers have zero unlanded commits before teardown.
