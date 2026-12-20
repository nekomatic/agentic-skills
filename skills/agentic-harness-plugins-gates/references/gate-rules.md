# Cross-Provider Agentic Plugins Gate Rules

Distilled from cross-source engineering best practices across Antigravity,
Claude Code, Gemini CLI, Cursor, and GitHub Copilot.

| Rule ID | Severity | Condition Detected | Why It Matters | Remediation |
| --- | --- | --- | --- | --- |
| `PLG001` | `ERROR` | Missing or invalid plugin manifest (`plugin.json`, `.claude-plugin/plugin.json`, `gemini-extension.json`, `.cursor-plugin/plugin.json`) | Plugin fails discovery or lacks a valid namespaced `name` string | Add a valid JSON manifest with a non-empty `name` field |
| `PLG002` | `ERROR` | Hardcoded machine-local absolute paths (`C:\Users\`, `C:/Users/`, `/Users/`, `/home/`) in manifests, MCP configs, or hooks | Breaks portability across developer machines and CI runners | Use `${CLAUDE_PLUGIN_ROOT}` or clean relative paths |
| `PLG003` | `WARN` | Missing, empty, or wildcard (`"*"`, `".*"`) `matcher` on hook entries in `hooks.json` | Runs hooks unnecessarily on every tool event, adding latency and failure surface | Scope `matcher` to narrow tool regexes |
| `PLG004` | `ERROR` | Unredacted secret literals or env-var secret forwarding (`inherit_env: true`, literal tokens/API keys) in MCP or hook configs | Compromised or third-party plugins can exfiltrate invoking-user credentials | Redact env vars and pass only explicit minimal allowlisted variable references |
| `PLG005` | `WARN` | Standing `always_on` rule file exceeds `maxAlwaysOnRuleBytes` (default `8192` bytes / 8 KB) | Bloats always-on context and accelerates context rot | Trim standing rules and move deep playbooks into lazy `skills/*/SKILL.md` |
| `PLG006` | `WARN` | MCP config declares more than `maxMcpServers` (`20`) servers or `maxMcpTools` (`40`) eager tools | Excess eager tools degrade agent tool selection accuracy and token budgets | Consolidate servers, mark tools lazy/on-demand, or split into focused plugins |
| `PLG007` | `ERROR` | Bundled `skills/{dir}/SKILL.md` missing valid YAML frontmatter, prefixed with UTF-8 BOM, mismatched `name != dir`, missing `description`, or containing XML tags | Fails `agentskills.io` and JetBrains IDE discovery across providers | Save `SKILL.md` as UTF-8 without BOM (`---` at byte `0`) matching directory name with concise non-XML `description` |
| `PLG008` | `ERROR` | Remote `curl`/`wget` piped to `sh`/`bash` or PowerShell `iex (irm...)` install commands inside plugin scripts, hooks, or manifests | Executes unverified remote code during plugin install or hook execution | Replace with pinned, checksum-verified local/package installs |

## Configuration Options

`assets/plugin-gate-policy.json` supports:

- `maxAlwaysOnRuleBytes`: Integer byte cap for standing `always_on` rules (default `8192`).
- `maxMcpServers`: Integer cap for eager MCP servers (default `20`).
- `maxMcpTools`: Integer cap for declared MCP tools (default `40`).
- `disabledRules`: Array of rule IDs (keep empty by default).

## Notes

- Scanner is strictly static and read-only; never executes hooks, MCP servers, or install commands.
- All file paths in JSON output use forward slashes relative to `{plugin_dir}`.
