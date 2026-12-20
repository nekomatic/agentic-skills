# Gated 6-Phase Iteration, CI & Eval Pipeline

## Contents

- [Phase Flow & Stop-Gates](#phase-flow--stop-gates)
- [Phase 1: Pre-Flight Integrity (0600 External Creds)](#phase-1-pre-flight-integrity-0600-external-creds)
- [Phase 2: Circuit Breaker Arm (3/5/70%/2)](#phase-2-circuit-breaker-arm-35702)
- [Phase 3: Bounded Fresh-Context Iteration](#phase-3-bounded-fresh-context-iteration)
- [Phase 4: 3-Retry Step-Back Check](#phase-4-3-retry-step-back-check)
- [Phase 5: Tiered Eval & Transcript Audit](#phase-5-tiered-eval--transcript-audit)
- [Phase 6: Cleanup & Exit Codes (0--5)](#phase-6-cleanup--exit-codes-0--5)
- [Sign-Off Template](#sign-off-template)

## Phase Flow & Stop-Gates

```text
1. Pre-Flight Integrity -> 2. Circuit Breaker Arm -> 3. Fresh-Context Iteration
   -> 4. 3-Retry Step-Back Check -> 5. Tiered Eval & Transcript Audit
   -> 6. Cleanup & Exit Code 0--5
```

| Gate | Trigger | Required Before Proceeding |
| --- | --- | --- |
| GATE-1 (Sandbox & Creds) | First unattended launch, egress change, or volume mount change | Ephemeral VM/container, `0600` external env-file, read-only test mount |
| GATE-2 (Breaker Trip / Pivot) | Breaker `OPEN`, reward-hack diff alert, or 3 failed retries | Human root-cause review, transcript check, explicit reset/pivot |
| GATE-3 (CI Promotion) | Promoting loop into scheduled CI/CD or auto-merge | Demonstrated `pass^k`, bounded caps, exit-code alerting |

## Phase 1: Pre-Flight Integrity (0600 External Creds)

- [ ] **GATE-1** approved before unattended execution.
- [ ] Pre-loop integrity hashes recorded for `AGENTS.md`, CI workflows, tests, and evals.
- [ ] API keys loaded strictly from host `0600` env-file outside `/workspace`.
- [ ] Ephemeral container/VM isolated with egress firewall allowlist; zero bare-host `YOLO Mode`.
- [ ] Test harnesses mounted read-only; tool allowlist enforced externally.

## Phase 2: Circuit Breaker Arm (3/5/70%/2)

- [ ] Breaker armed (`no_progress=3`, `same_error=5`, `output_decline=70%`, `perm_denial=2`).
- [ ] `CB_AUTO_RESET=false` confirmed.
- [ ] Stateless headless flags (`--bare`, `--no-session-persistence`, ephemeral `exec`), `--max-turns`, `--max-budget-usd`, and `timeout-minutes` configured.
- [ ] JSONL parser capped at `1,048,576` bytes (1 MiB) with plain-text fallback.

## Phase 3: Bounded Fresh-Context Iteration

- [ ] One micro-task executed per fresh process exit.
- [ ] Progress ledger updated atomically via `tmp + os.replace`.
- [ ] Shadow-Git checkpoint or commit tag recorded per accepted micro-task.
- [ ] Protected-file integrity re-verified after each step.

## Phase 4: 3-Retry Step-Back Check

- [ ] After 3 failed attempts, stop patching and perform first-principles reset.
- [ ] Diff-delta monitor checked for deleted tests, skips, suppressions, or CI edits.
- [ ] **GATE-2** approved before resetting an `OPEN` breaker or pivoting.

## Phase 5: Tiered Eval & Transcript Audit

- [ ] Tier 1 deterministic `assert-set` passed first.
- [ ] Tier 2 structured JSON `llm-rubric` calibrated against human samples.
- [ ] Tier 3 `agent-rubric` locked to `sandbox_mode: read-only`, `approval_policy: never`.
- [ ] Both `pass@k` and `pass^k` computed and reported.
- [ ] Full transcripts sampled for failed and unexpectedly passing runs.

## Phase 6: Cleanup & Exit Codes (0--5)

- [ ] Timed-out containers explicitly stopped/killed/recreated (zero orphan writers).
- [ ] Ephemeral credentials revoked/unmounted; logs scrubbed of secrets/PII.
- [ ] Deterministic exit code emitted (`0..5`).
- [ ] **GATE-3** approved before recurring CI/CD promotion.

## Sign-Off Template

```markdown
### Autonomous Loop & Eval Summary
- Batch / CI Job: {id} | CLI: claude -p | codex exec | gemini -p | copilot
- Phase Reached: {1..6} | Status: [+] COMPLETE | [ ] AWAITING GATE-{1|2|3} | [-] ESCALATED
- Exit Code: {0|1|2|3|4|5} | Breaker: CLOSED | HALF_OPEN | OPEN | CB_AUTO_RESET=false [ ]
- Safety: 0600 External Creds [ ] | Read-Only Tests [ ] | Orphan Reap [ ] | 1 MiB Cap [ ]
- Evals: assert-set {P/F} | llm-rubric {P/F/N/A} | agent-rubric[RO] {P/F/N/A} | pass@k={%} pass^k={%}
- Transcript Audit: Failures [ ] | Unexpected Passes [ ] | Diff-Delta Clean [ ]
```
