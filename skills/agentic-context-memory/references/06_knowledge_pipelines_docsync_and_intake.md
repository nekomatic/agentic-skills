# 4-Stage Knowledge Pipelines, Doc-Sync & Intake

## The 4-Stage Knowledge Pipeline

| Stage | Artifact | Gate / Verification |
| --- | --- | --- |
| 1. Collect | Pinned manifest (`URL`, `SHA`, `LICENSE`, sparse paths) | Clean git status, zero execution of collected code |
| 2. Analyze | Attributed reports (`path:line`, `[+]`/`[ ]`/`[-]`) | Independent read-only verifier confirms claims |
| 3. Distill | Canonical cross-source pattern guides | License audit, zero verbatim copyleft/proprietary copy |
| 4. Operationalize & Sync | `SKILL.md` hubs, `INDEX.md`, `llms.txt` | Automated validator + doc-sync drift check |

## Anti-Pattern Hardening Matrix

| Anti-Pattern | Failure Mode | Hardened Replacement |
| --- | --- | --- |
| Auto-dumped tree in `AGENTS.md` | Permanent idle token tax burying hard rules | `<= 150L` `AGENTS.md` + `llms.txt` + on-demand skills |
| Endless single-window chat | Context rot, forgotten invariants, looping retries | `40--60%` compaction + fresh phase handoffs |
| Prose-only "done" claim | Premature victory hiding failing edge cases | Default-FAIL `feature_list.json` + executed verify command |
| Unvalidated raw memory writes | Hallucinated facts, PII retention, no delete path | Schema-checked, workspace-tagged, TTL/delete-enabled store |
| Unbounded box padding | 60 KB input -> 400M char OOM DoS | `MAX_BOX_TEXT_WIDTH = 100`, `MAX_BOX_ROWS = 1000` |

## Socratic Knowledge & Memory Intake (`Q1--Q8`)

Answer these eight questions and approve `assets/knowledge-memory-decision-record.md`
before scaffolding rule trees, `Beads` DAGs, MCP memory configs, or `llms.txt`
generators:

1. **CoALA Taxonomy**: Which classes are needed (episodic, semantic, procedural)?
2. **Backing Store**: Git Markdown, `Beads` Dolt DAG, local MCP JSONL graph, or runtime checkpointer?
3. **Rule Budget & Disclosure**: Is Tier 1 (`AGENTS.md`) capped at `<= 150L` / `<= 24 KB`?
4. **Compaction Trigger**: At what utilization (`40--60%`) do sessions compact into handoff notes?
5. **Subagent Firewalls**: Which noisy scans run inside disposable read-only subagents?
6. **Transactional Safety & PII/TTL**: Are `Found`/`Replaced` flags, workspace tags, PII redaction, and retention TTL enforced?
7. **Default-FAIL Ledger**: Does session 1 emit a `feature_list.json` defaulting every item to `"passes": false`?
8. **Doc-Sync & Tool Hardening**: How is index drift checked, and are box/NTFS bounds enforced?

## Checklist

- [+] License audit performed *before* distilling content from external sources.
- [+] Automated doc-sync, link, and encoding checks run after every index update.
- [+] TTL and deletion workflows exist for any persisted semantic memory store.
- [-] Never copy proprietary or `CC-BY-SA`/`CC-BY-4.0` non-spec prose verbatim.
