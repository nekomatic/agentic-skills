# Five-Provider Plugin Anatomy Matrix

Five major coding harnesses accept the same core capability model (skills,
agents, rules, hooks, MCP) behind thin provider-specific manifests.

## Cross-Provider Anatomy Matrix

| Component | Google Antigravity | Anthropic Claude Code | Gemini CLI | Cursor | GitHub Copilot |
| --- | --- | --- | --- | --- | --- |
| Manifest File | `plugin.json` (root) | `.claude-plugin/plugin.json` | `gemini-extension.json` | `.cursor-plugin/plugin.json` | `plugin.json` |
| Marketplace | Antigravity Marketplace | `.claude-plugin/marketplace.json` | Git / extension registry | Cursor Marketplace / Git | GitHub / VS Code Marketplace |
| Skills / Commands | `skills/{name}/SKILL.md` | `skills/` + `commands/` | `skills/` + `commands/` | `skills/` + `.cursor/rules/*.mdc` | `skills/` + prompt files |
| Subagents | `agents/*.md` or `.toml` | `agents/*.md` | Agent definitions | Subagents in bundle | Custom agents |
| Lifecycle Hooks | `hooks.json` (root) | `hooks/hooks.json` | Tool/session hooks | Hooks config | Extension hooks |
| MCP Servers | `mcp_config.json` | `.mcp.json` | `mcpServers` in manifest | `mcp.json` | MCP / Chat participant API |
| Path Variable | Plugin-root relative | `${CLAUDE_PLUGIN_ROOT}` | Extension-dir relative | Workspace/plugin relative | Extension root |

## Practical Provider Quirks

- **Antigravity**: Keeps local dev plugins strictly separate from published
  marketplace caches. Reads `hooks.json` directly from plugin root.
- **Claude Code**: Requires `${CLAUDE_PLUGIN_ROOT}` inside hook commands and
  `.mcp.json` entries for reliable cross-OS resolution regardless of install
  directory. Publishes team catalogs via `.claude-plugin/marketplace.json`.
- **Gemini CLI**: Embeds `mcpServers` directly inside `gemini-extension.json`.
  Avoid shipping `40+` eager MCP tools in one extension; split large toolkits
  into focused namespaced extensions.
- **Cursor**: Wraps canonical `skills/`, `agents/`, glob-scoped `.mdc` rules
  (`alwaysApply: false` by default), hooks, and `.mcp.json`. Enforces strict
  practical MCP tool-count limits.
- **GitHub Copilot**: Pairs `plugin.json` with standard `skills/` and prompt
  files; use official CLI/UI enablement.

## Checklist

- [+] Target provider manifest filenames and MCP config paths match the matrix.
- [+] Hook locations match each target harness (`hooks.json` vs `hooks/hooks.json`).
- [+] Rule and tool counts stay comfortably under the strictest target harness cap.
