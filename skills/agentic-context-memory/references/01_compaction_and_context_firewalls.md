# Context Rot, `40--60%` Compaction & Subagent Firewalls

## Why Context Quality Drops Before the Limit

Model accuracy degrades noticeably once a session fills with stale stack
traces, abandoned edits, and large tool outputs ("context rot" / "dumb zone").
Rather than waiting for lossy auto-compaction, keep active context within
**`40--60%`** of the budget and reset cleanly between major phases.

## Phase-Reset Handoff Artifact

At the end of **Research**, **Plan**, or **Implement**, write a compact
handoff note referencing verified `path:line` facts, then start the next phase
in a clean window loaded with only that artifact and `git log`:

```markdown
# Handoff: {task-slug}
- **Baseline Commit**: {7-char-sha}
- **Verified Facts**: exact `path:line` findings only (zero pasted logs)
- **Next Action**: single ordered checklist + exact verification command
- **Open Blockers**: <= 3 items requiring decision
```

| Habit | Outcome |
| --- | --- |
| Keep 1 chat open across 12 failed retries + 50 KB logs | Hallucinated patches, forgotten constraints |
| Compact verified summary at ~50% budget -> clean window | Crisp focus, deterministic `path:line` grounding |

## Read-Only Subagent Context Firewalls

A single repo-wide grep or reading 15 source files injects tens of thousands of
tokens of incidental context into the parent conversation. Running noisy
read-only discovery inside a dedicated subagent acts as a **context firewall**:
raw file contents stay in the child's disposable window, and only a distilled
attributed summary crosses back.

```markdown
Return ONLY:
1. Summary table: `Path | Line Range | Finding | Verdict ([+]/[ ]/[-])`
2. Top 3 risks or contradictions (<= 1 sentence each)
3. Exact open questions (0--2 items)
Max length: 40 lines. Do NOT quote files > 15 lines verbatim.
```

| Task | Behind Firewall? | Reason |
| --- | --- | --- |
| Scanning 25 repos for license/stack metadata | `[+]` Yes | Massive raw output; parent only needs matrix |
| Checking one known 30-line config file | `[-]` No | Subagent startup overhead exceeds direct read |
| Independent read-only link/schema verification | `[+]` Yes | Preserves unbiased verifier perspective |

## Checklist

- [+] Reset context between heavy discovery and production editing.
- [+] Cite exact `path:line` locations instead of pasting raw logs.
- [+] Grant exploration firewalls read-only permissions and compact return schemas.
- [-] Never rely on opaque auto-compaction to preserve subtle negative invariants.
