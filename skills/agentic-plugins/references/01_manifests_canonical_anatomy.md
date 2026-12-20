# Canonical Plugin Anatomy & Namespaced Bundling

Package cohesive skills, subagents, scoped rules, lifecycle hooks, and MCP
server configs inside **one versioned, namespaced plugin** so teams can
install, enable, disable, and audit the entire capability atomically instead
of scattering loose files across user home directories.

## Minimal Cross-Harness Directory Layout

```text
my-team-plugin/
|-- plugin.json                   # Antigravity / Copilot manifest
|-- .claude-plugin/plugin.json    # Claude Code manifest
|-- gemini-extension.json         # Gemini CLI manifest (when targeting CLI)
|-- .cursor-plugin/plugin.json    # Cursor manifest (when targeting Cursor)
|-- skills/{skill}/SKILL.md       # Canonical agentskills.io 6-key YAML
|-- agents/reviewer.md            # Scoped subagent definition
|-- hooks/hooks.json              # Explicit matchers + ${CLAUDE_PLUGIN_ROOT}
|-- rules/AGENTS.md               # Tiny standing rule (<= 8 KB)
`-- .mcp.json                     # Shared MCP server definitions
```

Note: Native Antigravity plugins read `hooks.json` at the plugin root and
`mcp_config.json` (or `.mcp.json`) at the root. Keep user enable/disable state
outside the plugin directory (in user config) so plugin upgrades never
silently re-enable a disabled hook or plugin.

## Canonical Once, Thin Wrappers

- Author skills, subagents, shared scripts, and MCP definitions **once**.
- Generate thin provider manifests from a single deterministic source so
  versions, names, descriptions, and capabilities never diverge.
- Never fork skill prose per provider.

## Progressive Disclosure Inside Plugins

- Keep plugin-bundled `always_on` rules tiny (well under `8 KB`).
- Push specialized workflows, checklists, and deep reference tables into lazy
  `skills/{skill}/SKILL.md` with 1-hop `references/` so enabling a plugin does
  not inflate idle token usage on unrelated tasks.

## Checklist

- [+] Cohesive capability bundled as one namespaced, versioned unit.
- [+] Canonical `skills/{name}/SKILL.md` uses valid 6-key `agentskills.io` YAML.
- [+] Deep playbooks live in lazy `references/`, not `always_on` rules.
- [+] User enable/disable toggles stay outside the plugin package directory.
