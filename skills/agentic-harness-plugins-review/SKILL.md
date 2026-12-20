---
name: agentic-harness-plugins-review
description: >-
  Read-only Pass 2 critic auditing cross-provider agentic plugin bundles
  (Antigravity, Claude Code, Gemini CLI, Cursor, Copilot). USE FOR: Two-pass reviews
  of hardcoded absolute paths in mcp_config.json/hooks.json, bloated always_on rules
  (>8KB), 40+ eager MCP tools, wildcard hook matchers, unredacted secret env
  inheritance, missing provider manifests, or hand-edited global IDE plugin state
  JSONs. DO NOT USE FOR: AGENTS.md audits, plugin lookups, or Socratic intake.
license: MIT
allowed-tools: Read Grep Glob
compatibility: "Stack-agnostic read-only Pass 2 audit of plugin bundles (no execution)"
metadata:
  style: review
  domain: agentic-workflows
  scope: stack-agnostic
  read-only: "true"
---

# Cross-Provider Agentic Plugins Two-Pass Critic

Distilled from cross-source engineering best practices and official documentation.

## Core Safety & Read-Only Rules

1. **MUST NOT modify repository files** unless explicitly asked to apply a diff.
2. **No execution**: Use `Read`, `Grep`, and `Glob` only.
3. **Full rubric**: Load [references/audit-rubric.md](references/audit-rubric.md) before finalizing Pass 1 and Pass 2.

## Two-Pass Protocol & Top Checks

| Rule | Severity | What Triggers It | Recommended Replacement |
| --- | --- | --- | --- |
| Anti-Pattern | `BLOCK` | Unredacted secrets/env vars forwarded to hooks/MCP | Redact env inheritance; inject scoped tokens only |
| Anti-Pattern | `BLOCK` | Hardcoded machine-local paths (`C:\Users\`, `/home/`) | Use `${CLAUDE_PLUGIN_ROOT}` or relative paths |
| Anti-Pattern | `CONCERNS` | Wildcard/empty hook matchers on tool execution | Declare explicit narrow tool matchers |
| Anti-Pattern | `CONCERNS` | `always_on` rule bloat (`>8 KB`) or `40+` eager MCP tools | Move deep docs into lazy `skills/*/SKILL.md` |
| Anti-Pattern | `CONCERNS` | Hand-editing global IDE state JSONs or name collisions | Use official CLI/UI enablement + preflight checks |
