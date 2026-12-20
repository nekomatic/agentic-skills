# Three-Tier Progressive Disclosure & `llms.txt` Indexes

Layer documentation and instructions by idle token cost so agents pay only for
the exact guidance needed on the current turn.

## Cost-Ordered Disclosure Tiers

| Tier | Artifact | Idle Token Cost | Content Boundary |
| ---: | --- | --- | --- |
| 1 | `AGENTS.md` (`<= 150L`, `<= 24 KB`) | Always loaded | Irreducible commands, repo layout, hard security/static bans |
| 2 | `SKILL.md` + 1-hop `references/` | ~80--100t per active skill | Triggered workflows, decision trees, deep checklists |
| 3 | `llms.txt` / `INDEX.md` | ~0t until fetched | Curated directory index mapping `20--500+` guides and `.md` mirrors |

## Minimal `llms.txt` Structure

Keep `llms.txt` plain UTF-8 (without BOM) using `# H1`, a concise `> summary`
blockquote, and `## Section` link lists pointing to clean Markdown files:

```markdown
# Service Reference Index

> Curated engineering references for automated agents.

## Operations
- [Runbook](https://example.com/runbook.md): Deployment and rollback steps.
- [Alert Guide](https://example.com/alerts.md): Triage thresholds and escalation.
```

## Keeping Tier 1 Lean

- Push deterministic checks into linters, analyzers, and hooks (**0 prompt
  tokens**).
- Move domain playbooks into lazy `SKILL.md` spokes with 1-hop `references/`.
- Prune duplicated tutorials ruthlessly; never dump auto-generated full
  directory trees into `AGENTS.md`.
- Maintain parity between `INDEX.md` and `llms.txt` during doc-sync checks.

## Checklist

- [+] Root `AGENTS.md` stays `<= 150` lines (nested files in monorepos if needed).
- [+] `SKILL.md` hubs are saved as **UTF-8 without BOM** (`---` at byte `0` for JetBrains IDE / `agentskills.io` parsers), use canonical 6-key frontmatter, and keep links 1-hop deep.
- [+] Corpora exceeding 20 documents publish both `INDEX.md` and disk-verified `llms.txt`.
- [-] Never duplicate the same rule prose across `AGENTS.md`, `README.md`, and 10 skills.
