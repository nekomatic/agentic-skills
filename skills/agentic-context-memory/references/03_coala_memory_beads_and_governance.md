# CoALA Memory Taxonomy, `Beads` DAG & Governance

## CoALA Three-Memory Split

| Memory Type | What It Stores | Example Artifact | Storage Scope |
| --- | --- | --- | --- |
| Episodic | Past runs, decisions, handoffs | `git log`, checkpointer snapshots, progress ledger | Session / branch history |
| Semantic | Verified facts, conventions, entity relations | Workspace facts store, ADRs | Repo-shared (tagged by workspace) |
| Procedural | Repeatable how-to workflows | `SKILL.md` playbooks, scripts, CI checks | Version-controlled skills/tools |

## Backing Store Comparison Matrix

| Store | CoALA Role | Multi-Agent Concurrency | Strength / Watch-Out |
| --- | --- | --- | --- |
| Git Markdown (`MEMORY.md` / ADRs) | Semantic / Procedural | Low (merge conflicts) | Human-reviewable; cap size and prune stale notes |
| `Beads` (`bd`) Dolt DAG | Episodic (tasks) + Semantic | `[+]` High (`push`/`pull`) | Dependency-aware ready frontier; requires CLI schema |
| Local MCP JSONL Graph | Semantic (entities/relations) | Low (single file) | Local subgraph queries; validate writes strictly |
| Runtime Checkpointer | Short-term / Episodic | High | Resumable sessions; isolate from global semantic memory |

## Project Facts vs. Operator Preferences

- **Shared project facts** (build flags, pinned versions, schema constraints)
  belong in versioned repo memory shared by all contributors.
- **Operator preferences** (editor style, verbose vs terse output) belong
  strictly in local user-scoped config -- never pollute team memory.

## Atomic `Found` / `Replaced` Flags & DAG Frontier

Distinguish absence from an empty string value atomically inside the write
transaction so concurrent callers avoid stale read-modify-write races:

```text
WriteResult = memory.Upsert(workspaceTag, key, validatedValue)
// Returns BOTH:
//   Found:    bool  (true if key existed BEFORE write -- distinct from "")
//   Replaced: bool  (true if stored value actually changed)
```

For multi-agent long-horizon repos, a dependency-aware DAG (`Beads` / Dolt
`bd ready`) eliminates merge conflicts and stale TODO Markdown by exposing only
the **claimable unblocked frontier** to each worker.

## Governance, PII Redaction & Anti-Poisoning

- Never let raw unvalidated LLM output or untrusted external web content write
  permanent facts into shared memory.
- Tag every record with `workspace:{folder-name}`, source provenance, and
  timestamp.
- Redact secrets and PII before storage; enforce TTL and deletion workflows
  (GDPR compliance).
- Supersede outdated facts rather than appending contradictory duplicates.

## Checklist

- [+] Memory split cleanly across episodic, semantic, and procedural stores.
- [+] Upserts return explicit `Found` and `Replaced` booleans atomically.
- [+] Entries carry `workspace:{name}`, provenance, timestamp, and TTL/delete path.
- [-] Never use flat append-only Markdown TODO lists as concurrent multi-agent queues.
