# Cross-Provider Agentic Plugins (`Antigravity`, `Claude Code`, `Gemini CLI`, `Cursor`, `Copilot`)

- **Investigation**: `INV-037/02`
- **Upstream**: [`rules-hooks-plugins-and-sandboxing.md`](rules-hooks-plugins-and-sandboxing.md)
- **Status**: `BP=5 / CP=2 / AP=3 = 10` decisions (`Stage 4 Skills = Proposed`)

## Decision Summary

| ID | Verdict | Decision | Evidence |
|---|---|---|---|
| `BP-01` | `[+]` | Bundle cohesive skills, agents, scoped rules, hooks, and MCP into one namespaced plugin | `INV-037/02 P01` |
| `BP-02` | `[+]` | Use portable plugin-root path variables (`${CLAUDE_PLUGIN_ROOT}` or relative paths) | `INV-037/02 P02` |
| `BP-03` | `[+]` | Keep bundled `always_on` rules tiny and push deep playbooks into lazy `skills/*/SKILL.md` | `INV-037/02 P03` |
| `BP-04` | `[+]` | Author canonical `agentskills.io` + `.mcp.json` once and emit thin provider manifests | `INV-037/02 P04` |
| `BP-05` | `[+]` | Enforce explicit hook matchers, env-var redaction, and preflight name collision checks | `INV-037/02 P05`, `P06` |
| `CP-01` | `[ ]` | Use provider migrators (e.g., `/migrate-agent-settings`) for legacy workspace imports | `INV-037/02 P07` |
| `CP-02` | `[ ]` | Target `.claude-plugin/marketplace.json` or Git registries when distributing to teams | `INV-037/02 Sec 1` |
| `AP-01` | `[-]` | Bundling bloated standing rules or 40+ eager MCP tools that degrade tool selection | `INV-037/02 P08` |
| `AP-02` | `[-]` | Hardcoding machine-local absolute paths inside `mcp_config.json` or `hooks.json` | `INV-037/02 P09` |
| `AP-03` | `[-]` | Hand-editing global IDE plugin state JSONs instead of official CLI/UI enablement | `INV-037/02 P10` |

## Minimal Cross-Harness Plugin Layout

```text
my-team-plugin/
|-- plugin.json                   # Antigravity / Copilot manifest
|-- .claude-plugin/plugin.json    # Claude Code manifest
|-- gemini-extension.json         # Gemini CLI manifest (when targeting CLI)
|-- skills/<skill>/SKILL.md       # Standard agentskills.io 6-key YAML
|-- agents/reviewer.md            # Scoped subagent definition
|-- hooks/hooks.json              # Explicit matchers + ${CLAUDE_PLUGIN_ROOT}
`-- .mcp.json                     # Shared MCP server definitions
```
