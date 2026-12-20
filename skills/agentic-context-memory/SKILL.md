---
name: agentic-context-memory
description: >-
  Engineer context budgets, progressive-disclosure indexes, persistent memory
  stores, and hardened tool boundaries for AI coding agents. USE FOR: context
  rot and 40-60% Frequent Intentional Compaction, llms.txt and INDEX.md
  catalogs, read-only subagent context firewalls, CoALA episodic semantic
  procedural memory, Beads Dolt DAGs, atomic Found/Replaced upsert flags,
  default-FAIL feature_list.json harnesses, NTFS ADS/reserved-device path
  containment, O(N^2) output-box DoS caps, 4-stage doc-sync pipelines, clean
  code craft, and System.CommandLine CLI patterns. DO NOT USE FOR: AGENTS.md
  and hook configs, plugin manifests, SDD or RPI feature planning, autonomous
  Ralph CI loops, or multi-agent swarms.
license: MIT
compatibility: "Stack-agnostic (Python, TypeScript, Go, Rust, .NET 8-10, MCP memory/filesystem servers). Passive technical reference; no shell execution required."
metadata:
  style: tech
---

# Context Engineering, Memory & Knowledge Pipelines

This skill consolidates the stack-agnostic engineering discipline for keeping
agent context sharp across long-horizon work, structuring three-tier
progressive-disclosure catalogs, designing scoped transactional memory stores,
and hardening filesystem and formatting tool boundaries against injection and
denial-of-service failures.

## How to use this skill

1. Identify whether you are managing attention budgets, designing a persistent
   memory store, running a multi-window feature harness, hardening MCP tools,
   or syncing a documentation corpus. Read the **Integrity boundary** and
   **Mental model** below before editing schemas or indexes.
2. Pick the single most specific reference file from the **Capability index**.
   Do not bulk-read every reference.
3. For concrete, ready-to-adapt starter artifacts (`llms.txt`,
   `feature_list.json`, handoff notes, and path-containment helpers), inspect
   `examples/`.
4. Before shipping a memory store, harness ledger, or doc index, walk the
   **Pre-flight checklist**.

Never allow raw unvalidated LLM output, credentials, or PII to write
permanently into shared global memory without schema validation, workspace
scoping, and retention/deletion controls.

## Integrity boundary

- **Separate shared project facts from operator preferences.** Versioned repo
  facts (build flags, pinned versions, schema invariants) belong in shared
  workspace-tagged memory; personal editor/style preferences stay local.
- **No silent overwrites or early-victory flips.** Return explicit `Found` and
  `Replaced` booleans from memory upserts, and initialize every entry in
  `feature_list.json` to `"passes": false` until verified by executed checks.
- **Hardened filesystem and formatter boundaries.** Naive `startsWith(root)`
  checks fail on sibling prefixes, symlinks, and Windows NTFS edge cases.
  Unbounded ASCII box padding triggers `O(N^2)` memory exhaustion.
- **Strict license hygiene.** Never copy verbatim prose from proprietary or
  copyleft/non-spec `CC-BY-SA`/`CC-BY-4.0` sources into reusable skill or doc
  packages; write minimal original illustrations.

## Mental model -- five invariants you must hold

1. **Compact intentionally at `40--60%` before the "dumb zone".** Attention
   quality drops long before hitting the nominal token limit. Write concise
   `path:line`-cited handoff notes and restart each major phase in a clean
   context window.
2. **Disclose in three cost-ordered tiers.** Tier 1 (`AGENTS.md`, `<= 150`
   lines) holds irreducible invariants and commands; Tier 2 (`SKILL.md` +
   1-hop `references/`) holds on-demand SOPs; Tier 3 (`INDEX.md` / `llms.txt`)
   indexes large corpora (`20--500+` files) at near-zero idle cost.
3. **Put noisy discovery behind read-only context firewalls.** Run wide greps,
   scans, and multi-repo audits inside disposable read-only subagents that
   return compact attributed summary tables -- never raw 500-line dumps.
4. **Split memory by CoALA class and expose unblocked frontiers.** Separate
   *episodic* (runs, decisions), *semantic* (verified facts), and *procedural*
   (skills, scripts). On multi-agent repos, use a dependency-aware DAG so
   workers claim only ready, unblocked items.
5. **Enforce cross-platform tool safety deterministically.** Reject null bytes,
   NTFS ADS colons, reserved device names, trailing dots/spaces, and unapproved
   UNC paths; expand `~\` strictly on Windows; clamp output boxes to
   `MAX_BOX_TEXT_WIDTH = 100` and `MAX_BOX_ROWS = 1000`.

## Capability index

Start with the single most specific reference matching your task:

- [01_compaction_and_context_firewalls.md](references/01_compaction_and_context_firewalls.md): Context rot ("dumb zone"), `40--60%` Frequent Intentional Compaction handoffs, read-only subagent context firewalls, return schemas, and delegation rules.
- [02_progressive_disclosure_and_indexes.md](references/02_progressive_disclosure_and_indexes.md): Three-tier progressive disclosure (`AGENTS.md`, `agentskills.io` `SKILL.md`, `llms.txt` / `INDEX.md`), minimal `llms.txt` template, and anti-duplication rules.
- [03_coala_memory_beads_and_governance.md](references/03_coala_memory_beads_and_governance.md): CoALA episodic/semantic/procedural taxonomy, memory store comparison matrix, `Beads` Dolt DAG, atomic `Found`/`Replaced` flags, project facts vs operator prefs, PII/TTL/GDPR governance, and anti-poisoning rules.
- [04_initializer_harness_and_feature_ledger.md](references/04_initializer_harness_and_feature_ledger.md): Two-role long-running harness (Initializer + single-feature Coder), default-FAIL `feature_list.json` schema, and immutable requirement rule.
- [05_path_containment_and_box_dos_caps.md](references/05_path_containment_and_box_dos_caps.md): Canonical realpath + separator boundary checks, Windows NTFS ADS/reserved-device/trailing-dot/UNC blocks, Windows-only `~\` rule, and linear `O(N)` box rendering caps (`width <= 100`, `rows <= 1000`).
- [06_knowledge_pipelines_docsync_and_intake.md](references/06_knowledge_pipelines_docsync_and_intake.md): 4-stage knowledge pipeline (`Collect -> Analyze -> Distill -> Operationalize & Sync`), anti-pattern hardening matrix, and Socratic knowledge/memory architecture intake (`Q1--Q8`).
- [07_clean_code_and_cli_cheatsheet.md](references/07_clean_code_and_cli_cheatsheet.md): Distilled clean-code rules (meaningful names, small single-level functions, CQS, comments of intent, clean error handling) and cross-platform CLI cheatsheet (`System.CommandLine` option/argument/subcommand/hosting patterns for `.NET 8--10`).

## Common task playbooks

| Task | Load Reference | Exit Evidence |
| --- | --- | --- |
| Stop context rot in a long session | `01_compaction_and_context_firewalls.md` | `path:line` handoff written at `40--60%` + fresh window |
| Index a large doc corpus (`20--500+`) | `02_progressive_disclosure_and_indexes.md` | Lean `AGENTS.md` + disk-verified `INDEX.md` and `llms.txt` |
| Design a shared team memory store | `03_coala_memory_beads_and_governance.md` | CoALA split, `Found`/`Replaced` flags, TTL/delete path |
| Run multi-window feature delivery | `04_initializer_harness_and_feature_ledger.md` | All entries initialized `"passes": false`; 1 feature/window |
| Harden MCP path and box formatters | `05_path_containment_and_box_dos_caps.md` | NTFS ADS/device/UNC tests + width `100` / rows `1000` caps |

## High-signal replacements

| Do (`[+]`) | Never (`[-]`) |
| --- | --- |
| Intentional `40--60%` compaction + clean reset | Endless single-window chat in the "dumb zone" |
| 3-tier disclosure (`AGENTS.md` / `SKILL.md` / `llms.txt`) | Auto-generated directory dumps inside always-on rules |
| Read-only subagent firewall returning summary table | Pasting raw 500-line grep dumps into parent context |
| Atomic `Found`/`Replaced` flags + `workspace:{name}` | Flat append-only TODO lists or raw unvalidated writes |
| Default-FAIL `feature_list.json` + executed verify | Prose-only "done" claims flipping items without tests |
| Canonical realpath + NTFS rejects + bounded boxes | Raw `startsWith(root)` or unbounded `O(N^2)` box padding |

## Reusable template asset

- [assets/knowledge-memory-decision-record.md](assets/knowledge-memory-decision-record.md): 1-page ADR and EARS acceptance clause template for locking down CoALA taxonomy, backing store, retention/TTL policy, disclosure budgets, and tool-hardening bounds.

## Pre-flight checklist before declaring work done

Walk every applicable item before shipping a memory store, index, or MCP tool:

- [ ] Active context compacted intentionally at `40--60%` into concise `path:line`-cited handoff notes.
- [ ] Heavy discovery/grep scans run behind read-only subagent context firewalls with bounded return schemas.
- [ ] Three-tier disclosure honored: lean `AGENTS.md` (`<= 150L`), canonical `SKILL.md` hubs, and disk-verified `INDEX.md` / `llms.txt` for large corpora.
- [ ] Memory entries separated by CoALA type, tagged with `workspace:{name}`, provenance, and timestamp, keeping operator preferences out of shared repo memory.
- [ ] Memory upserts return atomic `Found` and `Replaced` booleans; PII/secrets redacted with TTL/deletion and supersede rules active.
- [ ] Multi-window `feature_list.json` initializes all entries to `"passes": false` and flips strictly after executed verification.
- [ ] Filesystem tools reject null bytes, symlink escapes, sibling-prefix bypasses, NTFS ADS (`:`), reserved device names, trailing dots/spaces, and unapproved UNC paths; `~\` expanded only on Windows.
- [ ] Output box/table renderers clamp `MAX_BOX_TEXT_WIDTH = 100` and `MAX_BOX_ROWS = 1000`.
- [ ] Knowledge pipeline runs license review before distillation and doc-sync verification after updates.

Report each check as passed (`[+]`), failed (`[-]`), or not assessed (`[ ]`)
with exact command and output evidence.

## Conventions used across this skill

- `[+]` = pass / recommended; `[-]` = fail / anti-pattern; `[ ]` = not yet assessed.
- Workspace memory tag format: `workspace:{folder-name}`.
- Reference CLI snippets in `07_clean_code_and_cli_cheatsheet.md` cap at `.NET 8--10`.

## Where to look inside this skill

This skill is self-contained -- references explain the *why*, assets hold the
ADR starter, and `examples/` shows concrete *how* templates:

- `references/` -- capability-indexed playbooks for compaction, disclosure, memory stores, harnesses, tool hardening, doc-sync, and clean-code/CLI references.
- `assets/knowledge-memory-decision-record.md` -- ADR + EARS sign-off template.
- `examples/progressive_disclosure_pack/` -- minimal `llms.txt` catalog + phase-reset handoff note template.
- `examples/hardened_harness_ledger/` -- default-FAIL `feature_list.json` starter paired with a stdlib Python path-containment and box-cap helper.

Keep chat history disposable and versioned workspace artifacts authoritative.
