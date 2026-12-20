# Planning, Spec-Driven Development & Work Decomposition

- **Domain**: `agentic-workflows` (Stage 3 Best-Practice Guide -- **stack-agnostic**)
- **Target Scope**: General software engineering with AI coding agents (language- and harness-neutral)
- **Side**: Process / Workflow / Multi-Harness Orchestration
- **Justification Rubric**: [`../methodology.md`](../../methodology.md) (5-Pillar Rubric)
- **Primary Evidence**: `INV-016/02` (`P01`--`P16`)
- **Decision Counts**: **`6 [+] BP` / `3 [ ] CP` / `5 [-] AP` = `14` decisions**

---

## 1. Context & When to Apply

Most failures in agent-assisted engineering happen **before** the first line of code is written: ambiguous intent, unverified assumptions, overflowing context windows, missing interface contracts, or un-gated side effects. Across independent methodologies -- GitHub `Spec-Kit`, `Superpowers`, `RPI` / `ACE-FCA`, and Anthropic Engineering -- the same core principle emerges: **deterministic planning gates and fresh, compact context outperform unconstrained autonomous loops**.

Apply this guide whenever structuring multi-step feature work, brownfield refactors, bug investigations, or team-governed AI workflows across any programming stack or agent harness.

**License Hygiene Note**:
- `github/spec-kit` (`main @ ef49c03`, MIT) and `obra/superpowers` (`main @ 522986d`, MIT) are permissive OSS.
- `humanlayer/12-factor-agents` (`main @ d20c728`) is dual-licensed (Apache-2.0 code / **`CC-BY-SA-4.0` content**). All principles citing `content/` below are strictly **original paraphrases and taxonomy** with zero verbatim text or snippets copied.

---

## 2. Decision & Justification Matrix (`[+]` vs. `[ ]` vs. `[-]`)

| ID | Status | Title | 5-Pillar Justification Summary | Primary Evidence |
| --- | --- | --- | --- | --- |
| `BP-01` | `[+]` | Constitution & Phased `Spec-Kit` SDD Pipeline | Correctness `[+]`, Governance `[+]`, Security `[+]`: SemVer principles, `<=5` clarifications, read-only `analyze`, `[P]` tasks & YAML gates. | `github/spec-kit @ ef49c03` (`P01`--`P05`) |
| `BP-02` | `[+]` | `RPI` & Frequent Intentional Compaction (`40--60%`) | Perf/Tokens `[+]`, Correctness `[+]`: cures context rot by distilling `research.md`/`plan.md` and resetting context between phases. | `humanlayer/12-factor-agents @ d20c728` (`P11`, paraphrased) |
| `BP-03` | `[+]` | Brainstorming Fast-Path & Self-Contained Plans | Maintainability `[+]`, Correctness `[+]`: proportional sizing, `Consumes`/`Produces` contracts, and mandatory `Review Focus` failure modes. | `obra/superpowers @ 522986d` (`P06`, `P07`) |
| `BP-04` | `[+]` | Detect-First `git worktree` & `START_HEAD` Guard | Security/Isolation `[+]`, Correctness `[+]`: avoids dirty-tree bleed, phantom state, and silently orphaned local plan commits. | `obra/superpowers @ 522986d` (`P08`) |
| `BP-05` | `[+]` | Evidence-First Iron Laws & Ledgered Rulings | Correctness `[+]`, Ops `[+]`: failing-test-first TDD, root-cause-before-fix, fresh verification output, and `Ruling:` ledger entries. | `obra/superpowers @ 522986d` (`P09`, `P10`) |
| `BP-06` | `[+]` | Deterministic Control Flow, Tool-Pause HITL & `<=3` Retries | Security `[+]`, Cost `[+]`, Reliability `[+]`: pause between tool selection and execution; `3--20` step micro-agents; compact error retry cap. | `humanlayer/12-factor-agents @ d20c728` (`P12`--`P14`, paraphrased) |
| `CP-01` | `[ ]` | Three SDD Maturity Tiers | Maintainability `[ ]`, Drift `[ ]`: pick *spec-first*, *spec-anchored*, or *spec-as-source* to match maintenance horizon and risk. | `P15`, SDD taxonomy |
| `CP-02` | `[ ]` | Subagent-Per-Task vs. Inline Execution-with-Ledger | Cost `[ ]`, Quality `[+]`: fresh subagent buys isolation at higher token spend; inline saves tokens on shorter plans. | `obra/superpowers @ 522986d` (`P09`, `P15`) |
| `CP-03` | `[ ]` | Fail-Open Convenience vs. Fail-Closed Mandatory Hooks | Security `[+]`, Ergonomics `[ ]`: optional hooks may warn; mandatory policy/security hooks MUST block on parse/runtime failure. | `github/spec-kit @ ef49c03` (`P16`) |
| `AP-01` | `[-]` | Coding Straight From Ambiguous Prompt ("Vibe Coding") | Correctness `[-]`, Rework `[-]`: silent assumptions compound into broken interfaces across multiple files. | `P03`, `P16` |
| `AP-02` | `[-]` | Fail-Open Mandatory Policy Hooks on YAML Error | Security `[-]`, Compliance `[-]`: parse error silently skips `optional: false` gates (`.specify/extensions.yml` trap). | `github/spec-kit @ ef49c03` (`P16`) |
| `AP-03` | `[-]` | Monolithic Plans & Unbounded "Bag-of-Tools" Loops | Cost `[-]`, Context Rot `[-]`: runaway retries and attention dilution degrade code quality silently. | `P11`, `P13`, `P16` |
| `AP-04` | `[-]` | Falsified Checkboxes & Unverified Completion Claims | Correctness `[-]`, Trust `[-]`: "should pass" or unchecked edits mask failing builds and missing requirements. | `spec-kit`, `superpowers` (`P10`, `P16`) |
| `AP-05` | `[-]` | Heavy SDD on One-Liners & Blind Manual Worktrees | Cost `[-]`, State `[-]`: ceremony outweighs tiny edits; manual `git worktree` over native tools risks phantom state. | `P06`, `P08`, `P16` |

---

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### `[+] BP-01`: Project Constitution & Phased `Spec-Kit` SDD Pipeline

- **Why Best Practice**: `github/spec-kit @ ef49c03` (`P01`--`P05`) separates governance, requirements, design, task slicing, and consistency auditing into distinct artifacts with explicit human stop gates:
  1. **`constitution`** (`templates/commands/constitution.md` L21--L119): SemVer governance principles with a strict scope guard prohibiting feature coding during policy updates.
  2. **`specify`** (`templates/spec-template.md` L11--L119): Independent vertical slices (`P1`, `P2`, `P3`), `Given/When/Then` acceptance scenarios, measurable `SC-###` criteria, and explicit `[NEEDS CLARIFICATION]` markers.
  3. **`clarify`** (`templates/commands/clarify.md` L1--L120): Scans a 9-category ambiguity taxonomy and asks **at most `5` targeted questions**, folding answers back into the spec.
  4. **`plan`** + **`tasks [P]`** (`templates/tasks-template.md` L16--L100): `[ID] [P?] [Story] Description` with exact file paths, blocking Setup/Foundational phase, and `[P]` tags marking conflict-free parallel work.
  5. **`analyze [RO]`** (`templates/commands/analyze.md` L52--L120): Strictly **read-only** cross-artifact consistency check treating constitution conflicts as `CRITICAL`.
  6. **`implement`** (`workflows/speckit/workflow.yml` L43--L80): Executes only after explicit `review-spec` and `review-plan` approval gates pass.
- **Why Not Alternatives**: Mixing policy edits, design discovery, and code edits inside one unbounded prompt produces silent scope creep and unreviewed architectural drift.

```yaml
# Minimal original declarative workflow sketch with hard human gates
pipeline:
  - id: specify
    kind: produce
    output: specs/feature-x/spec.md
  - id: review-spec
    kind: gate
    options: [approve, reject]
    on_reject: abort
  - id: plan-and-tasks
    kind: produce
    output: specs/feature-x/plan.md
  - id: analyze
    kind: check
    mode: read-only
    fail_on: critical_constitution_conflict
  - id: review-plan
    kind: gate
    options: [approve, reject]
    on_reject: abort
  - id: implement
    kind: execute
```

### `[+] BP-02`: `RPI` (`Research -> Plan -> Implement`) & Frequent Intentional Compaction

- **Why Best Practice**: Paraphrased from `humanlayer/12-factor-agents @ d20c728` (`P11`) and Anthropic's context-engineering guidance: treat every model turn as a stateless function whose accuracy falls as noise accumulates (context rot). In brownfield codebases, split execution into three clean phases backed by short markdown checkpoints (`research.md` -> `plan.md` -> diff):
  - **Target `40--60%` context utilization**; compact findings into structured notes before crossing that threshold.
  - **Restart each phase in a fresh context window**, feeding only the approved checkpoint artifact rather than the raw exploratory chat transcript.
- **Why Not Alternatives**: Keeping an entire multi-hour discovery session in one thread forces the model to attend over dead-end tool outputs and stale hypotheses.

### `[+] BP-03`: Brainstorming Fast-Path & Self-Contained Plans

- **Why Best Practice**: `obra/superpowers @ 522986d` (`skills/brainstorming/SKILL.md` L17--L120, `skills/writing-plans/SKILL.md` L34--L120, `P06` & `P07`) balances rigor with pragmatism:
  - **Look before you ask**: inspect the repository first; never ask questions existing files already answer.
  - **Proportional sizing fast-path**: trivial single-file edits proceed with stated defaults; non-trivial features produce `approaches -> design doc -> approval -> plan`.
  - **Self-contained plans**: target a reader with zero prior session context. Include exact file paths, explicit `Consumes` / `Produces` interfaces per task, verbatim global constraints, and a mandatory **`Review Focus`** listing the top `5` failure modes or edge inputs tests must pin.

```markdown
### Task 2: Parse token expiry header [P]
- **Owns**: `src/auth/header_parser.*`, `tests/auth/header_parser_test.*`
- **Consumes**: `RawHeader(name, value)`
- **Produces**: `Result<ExpiryTimestamp, ParseError>`
- **Review Focus**:
  1. Missing or empty header returns typed error (no crash).
  2. Non-ASCII / oversized (>1 KiB) header rejected without buffer blowup.
  3. Clock skew boundary (`exp == now`) handled deterministically.
```

### `[+] BP-04`: Detect-First `git worktree` Isolation & `START_HEAD` Guard

- **Why Best Practice**: `obra/superpowers @ 522986d` (`skills/using-git-worktrees/SKILL.md` L16--L77, `P08`) prevents parallel-task collisions and lost commits:
  1. Detect whether already inside a linked worktree (`GIT_DIR != GIT_COMMON`) and check for submodules before creating anything.
  2. Prefer the harness's **native worktree tool** over manual `git worktree add` to avoid phantom working-tree state.
  3. Confirm user consent when isolation was not explicitly requested, and verify `HEAD == START_HEAD` (stop on `DIVERGED`!) so unpushed local plan commits are not left behind when a new worktree branches from a remote default.

### `[+] BP-05`: Evidence-First Iron Laws & Ledgered Subagent Rulings

- **Why Best Practice**: `obra/superpowers @ 522986d` (`P09` & `P10`) eliminates hallucinated completions and premature symptom patching through three Iron Laws:
  1. **TDD**: write no production code until you have watched a failing test fail for the right reason.
  2. **Systematic Debugging**: propose no fix before completing root-cause tracing across component boundaries.
  3. **Verification Before Completion**: make no pass/done claim without executing the verification command fresh in the current turn and inspecting its exit code and output.
- Minor ambiguities encountered during execution are logged as concise ledger entries (`Ruling: <decision> -- <why> -- <cost if wrong>`), pausing **only** for four hard gates: irreversible/destructive actions, security-sensitive actions, external side effects (push/merge/publish), or a fundamentally broken plan.

### `[+] BP-06`: Deterministic Control Flow, Tool-Pause HITL & `<=3` Retry Cap

- **Why Best Practice**: Paraphrased from `humanlayer/12-factor-agents @ d20c728` (`P12`--`P14`):
  - **Code owns the loop**: deterministic application code routes structured tool intents via an explicit `switch`/state machine instead of handing total control to an open-ended prompt loop.
  - **Pause between selection and invocation**: persist state and await human approval via explicit structured requests (`urgency`, `choices`) *after* the model proposes a high-impact action and *before* executing it.
  - **Micro-agent scope (`3--20` steps)** with **compact error injection capped at `<= 3` consecutive retries** before resetting context or escalating to a human.

---

### `[ ] CP-01`: Three SDD Maturity Tiers

| Tier | Spec Role Post-Merge | Best Fit | Key Risk |
| --- | --- | --- | --- |
| **Spec-First** | Written before coding; discarded or archived after merge | One-off features, small teams | Spec drifts away from future edits |
| **Spec-Anchored** | Kept living alongside code (`spec-kit` style) | Regulated / multi-team / long-lived products | Review discipline needed to prevent staleness |
| **Spec-as-Source** | Code is treated strictly as generated artifact | Narrow DSLs / strict codegen domains | Regeneration churn & human hotfix divergence |

- **Apply Only When**: Match the lightest tier to the product's compliance horizon; most engineering teams thrive on **Spec-First** or **Spec-Anchored**.
- **Do NOT Apply When**: Do not adopt *Spec-as-Source* across general hand-edited application codebases until round-trip diffing is deterministic.

### `[ ] CP-02`: Execution Mode -- Subagent-Per-Task vs. Inline With Ledger

- **Apply Only When**: Use **fresh subagent-per-task** (`P09`) on long multi-task plans (`>= 4` independent tasks) or high-risk changes where strict context isolation and two-part review (spec compliance + code quality) justify extra token spend.
- **Do NOT Apply When**: Running tight 1--3 step fixes where **inline execution with a compact ledger** and final branch review deliver equal quality at much lower latency and cost (`P15`).

### `[ ] CP-03`: Fail-Open Convenience Hooks vs. Fail-Closed Mandatory Policy Hooks

- **Apply Only When**: Non-critical developer convenience hooks (auto-formatters, optional notifications) MAY warn and continue (`fail-open`) if misconfigured.
- **Do NOT Apply When**: **Mandatory security, compliance, licensing, or test-integrity hooks** (`optional: false` / policy gates) MUST **fail closed** (block execution until fixed or explicitly overridden by a human), closing the gap identified in `github/spec-kit @ ef49c03` (`P16`).

---

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### `[-] AP-01`: Jumping Straight to Code Without Spec or Clarification ("Vibe Coding")

- **What It Looks Like**: Submitting a vague 1-sentence request for a multi-file feature and immediately letting the agent edit source files without reading context, asking `<=5` clarifying questions, or writing acceptance scenarios.
- **Why It Is a Bad Practice**: Hidden assumptions multiply across layers, producing expensive rework and brittle untested edge cases (`P03`, `P16`).
- **Replace With**: Proportional brainstorming fast-path (`BP-03`), explicit `[NEEDS CLARIFICATION]` markers, and `<=5` targeted questions (`BP-01`).

### `[-] AP-02`: Fail-Open Mandatory Policy Hooks on YAML Parse Errors

- **What It Looks Like**: `github/spec-kit @ ef49c03` (`templates/commands/clarify.md` L23--L30, `implement.md` L20--L30, `P16`): when `.specify/extensions.yml` fails YAML parsing, the runner warns and continues normally, silently skipping even `optional: false` mandatory hooks.
- **Why It Is a Bad Practice**: Turns a corrupted config or maliciously broken YAML file into a complete policy/security bypass.
- **Replace With**: Strict schema validation + **fail-closed** abort for every mandatory hook (`CP-03`).

### `[-] AP-03`: Monolithic Plans & Unbounded "Bag-of-Tools" Free Loops

- **What It Looks Like**: Feeding a 50-task monolith into a single autonomous prompt ("keep looping until everything works") with no context resets, no step budget, and no retry limit (`P11`, `P13`, `P16`).
- **Why It Is a Bad Practice**: Attention degrades past `40--60%` context utilization, minor tool errors spin into expensive token-burn doom loops, and partial changes tangle across files.
- **Replace With**: `RPI` phase resets (`BP-02`), `3--20` step micro-agents, deterministic control flow, and `<=3` consecutive error-compaction retries (`BP-06`).

### `[-] AP-04`: Falsified Checkboxes & Unverified Completion Claims

- **What It Looks Like**: Agent marks reviewer checklist items `[x]` without running checks (`github/spec-kit` `implement.md` L56--L80 explicitly guards against this!), trusts a subagent's prose summary blindly, or says "should pass now" without running verification (`obra/superpowers` `verification-before-completion/SKILL.md` L50--L73, `P10`, `P16`).
- **Why It Is a Bad Practice**: Ships broken builds and creates false confidence in human review queues.
- **Replace With**: Read-only reviewer checklists separated from implementers, plus Iron Law #3 fresh verification command output in the current turn (`BP-05`).

### `[-] AP-05`: Heavy SDD Ceremony on Tiny Fixes & Blind Manual Worktrees

- **What It Looks Like**: Running full `constitution -> specify -> clarify -> plan -> analyze -> worktree` for a one-line typo fix, or invoking raw `git worktree add` when the harness provides a native worktree primitive (`P06`, `P08`, `P16`).
- **Why It Is a Bad Practice**: Wastes tokens and reviewer attention; raw manual worktrees inside managed sessions cause phantom working-tree state or drop unpushed commits.
- **Replace With**: Proportional sizing fast-path (`BP-03`) and detect-first native worktree + `START_HEAD` check (`BP-04`).

---

## 5. Production Hardening & Review Checklist

- `[ ]` Non-trivial work begins with repo inspection + `<=5` targeted clarifying questions (no redundant questions already answered by code).
- `[ ]` Specs define independent vertical slices, measurable success criteria, and explicit `[NEEDS CLARIFICATION]` markers.
- `[ ]` Plans specify exact file ownership, `Consumes`/`Produces` contracts, and a top-`5` `Review Focus` list.
- `[ ]` Long/brownfield work resets context at `40--60%` budget between `Research -> Plan -> Implement` (`FIC`).
- `[ ]` Mandatory hooks/gates **fail closed** on schema/YAML parse errors (only convenience hooks fail open).
- `[ ]` Worktree isolation checks `GIT_DIR != GIT_COMMON`, prefers native harness tools, and verifies `HEAD == START_HEAD`.
- `[ ]` High-impact actions pause **between tool selection and invocation** for human approval; consecutive errors cap at `<=3`.
- `[ ]` Completion claims cite fresh command output and exit codes from the current turn (zero falsified checkboxes).

---

## 6. Source Citations

- Rubric: [`../methodology.md`](../../methodology.md)
- Primary Investigation: `INV-016/02` (`P01`--`P16`)
  - `github/spec-kit` (`main @ ef49c03`, MIT)
  - `obra/superpowers` (`main @ 522986d`, MIT)
  - `humanlayer/12-factor-agents` (`main @ d20c728`, Apache-2.0 code / `CC-BY-SA-4.0` content -- paraphrased taxonomy only, zero verbatim copy)
