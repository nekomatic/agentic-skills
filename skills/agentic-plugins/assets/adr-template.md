# ADR-NNN: Cross-Provider Agentic Plugin Bundle

- **Status**: Proposed | Approved
- **Target Harnesses**: Antigravity | Claude Code | Gemini CLI | Cursor | Copilot
- **Distribution**: marketplace.json | pinned Git registry

## Decision

- Manifests over canonical `agentskills.io` + `.mcp.json`: list manifests
- Portable paths & hook matchers: `${CLAUDE_PLUGIN_ROOT}` / explicit matchers / env redaction
- Budgets: `always_on <= 8 KB`, `<= 20` MCP servers, `<= 40` eager MCP tools

## EARS Acceptance Clauses

- WHEN installed on any developer workstation, THE PLUGIN SHALL resolve all bundled paths via `${CLAUDE_PLUGIN_ROOT}` or relative paths.
- WHEN hooks execute, THE PLUGIN SHALL apply explicit tool matchers and redact sensitive env vars.
- WHEN distributed to teams, THE PLUGIN SHALL pass name-collision preflight checks and pin immutable tags or commit SHAs.
