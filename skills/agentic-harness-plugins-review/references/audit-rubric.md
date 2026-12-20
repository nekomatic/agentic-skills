# Cross-Provider Plugin Audit Rubric

## Severity Definitions

- **BLOCK**: Secret/env leak or non-portable hardcoded machine-local path breaking other hosts.
- **CONCERNS**: Overbroad hook matcher, standing-rule bloat (`>8 KB`), eager MCP tool sprawl (`>40` tools), or collision risk.
- **INFO**: Manifest formatting or optional `marketplace.json` metadata.

## Rules

1. **Rule 1 (`BLOCK`)**: Flag plaintext tokens or unredacted environment inheritance in `hooks.json` / `.mcp.json` / `mcp_config.json`.
2. **Rule 2 (`BLOCK`)**: Flag `C:\Users\`, `/Users/`, or `/home/` paths instead of `${CLAUDE_PLUGIN_ROOT}` or relative paths.
3. **Rule 3 (`CONCERNS`)**: Flag empty or `*` wildcard matchers in plugin hooks.
4. **Rule 4 (`CONCERNS`)**: Flag `always_on` rules `>8 KB` or plugins exposing `>40` eager MCP tools.
5. **Rule 5 (`CONCERNS`)**: Flag scripts mutating global IDE plugin state JSONs instead of official CLI/UI enablement.
