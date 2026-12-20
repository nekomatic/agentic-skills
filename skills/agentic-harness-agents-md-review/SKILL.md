---
name: agentic-harness-agents-md-review
description: >-
  Read-only Pass 2 critic auditing root and nested AGENTS.md, CLAUDE.md, GEMINI.md,
  and scoped rule files across AI coding harnesses. USE FOR: Two-pass reviews of
  >150L/24KB bloat, divergent rule copies, missing single-test commands, raw /init
  directory dumps, committed AGENTS.override.md/CLAUDE.local.md files, secrets in
  prose, and security rules lacking deterministic hooks. DO NOT USE FOR: plugin
  bundle audits, AGENTS.md lookups, or Socratic intake.
license: MIT
allowed-tools: Read Grep Glob
compatibility: "Stack-agnostic read-only Pass 2 audit of instruction files (no execution)"
metadata:
  style: review
  domain: agentic-workflows
  scope: stack-agnostic
  read-only: "true"
---

# `AGENTS.md` Two-Pass Critic

Distilled from cross-source engineering best practices and official documentation.

## Core Safety & Read-Only Rules

1. **MUST NOT modify repository files** unless explicitly asked to apply a diff.
2. **No execution**: Use `Read`, `Grep`, and `Glob` only.
3. **Full rubric**: Load [references/audit-rubric.md](references/audit-rubric.md) before finalizing Pass 1 and Pass 2.

## Two-Pass Protocol & Top Checks

| Rule | Severity | What Triggers It | Recommended Replacement |
| --- | --- | --- | --- |
| Anti-Pattern | `BLOCK` | Secrets/tokens in `AGENTS.md` or prose-only security sandbox | Remove secrets; enforce via deterministic hooks |
| Anti-Pattern | `BLOCK` | Committed `AGENTS.override.md` / `CLAUDE.local.md` | Add to `.gitignore` and remove from tracking |
| Anti-Pattern | `CONCERNS` | Divergent copies across `CLAUDE.md`/`GEMINI.md`/`.cursorrules` | Single root `AGENTS.md` + thin `@AGENTS.md` shim |
| Anti-Pattern | `CONCERNS` | `> 150` lines / `> 24 KB` bloat or raw `/init` tree dump | Trim to `40--100` lines; move details to scoped rules |
| Anti-Pattern | `CONCERNS` | Missing exact build, lint, or single-test commands | Put copy-pasteable commands at top of `AGENTS.md` |
