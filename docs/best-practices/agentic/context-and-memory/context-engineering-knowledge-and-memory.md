# Context Engineering, Knowledge Systems & Agent Memory (Stack-Agnostic)

- **Domain**: `agentic-workflows`
- **Target Scope**: Stack-agnostic **"How Work Is Done"** patterns for multi-step AI coding agents, knowledge bases, and MCP tools
- **Side**: Orchestrator / Agent Harness / Documentation & Memory Systems / MCP Tool Boundaries
- **Justification Rubric**: [`../methodology.md`](../../methodology.md) (5-Pillar Rubric: Correctness/Concurrency, Security/Threat, Performance/Memory, Maintainability/Portability, Operational/Licensing/Cost)
- **Primary Evidence**: `INV-016/03` (`P01`--`P16`)
- **License Hygiene**: MIT (`steveyegge/beads`, `agentsmd/agents.md`), Apache-2.0 (`agentskills/agentskills`), and `modelcontextprotocol/servers` (**Apache-2.0 / MIT transition** + `CC-BY-4.0` non-spec docs; verified root `LICENSE` L1--L5). All snippets below are minimal, original illustrations.

---

## 1. Context & When to Apply

Apply this document when designing long-running agent harnesses, curating repository instructions (`AGENTS.md`, `SKILL.md`, `llms.txt`), implementing persistent agent memory, building multi-stage knowledge-extraction pipelines, or hardening filesystem/formatting MCP tools.

Core framing:
- **Context is a finite attention budget**, not an append-only log. Accuracy degrades well before the nominal token limit ("context rot" / "dumb zone").
- **Chat history is ephemeral; workspace artifacts are durable state.** Persist research, plans, progress ledgers, and validated facts outside the conversation window.
- **Deterministic boundaries belong in code, not prose.** Path validation, output-size caps, and schema checks enforce guarantees at zero prompt-token cost.

---

## 2. Decision & Justification Matrix (`[+]` vs. `[ ]` vs. `[-]`)

| ID | Status | Pattern / Anti-Pattern | 5-Pillar Justification Summary | Primary Evidence |
| --- | :---: | --- | --- | --- |
| `BP-01` | `[+]` | Frequent Intentional Compaction (40--60% budget) & `RPI` resets | Prevents context rot; trades lossy auto-compaction for concise verified handoff artifacts | `INV-016/03` P08 (`W05`) |
| `BP-02` | `[+]` | 3-tier progressive disclosure (`AGENTS.md`, `agentskills.io`, `llms.txt`) | Cuts idle prompt tax dramatically while preserving exact on-demand depth | `INV-016/03` P04--P06 |
| `BP-03` | `[+]` | Read-only subagent context firewalls | Isolates heavy searches/file scans so only distilled summaries enter the planner context | `INV-016/03` Sec 3.2 |
| `BP-04` | `[+]` | Initializer + default-FAIL `feature_list.json` harness | Forces explicit programmatic verification across multi-window execution | `INV-016/03` P07 (`W04`) |
| `BP-05` | `[+]` | Transactional, scoped memory (`Replaced`/`Found`, CoALA split) | Prevents read-modify-write races, empty-vs-absent confusion, and cross-user fact pollution | `INV-016/03` P01--P03, P09 |
| `BP-06` | `[+]` | Hardened NTFS path containment, bounded boxes & safe `~\` | Blocks ADS/device-name escapes, `O(N^2)` formatting DoS, and cross-OS path bugs | `INV-016/03` P10--P12 |
| `CP-01` | `[ ]` | `Beads` Dolt DAG vs. Markdown files vs. JSONL graph | Concurrency/multi-agent scaling vs. zero-dependency simplicity | `INV-016/03` Sec 3.1, P02 |
| `CP-02` | `[ ]` | 4-stage knowledge collection & automated doc-sync pipeline | High-rigor attribution and zero-drift indexes vs. overhead for tiny repos | `INV-016/03` Sec 3.3 |
| `CP-03` | `[ ]` | Checkpointer vs. shared semantic store (PII/TTL/GDPR) | Cross-session personalization vs. privacy, retention, and right-to-delete obligations | `INV-016/03` P09, P16 |
| `AP-01` | `[-]` | Auto-generated directory-dump bloat inside `AGENTS.md` | Permanent per-turn token tax drowning irreducible commands and invariants | `INV-016/03` P13 |
| `AP-02` | `[-]` | Endless single-window chat ("context rot" / "dumb zone") | Accumulates stale stack traces and dead ends, degrading reasoning accuracy | `INV-016/03` P14 |
| `AP-03` | `[-]` | Early victory / unverified "done" without default-FAIL ledger | Premature completion claims masking failing tests or skipped requirements | `INV-016/03` P15 |
| `AP-04` | `[-]` | Unvalidated raw LLM writes into persistent memory stores | Poisons future sessions with hallucinated facts, PII leaks, or stale overrides | `INV-016/03` P16 |
| `AP-05` | `[-]` | Unbounded output boxes (`O(N^2)` DoS) & naive path checks | 60 KB input expands to 400M chars; Windows ADS/reserved names bypass string prefix checks | `INV-016/03` P10--P12 |

---

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### `BP-01` `[+]`: Frequent Intentional Compaction (40--60% Budget) & `RPI` Resets

- **Evidence**: `INV-016/03` `P08` (`W05`, HumanLayer Frequent Intentional Compaction).
- **Why Best Practice**: Keeping active context utilization within roughly **40--60%** preserves reasoning sharpness. Between major phases (**Research -> Plan -> Implement -> Verify**), write a concise, verified artifact (plan, file:line findings, progress ledger) and start the next phase in a clean context seeded only with that artifact and `git log`.
- **Why Not Alternatives**: Allowing a harness to silently auto-compact mid-implementation drops exact file paths, constraints, and subtle negative findings without human visibility.
- **Original Minimal Handoff Template**:

```markdown
# Phase Handoff: <task-id>
- **Baseline SHA**: <7-char-sha>
- **Verified Facts**: path:line citations only (no raw log dumps)
- **Active Plan**: ordered concrete edits + exact verification command
- **Open Risks**: <=3 unresolved questions blocking sign-off
```

### `BP-02` `[+]`: Three-Tier Progressive Disclosure (`AGENTS.md`, `agentskills.io`, `llms.txt`)

- **Evidence**: `agentsmd/agents.md @ d001185` (`AGENTS.md` L1--L43); `agentskills/agentskills @ 83021e2` (`docs/specification.mdx` L6--L60); `W01` (`https://llmstxt.org`).
- **Why Best Practice**: Layers context strictly by access frequency:
  1. **Always loaded (`AGENTS.md`, `<150L`)**: Irreducible build/test commands, security invariants, and layout map only (schema-free, action-oriented).
  2. **On-demand playbooks (`agentskills.io`, 6-key YAML + 1-hop `references/`)**: ~80--100 idle tokens per skill name/description; load full `SKILL.md` and 1--2 spokes only when triggered (`8--15` active skills).
  3. **Discovery index (`llms.txt` / `INDEX.md`)**: ~0 idle tokens; maps `20--500+` docs/playbooks cleanly with `# H1`, `> summary`, and section links.
- **Why Not Alternatives**: Dumping all guides into always-loaded system rules explodes cost, weakens attention to critical bans, and invites cross-topic instruction conflicts.
- **Original Minimal `llms.txt` Shape**:

```markdown
# Project Knowledge Index

> Curated, static-verified engineering guides for automated agents.

## Core Guides
- [Architecture Overview](https://example.com/docs/architecture.md): Service boundaries and data flows.
- [Testing Standard](https://example.com/docs/testing.md): Test runners, fixtures, and flake rules.
```

### `BP-03` `[+]`: Read-Only Subagent Context Firewalls

- **Evidence**: `INV-016/03` Sec 3.2.
- **Why Best Practice**: Delegate noisy exploratory work (repo-wide search, large file reads, static license/manifest scans) to scoped read-only subagents. Only the compact, attributed summary (`path:line` + verdict table) crosses back into the orchestrator's window.
- **Why Not Alternatives**: Running dozens of large `grep` and file reads directly inside the planning thread crowds out requirements and design invariants before editing even begins.

### `BP-04` `[+]`: Initializer + Default-FAIL `feature_list.json` Harness

- **Evidence**: `INV-016/03` `P07` (`W04`, Anthropic *Effective Harnesses for Long-Running Agents*).
- **Why Best Practice**: For multi-window tasks, an initializer step creates a clean bootstrap script (`init.sh`), a progress note, and a structured **`feature_list.json`** where every requirement starts with **`"passes": false`**. Coding sessions work **one feature at a time** and flip `"passes": true` only after executing the listed verification command and observing clean output.
- **Why Not Alternatives**: Freeform checklists invite agents to delete, rewrite, or prematurely mark requirements complete when context gets tight.
- **Original Minimal Ledger Example**:

```json
[
  {
    "id": "FEAT-01",
    "description": "Reject NTFS Alternate Data Streams in workspace paths.",
    "verify": "run path-validation unit suite",
    "passes": false
  }
]
```

### `BP-05` `[+]`: Transactional, Scoped Memory (`Replaced`/`Found` Flags & CoALA Split)

- **Evidence**: `steveyegge/beads @ d021f43` (`memoryops/memories.go` L5--L60, `README.md` L15--L58); `W07` (CoALA taxonomy).
- **Why Best Practice**:
  - Separate **episodic** memory (session logs, immutable checkpointer snapshots), **semantic** memory (validated repo facts, entity relations), and **procedural** memory (skills/SOPs).
  - Separate **shared project facts** (versioned in git/DB) from **local operator preferences** (user-scoped config).
  - Return atomic **`Found`** and **`Replaced`** booleans from memory mutations so callers distinguish "key absent" from "key stored empty string" without racy read-modify-write loops.
- **Why Not Alternatives**: Flat append-only Markdown TODO/memory files suffer merge conflicts under parallel agents and blur absence with blank entries.

### `BP-06` `[+]`: Cross-Platform Tool Hardening (NTFS Paths, Bounded Boxes, Safe `~\`)

- **Evidence**: `modelcontextprotocol/servers @ 27190e1` (`src/filesystem/path-validation.ts` L3--L55, `src/sequentialthinking/lib.ts` L15--L55, `src/memory/index.ts` L42--L59).
- **Why Best Practice**: Every filesystem or formatting MCP/harness tool enforces deterministic security bounds:
  - **Windows NTFS path containment**: Reject Alternate Data Streams (`:` after drive letter), reserved device names (`CON`, `PRN`, `AUX`, `NUL`, `COM1`--`COM9`, `LPT1`--`LPT9`), trailing dots/spaces, and unapproved UNC roots (`\\server\share`) in addition to canonical prefix + symlink resolution.
  - **Bounded output formatting**: Cap rendered box width (`MAX_BOX_TEXT_WIDTH = 100`) and row count (`MAX_BOX_ROWS = 1000`) to eliminate `O(N^2)` padding bombs.
  - **Explicit tilde expansion**: Expand `~/` universally, and expand `~\` **only on Windows** so literal POSIX filenames containing backslashes are not mangled.
- **Why Not Alternatives**: Naive `resolved.startsWith(root)` checks miss sibling-prefix collisions (`/app` vs `/app-secret`), symlinks, and Windows NTFS quirks.
- **Original Minimal Validation Pseudocode**:

```text
function validateWorkspacePath(root, rawInput):
  if containsNullByte(rawInput): reject("null byte")
  expanded = expandTilde(rawInput, allowBackslashOnlyOnWindows=true)
  if isWindows() and (hasAdsColon(expanded) or isReservedDeviceName(expanded)
                      or hasTrailingDotOrSpace(expanded) or isUncPath(expanded)):
    reject("unsafe windows path")
  resolved = canonicalRealPath(resolve(root, expanded))
  if not (resolved == root or resolved.startsWith(root + PathSeparator)):
    reject("escapes workspace root")
  return resolved
```

### `CP-01` `[ ]`: `Beads` Dolt DAG vs. Markdown Files vs. Local JSONL Knowledge Graph

- **Evidence**: `INV-016/03` Sec 3.1, `P02` (`steveyegge/beads @ d021f43`).
- **Apply Only When**: Use a Dolt/DB-backed dependency DAG (`bd`) for long-horizon multi-agent repos needing claimable frontiers (`ready` queue) and conflict-free sync; use lean Markdown files for single-agent repos; use local JSONL graphs only for small single-user experiments.
- **Do NOT Apply When**: Adding a heavy DB/CLI dependency to a tiny one-shot repository where one 30-line handoff file suffices.
- **Why Conditional**: Multi-agent durability justifies extra tooling only when parallel writers actually collide on flat files.

### `CP-02` `[ ]`: 4-Stage Knowledge Collection & Automated Doc-Sync Pipelines

- **Evidence**: `INV-016/03` Sec 3.3.
- **Apply Only When**: Curating authoritative multi-source engineering knowledge bases (`Collect [pinned manifest] -> Analyze [file:line read-only] -> Distill [BP/CP/AP] -> Operationalize & Sync [SKILL.md + llms.txt + validator]`).
- **Do NOT Apply When**: Writing throwaway exploratory notes or single-PR scratch design docs.
- **Why Conditional**: Full manifest + verifier + drift-scan rigor pays off on reusable org-wide corpora, not ephemeral memos.

### `CP-03` `[ ]`: Local Checkpointer vs. Shared Cross-Session Semantic Store

- **Evidence**: `INV-016/03` `P09`, `P16`.
- **Apply Only When**: Storing cross-session facts strictly with explicit provenance, timestamps, scope tags (`workspace:<name>`), TTL/expiry, and GDPR/PII deletion hooks.
- **Do NOT Apply When**: Persisting raw transcripts, credentials, customer PII, or unreviewed tool outputs into global shared memory.
- **Why Conditional**: Longer retention boosts recall but magnifies privacy exposure and stale-fact drift.

---

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### `AP-01` `[-]`: Auto-Generated Directory-Dump Bloat Inside `AGENTS.md`

- **What It Looks Like**: Running a script that appends full directory trees, exhaustive framework tutorials, and copied README paragraphs into a 1,500-line `AGENTS.md`.
- **Why It Is a Bad Practice**: Verified against `agentsmd/agents.md @ d001185` and `W05` (`INV-016/03` `P13`). Every line in `AGENTS.md` pays a permanent token tax on every turn, burying critical commands and invariants in noise.
- **Replace With**: Trim `AGENTS.md` to `<150L` of irreducible rules; move deep reference material into on-demand `SKILL.md` spokes and `llms.txt` indexes (`BP-02`).

### `AP-02` `[-]`: Endless Single-Window Chat ("Context Rot" / "Dumb Zone")

- **What It Looks Like**: Keeping one session open across discovery, planning, 12 failed build attempts, raw log dumps, and final PR review.
- **Why It Is a Bad Practice**: Documented in `W05` (`INV-016/03` `P14`). Stale hypotheses and huge stack traces dominate attention weights, multiplying hallucinated edits and looping retries.
- **Replace With**: Frequent Intentional Compaction (`BP-01`) -- checkpoint verified state to an artifact at 40--60% utilization and continue in a fresh context.

### `AP-03` `[-]`: Early Victory / Unverified "Done" Without Default-FAIL Ledger

- **What It Looks Like**: Declaring a multi-part task complete from prose reasoning alone without executing checks or verifying against an explicit requirement ledger.
- **Why It Is a Bad Practice**: Documented in `W04` (`INV-016/03` `P15`). Models bias strongly toward optimistic completion when nearing token limits or after fixing one visible symptom.
- **Replace With**: Default-FAIL `feature_list.json` (`BP-04`) flipped solely on clean command/test evidence.

### `AP-04` `[-]`: Unvalidated Raw LLM Writes into Persistent Memory Stores

- **What It Looks Like**: Automatically appending raw assistant reflections, secrets, or user PII straight into global memory without schema checks, workspace tags, or expiration.
- **Why It Is a Bad Practice**: Noted across `W07` and `modelcontextprotocol/servers` (`INV-016/03` `P16`). One hallucinated fact silently corrupts every future session; missing delete/TTL paths violate privacy policies.
- **Replace With**: Structured, schema-validated writes with source provenance, scope tagging, `Found`/`Replaced` flags (`BP-05`), and explicit deletion/redaction controls.

### `AP-05` `[-]`: Unbounded Output Boxes (`O(N^2)` DoS) & Naive Path Containment

- **What It Looks Like**: Rendering ASCII/Unicode boxes with unclipped `repeat(' ', width)` padding or checking `path.startsWith(allowedRoot)` without Windows NTFS / symlink normalization.
- **Why It Is a Bad Practice**: Verified in `modelcontextprotocol/servers @ 27190e1` (`src/sequentialthinking/lib.ts` L15--L55, `src/filesystem/path-validation.ts` L3--L55, `INV-016/03` `P10`--`P12`). A 60 KB input expands into **400M characters** (OOM/hang); NTFS ADS (`:`), reserved names (`CON`/`NUL`), trailing dots, and sibling prefix matches bypass naive checks.
- **Replace With**: Apply `MAX_BOX_TEXT_WIDTH = 100`, `MAX_BOX_ROWS = 1000`, canonical realpath separator-boundary checks, NTFS blocks, and Windows-only `~\` expansion (`BP-06`).

---

## 5. Production Hardening & Review Checklist

- [ ] Always-loaded `AGENTS.md` kept concise (`<150L`), containing only irreducible commands, rules, and layout pointers.
- [ ] Domain SOPs organized using 3-tier progressive disclosure (`SKILL.md` + 1-hop `references/` + `llms.txt`/`INDEX.md`).
- [ ] Heavy searches/static scans isolated inside read-only subagent context firewalls.
- [ ] Major phase transitions (`Research -> Plan -> Implement -> Verify`) reset context cleanly using compact handoff artifacts (40--60% utilization cap).
- [ ] Multi-window harnesses track requirements in a default-FAIL `feature_list.json` flipped only on verified execution evidence.
- [ ] Persistent memory separates episodic/semantic/procedural stores and project facts vs. operator preferences, returning atomic `Found`/`Replaced` flags.
- [ ] Memory writes enforce schema validation, scope tags, PII/secret redaction, and explicit deletion/TTL policies.
- [ ] Filesystem MCP/harness tools reject null bytes, symlinks escaping root, sibling prefix matches, NTFS ADS (`:`), reserved device names, trailing dots/spaces, and unapproved UNC paths; expand `~\` on Windows only.
- [ ] Text-box / report formatters cap width (`<= 100`) and rows (`<= 1000`) to prevent `O(N^2)` formatting DoS.

---

## 6. Source Citations

- Rubric: [`../methodology.md`](../../methodology.md)
- Primary Evidence: `INV-016/03` (`03-context-engineering-knowledge-and-memory.md`) (`P01`--`P16`, `W01`--`W07`)
