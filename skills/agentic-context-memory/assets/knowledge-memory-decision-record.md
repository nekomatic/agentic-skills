# ADR-NNN: Agentic Context Engineering, Knowledge & Memory

- **Status**: Proposed (awaiting user sign-off)
- **Scope**: Tier 1 Rules | CoALA Memory Store | Progressive Disclosure | Session Ledger

## Context & Decision Drivers

- Repo/team size & multi-session horizon: fill
- Primary memory needs (episodic / semantic / procedural): fill
- Data sensitivity, PII, GDPR/TTL constraints: fill
- Target harnesses & MCP memory servers: fill

## Considered Options

1. Store: Git Markdown vs Beads Dolt-DAG vs Local MCP JSONL Graph
2. Index: `INDEX.md` + `llms.txt` + 3-Tier Progressive Disclosure
3. Session Continuity: FIC `40--60%` + Default-FAIL `feature_list.json`

## Decision & Trade-Offs

- **Chosen Architecture**: selected options
- **Why Not Alternatives**: 1--2 concise sentences
- **Accepted Downsides**: key trade-off

## Knowledge & Memory Requirements (EARS + RFC 2119)

- **REQ-01 (Ubiquitous)**: Tier 1 rule files (`AGENTS.md` / `CLAUDE.md`) MUST stay concise (`<= 150L`, `<= 24 KB`) with zero auto-generated directory dumps.
- **REQ-02 (Event-Driven)**: WHEN context utilization reaches `40--60%`, sessions MUST compact intentionally into structured handoff state instead of accumulating stale turns.
- **REQ-03 (Unwanted Behavior)**: IF persistent memory receives an update, THEN writes MUST be scoped (project facts vs operator prefs), redacted of PII/secrets, and tracked with explicit `Replaced`/`Found` semantics.
- **REQ-04 (Ubiquitous)**: Multi-session feature ledgers (`feature_list.json`) MUST initialize every item as `"passes": false` until verified independently.
- **REQ-05 (Ubiquitous)**: File and display tools MUST bound output boxes (`MAX_BOX_TEXT_WIDTH = 100`, `MAX_BOX_ROWS = 1000`) and enforce NTFS/UNC/traversal path containment.

## Sign-Off Gate

- [ ] User confirmed CoALA split, backing store, and PII/TTL/GDPR retention policy.
- [ ] User confirmed `<= 24 KB` Tier 1 budget, `INDEX.md` / `llms.txt` parity, and FIC threshold.
- [ ] User confirmed default-FAIL ledger and tool-output/path hardening rules.
