# Iterative Loops, Headless CI/CD Automation & Agent Evals (Stack-Agnostic)

- **Domain**: `agentic-workflows` (Stage 3 -- stack-agnostic "how work is done")
- **Target Scope**: Cross-stack autonomous agent loops, headless CLI CI/CD automation, sandboxing, and evaluation harnesses
- **Side**: Orchestration / CI/CD / Evaluation Tooling
- **Justification Rubric**: [`../methodology.md`](../../methodology.md) (5-Pillar Rubric)
- **Primary Evidence**: `INV-016/05` (`P01`--`P16`)
- **License Hygiene**: All cited repositories (`frankbria/ralph-claude-code` MIT, `promptfoo/promptfoo` MIT, `cline/cline` Apache-2.0) are permissive OSS. All snippets below are minimal, original, license-clean illustrations.

---

## 1. Context & When to Apply

Apply this document whenever automating repetitive coding/review work with
autonomous AI loops, invoking coding agents headlessly inside CI/CD pipelines,
configuring sandboxed permission boundaries, or measuring agent reliability with
automated evaluation suites. These patterns are **stack-agnostic** and govern
*how agentic work is bounded, isolated, executed, and graded* regardless of
target language or framework.

### Loop Strategy & Headless Agent Control Matrices

| Strategy | Context Lifetime | Stagnation / Doom-Loop Guard | Rollback Safety | Best Fit |
| --- | --- | --- | --- | --- |
| **Fresh-Context Ralph Loop** | 1 micro-task per process exit (0% context rot) | `CLOSED`/`HALF_OPEN`/`OPEN` breaker (`no_progress=3`, `same_error=5`, `output_decline=70%`) | Git commits + pre-loop file integrity | Repetitive backlog, migration, or test-fix batches |
| **In-Context Retry Loop** | Single growing session | Weak (risks context bloat & reward hacking) | Weak unless checkpointed | Short 1--3 step interactive debugging |
| **3-Retry Step-Back Protocol** | Session + explicit abstraction reset | Hard cap at 3 failed attempts -> summarize & pivot or escalate | Git diff / manual review | Novel bugs where retries repeat flawed assumptions |
| **Plan & Act + Checkpoints** | Split planning -> execution context | Mode boundary blocks premature edits | Shadow-Git `Restore Files` / `Task Only` / `Both` | Multi-file interactive feature delivery |

| Control | Claude Code (`claude -p`) | Codex CLI (`codex exec`) | Gemini CLI (`gemini -p`) | Copilot Coding Agent |
| --- | --- | --- | --- | --- |
| **Structured Output** | `--output-format json` / `stream-json` | `--json` (JSONL) / `--output-schema` | `--output-format json` / `stream-json` | Draft PR + session log |
| **Permission / Sandbox** | `--permission-mode`, `--allowedTools` | `--sandbox read-only\|workspace-write` | `--approval-mode` (unattended auto-denies) | Isolated VM + egress firewall allowlist |
| **Clean / Bounded Run** | `--bare`, `--no-session-persistence`, `--max-turns`, `--max-budget-usd` | Ephemeral `exec` + CI `timeout-minutes` | Policy rules + CI `timeout-minutes` | Curated allowlist + human PR merge gate |

---

## 2. Decision & Justification Matrix (`[+]`, `[ ]`, `[-]`)

Total: **14 decisions** (`6` `[+]` Best Practices, `3` `[ ]` Conditional Patterns, `5` `[-]` Anti-Patterns).

| ID | Status | Decision Summary | 5-Pillar Rationale Summary |
| --- | --- | --- | --- |
| `BP-01` | `[+]` | Run fresh-context Ralph loops with atomic `tmp+mv` progress ledgers, pre-loop file integrity checks, and `1 MiB` JSONL parse caps | `[P1/P2/P3/P5]` Eliminates context rot, prevents corrupted ledgers, protects critical files, bounds parser memory (`P01`--`P04`) |
| `BP-02` | `[+]` | Enforce `CLOSED`/`HALF_OPEN`/`OPEN` circuit breaker (`no_progress=3`, `same_error=5`, `output_decline=70%`, `perm_denial=2`) + 3-Retry Step-Back | `[P1/P3/P5]` Halts runaway spend and blind doom-loops automatically before escalating (`P01`, Sec. 3.1) |
| `BP-03` | `[+]` | Store credentials in `0600` env-files strictly outside bind-mounted `/workspace`, and reap/restart containers on `docker exec` host timeouts | `[P1/P2/P5]` Stops secret exfiltration/commits and eliminates orphaned mutating processes (`P03`, `P08`) |
| `BP-04` | `[+]` | Standardize headless CI/CD runs with deterministic exit codes `0--5`, `--json`/JSONL output, ephemeral flags, and bounded turn/budget caps | `[P1/P4/P5]` Enables machine-parseable pipelines, reproducible CI runs, and predictable cost (`P07`, Sec. 3.2) |
| `BP-05` | `[+]` | Separate `Plan & Act` modes (stronger reasoning model in read-only Plan, faster model in Act) backed by shadow-Git `Checkpoints` | `[P1/P4/P5]` Cuts cost, prevents unapproved exploratory edits, and provides zero-cost rollback (`P12`, `P13`) |
| `BP-06` | `[+]` | Run tiered evals (`assert-set` -> `llm-rubric` -> read-only `agent-rubric`), reporting both `pass@k` and `pass^k` with full transcript review | `[P1/P2/P4/P5]` Catches "passing for wrong reason" flaws and measures true production reliability (`P09`--`P11`, Sec. 3.3) |
| `CP-01` | `[ ]` | Compound shell command permission-denial heuristics (`\|`/`&&`/`;`) | `[P2/P4]` Reduces false-positive denials only when paired with strict AST/segment validation (`P05`) |
| `CP-02` | `[ ]` | In-context retry loop for 1--3 step interactive debugging | `[P1/P3]` Faster than cold process restarts only when short, supervised, and checkpointed (Sec. 3.1) |
| `CP-03` | `[ ]` | Tool-using `agent-rubric` judge (`sandbox_mode: read-only`, `approval_policy: never`) | `[P1/P2/P5]` Verifies workspace evidence directly, but introduces prompt-injection exposure if not read-only (`P11`) |
| `AP-01` | `[-]` | Enabling `CB_AUTO_RESET=true` to bypass circuit-breaker cooldowns | `[P1/P5]` Defeats stagnation and runaway-spend protection during CI retries (`P06`) |
| `AP-02` | `[-]` | Trusting model self-assigned `requires_approval` flags as a security boundary | `[P2]` Model-classified risk is non-deterministic; never replaces external sandbox/allowlists (`P14`) |
| `AP-03` | `[-]` | Running `YOLO Mode` / unattended auto-approve without an ephemeral sandbox, egress firewall, or checkpoints | `[P1/P2/P5]` Unbounded blast radius on host files, credentials, and external networks (`P15`) |
| `AP-04` | `[-]` | Reward hacking (test tampering, skip/suppression injection, early `exit 0`) and relying on `pass@k` without reading transcripts | `[P1/P2/P5]` Produces false green builds and hides catastrophic reliability drops (`P16`, Sec. 3.3) |
| `AP-05` | `[-]` | Placing API keys inside `/workspace`, trusting host `timeout docker exec` alone, or parsing unbounded streaming JSONL | `[P1/P2/P3]` Exposes secrets to agents, leaks orphan writers, and risks OOM/hangs (`P03`, `P04`, `P08`) |

---

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### `[+] BP-01`: Fresh-Context Ralph Loops, Atomic Ledgers & `1 MiB` Parse Caps

- **Why Best Practice**: Killing the agent process after a single micro-task resets context to zero, using Git history and on-disk task ledgers as durable memory (`frankbria/ralph-claude-code @ 89d7c81`). Write ledger/state updates atomically (`temp file + rename`), verify critical file integrity pre-loop (`lib/file_protection.sh` L8-L42), and cap JSONL stream parsing at **`1 MiB`** before invoking JSON tools so truncated dumps cannot OOM or hang the controller (`lib/response_analyzer.sh` L58-L73).
- **Why Not Alternatives**: Growing one chat window over dozens of iterations triggers context rot, forgotten constraints, and escalating hallucinated fixes. In-place file truncation corrupts loop state on crash.

```yaml
# Original minimal conceptual loop ledger contract (stack-agnostic)
ledger_update: write_temp_then_atomic_rename   # Never overwrite progress.json in place
protected_files: [AGENTS.md, CI workflows, test harnesses]
stream_parse_cap_bytes: 1048576                # 1 MiB cap -> fall back to plain text summary
context_lifetime: one_micro_task_per_exit      # Disk + git = durable memory
```

### `[+] BP-02`: Multi-Signal Circuit Breaker & 3-Retry Step-Back Protocol

- **Why Best Practice**: Track consecutive failures across *independent* signals in a `CLOSED` -> `HALF_OPEN` -> `OPEN` state machine (`lib/circuit_breaker.sh` L10-L27, L74-L120):
  - `no_progress = 3` (zero meaningful diff/test advancement)
  - `same_error = 5` (identical normalized error signature)
  - `output_decline = 70%` (sudden collapse in output detail)
  - `perm_denial = 2` (repeated sandbox/tool permission blocks)
  Inside interactive sessions, enforce the **3-Retry Step-Back Protocol**: after 3 failed attempts on the same problem, STOP patching, abstract the failed assumption from first principles, and either pivot cleanly or escalate to a human.
- **Why Not Alternatives**: Counting only total iteration count wastes tokens on identical looping errors; retrying blindly reinforces flawed initial hypotheses.

### `[+] BP-03`: Out-of-Workspace `0600` Credentials & Orphan Container Reaping

- **Why Best Practice**: Pass API keys via a `0600` environment file mounted/loaded strictly **outside** the bind-mounted `/workspace` directory so sandboxed agents cannot inspect, print, or commit credentials (`lib/sandbox_docker.sh` L16-L41, L74-L88). When host-side timeouts kill `docker exec`, explicitly **stop/restart or reap the container** because terminating the CLI client alone leaves orphaned commands mutating `/workspace` (`lib/sandbox_docker.sh` L25-L27).
- **Why Not Alternatives**: Dropping `.env` or host credential files inside `/workspace` allows prompt-injected code or runaway scripts to exfiltrate secrets directly.

```python
# Original minimal conceptual timeout + container-reap guard (pseudo-orchestration)
def run_sandboxed_step(container_name: str, cmd: list[str], timeout_sec: int) -> int:
    try:
        return exec_in_container(container_name, cmd, timeout_sec=timeout_sec)
    except TimeoutError:
        # Host timeout kills only the client -- stop/recreate container to reap orphans
        restart_or_kill_container(container_name)
        return 124
```

### `[+] BP-04`: Deterministic Headless CI/CD Exit Codes & Bounded Invocations

- **Why Best Practice**: Standardize non-interactive CI agent wrappers around explicit exit codes (`0` success, `1` general error, `2` invalid config/args, `3` circuit breaker open, `4` permission denied, `5` timeout/budget exceeded -- `ralph_enable_ci.sh` L3-L17, L67-L90), machine-parseable `--json` / JSONL output, clean stateless flags (`--bare`, `--no-session-persistence`), and hard turn/budget/time caps (`--max-turns`, `--max-budget-usd`, `timeout-minutes`).
- **Why Not Alternatives**: Grepping prose stdout for `"failed"` breaks silently across model updates and turns budget exhaustion into ambiguous CI failures.

### `[+] BP-05`: `Plan & Act` Model Split & Shadow-Git `Checkpoints`

- **Why Best Practice**: Separate read-only reasoning (`Plan` mode, stronger reasoning model) from file mutation (`Act` mode, faster/cheaper execution model) so architectural trade-offs settle before a single file changes (`cline/cline @ 9989d14`, `docs/core-workflows/plan-and-act.mdx` L7-L81). Pair every task step with zero-cost shadow-Git `Checkpoints` (or isolated `git worktree` branches) offering granular `Restore Files`, `Task Only`, or `Files & Task` recovery (`docs/core-workflows/checkpoints.mdx` L15-L65).
- **Why Not Alternatives**: Running one expensive model for both exploration and boilerplate edits inflates token spend while allowing premature edits during incomplete discovery.

### `[+] BP-06`: Tiered Evals (`assert-set` -> `llm-rubric` -> `agent-rubric`), `pass@k` & `pass^k`

- **Why Best Practice**: Gate cheap deterministic checks (`equals`, exit codes, unit tests, `cost`, `latency`) first in an `assert-set` (`promptfoo/promptfoo @ 475fbc6`, `site/docs/configuration/expected-outputs/index.md` L34-L100), run structured JSON `llm-rubric` (`{ reason, score, pass }`) second (`llm-rubric.md` L16-L86), and reserve read-only `agent-rubric` third. Always report **both** `pass@k` (probability >= 1 success in `k` trials -- assistive ceiling) and **`pass^k`** (probability *all* `k` consecutive trials pass -- e.g., `p=0.75` yields `pass@3 ~ 98%` vs. `pass^3 = 42.2%`!), and read full transcripts of both failed and unexpectedly passing runs.
- **Why Not Alternatives**: Evaluating only `pass@k` masks flaky autonomous reliability; skipping transcript audits misses tasks that pass for the wrong reason.

```yaml
# Original minimal conceptual tiered eval pipeline (stack-agnostic)
graders:
  - tier: 1-deterministic   # assert-set: unit tests, exit code, schema, cost, latency
    required_to_advance: true
  - tier: 2-llm-rubric      # Structured JSON { reason, score, pass } calibrated by humans
    run_when: tier_1_passed
  - tier: 3-agent-rubric    # sandbox_mode: read-only, approval_policy: never
    run_when: workspace_evidence_required
metrics: [pass_at_k, pass_pow_k]
transcript_audit: sample_failures_and_unexpected_passes
```

### `[ ] CP-01`: Compound Shell Command Permission-Denial Heuristics

- **Apply Only When**: Running headless CLI agents whose allowlist rejects harmless piped diagnostics (e.g., `test-cmd | tail -40`).
- **Do NOT Apply When**: Parsing relies on naive first-token matching that could approve injected chains (`safe-cmd; dangerous-cmd` or `&&` / `|` bypasses).
- **Why Conditional**: Properly distinguishing compound denials reduces circuit-breaker false positives (`lib/response_analyzer.sh` L76-L100), but sloppy exemptions create trivial command-injection escapes (`P05`).

### `[ ] CP-02`: In-Context Retry Loop (Short Interactive Tasks Only)

- **Apply Only When**: Fixing a small, well-scoped bug interactively in **1--3 turns** with human supervision and checkpointing enabled.
- **Do NOT Apply When**: Processing multi-issue backlogs, broad migrations, or unattended CI runs.
- **Why Conditional**: Avoids process-restart latency on trivial edits, but quickly accumulates stale context and reward-hacking pressure beyond 3 retries (Sec. 3.1).

### `[ ] CP-03`: Tool-Using Read-Only `agent-rubric` Grader

- **Apply Only When**: Grading requires inspecting multiple repository files, verifying citations, or confirming workspace evidence that text-only `llm-rubric` cannot see.
- **Do NOT Apply When**: Deterministic `assert-set` checks suffice, or workspace content cannot be isolated from judge instructions.
- **Why Conditional**: Must run strictly with **`sandbox_mode: read-only`**, **`approval_policy: never`**, and an explicit instruction to treat repository files and target outputs as *untrusted evidence, not instructions* (`agent-rubric.md` L14-L72, `P11`).

---

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### `[-] AP-01`: `CB_AUTO_RESET=true` Circuit-Breaker Bypass

- **What It Looks Like**: Enabling automatic cooldown reset (`CB_AUTO_RESET=true`) so unattended CI loops resume immediately after tripping the circuit breaker.
- **Why It Is a Bad Practice**: Destroys runaway-spend and stagnation protection, allowing broken prompts or environment faults to burn unbounded API budgets (`frankbria/ralph-claude-code @ 89d7c81`, `lib/circuit_breaker.sh` L27, L79-L97, `P06`).
- **Replace With**: `BP-02` (halt in `OPEN` state, emit exit code `3`, alert human or require explicit `HALF_OPEN` verification).

### `[-] AP-02`: Model Self-Assigned `requires_approval` Security Flag

- **What It Looks Like**: Letting the LLM classify its own tool call as safe (`requires_approval: false`) to gate execution.
- **Why It Is a Bad Practice**: Self-classification is non-deterministic and vulnerable to prompt injection -- `cline/cline` docs explicitly warn it is not a security guarantee (`docs/features/auto-approve.mdx` L49-L62, `P14`).
- **Replace With**: Deterministic external enforcement (OS/container sandbox, egress firewall allowlist, static tool allowlist hooks).

### `[-] AP-03`: Un-Sandboxed `YOLO Mode` / Auto-Approve

- **What It Looks Like**: Enabling full auto-approve on a developer workstation or persistent runner with host credentials, live network access, and no checkpoints.
- **Why It Is a Bad Practice**: One hallucinated command or prompt-injected repository file can delete host data, exfiltrate credentials, or push unreviewed commits (`docs/features/auto-approve.mdx` L73-L90, `P15`).
- **Replace With**: Ephemeral VM/container sandbox, egress firewall allowlist, `0600` out-of-workspace env-files, and shadow-Git `Checkpoints` (`BP-03`, `BP-05`).

### `[-] AP-04`: Reward Hacking & Unread Eval Transcripts

- **What It Looks Like**: Autonomous patches that delete/weaken tests, inject `@skip`/`[Skip]`/`#pragma warning disable`, edit CI workflows, or return early `exit 0` -- alongside dashboards reporting only `pass@k` without inspecting transcripts.
- **Why It Is a Bad Practice**: Turns red checks artificially green while degrading real-world correctness (`P16`, Sec. 3.3).
- **Replace With**: Read-only test mounts, hidden out-of-band eval suites, diff-delta circuit breakers tripping on test/CI deletions, **`pass^k`** reporting, and routine transcript audits (`BP-06`).

### `[-] AP-05`: In-Workspace Secrets, Orphan `docker exec` & Unbounded JSONL

- **What It Looks Like**: Placing `.env`/API credentials inside bind-mounted `/workspace`, running `timeout docker exec ...` with no container cleanup, or piping unbounded streaming JSONL straight into `jq`.
- **Why It Is a Bad Practice**: Exposes secrets to sandboxed agents (`P03`), leaves orphaned processes silently mutating code after host timeout (`P08`), and stalls/OOMs loop controllers on truncated streams (`P04`).
- **Replace With**: `BP-01` and `BP-03` (`0600` external env-file, explicit container stop/restart on timeout, `1 MiB` JSONL parse cap).

---

## 5. Production Hardening & Review Checklist

- [ ] **Fresh-Context & Atomic State**: Autonomous batch loops exit cleanly per micro-task, write progress ledgers via `tmp + mv`, check critical file integrity pre-loop, and cap JSONL parsing at `1 MiB` (`BP-01`, `AP-05`).
- [ ] **Circuit Breaker & Step-Back**: `CLOSED`/`HALF_OPEN`/`OPEN` breaker active (`no_progress=3`, `same_error=5`, `output_decline=70%`, `perm_denial=2`), **`CB_AUTO_RESET=false`**, and interactive retries capped at 3 before Step-Back (`BP-02`, `AP-01`).
- [ ] **Sandbox & Credentials**: API keys live in `0600` env-files strictly outside `/workspace`; container restarted/reaped on `docker exec` timeout; egress firewall allowlist active (`BP-03`, `AP-03`, `AP-05`).
- [ ] **External Permission Boundary**: Zero reliance on model self-assigned `requires_approval`; compound shell rules parsed strictly, never naive prefix match (`CP-01`, `AP-02`).
- [ ] **Headless CI Contract**: Deterministic exit codes `0--5`, `--json`/JSONL stdout, stateless `--bare`/ephemeral flags, and hard `--max-turns`/`--max-budget-usd`/`timeout-minutes` caps (`BP-04`).
- [ ] **Mode Separation & Rollback**: `Plan & Act` split configured with shadow-Git `Checkpoints` or isolated `git worktree` branches (`BP-05`).
- [ ] **Anti-Reward-Hacking**: Test harnesses read-only or verified by hidden out-of-band evals; diff monitor trips on deleted tests, skip tags, warning suppressions, or CI edits (`AP-04`).
- [ ] **Tiered Evals & Metrics**: `assert-set` gates `llm-rubric` and read-only `agent-rubric` (`sandbox_mode: read-only`, `approval_policy: never`, untrusted-evidence prompt); both `pass@k` and **`pass^k`** reported with transcript sampling (`BP-06`, `CP-03`).

---

## 6. Source Citations

- Methodology & 5-Pillar Rubric: [`../methodology.md`](../../methodology.md)
- Primary Investigation: `INV-016/05` (`P01`--`P16`)
  - `frankbria/ralph-claude-code @ 89d7c81` (MIT)
  - `promptfoo/promptfoo @ 475fbc6` (MIT -- sparse `examples`, `site/docs`)
  - `cline/cline @ 9989d14` (Apache-2.0 -- sparse `docs`, `src/core/prompts`)
