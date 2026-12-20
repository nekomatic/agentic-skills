# Portable Paths, Standing-Rule Budgets & MCP Tool Caps

A plugin that hardcodes machine-local paths or dumps oversized standing rules
breaks on teammate machines and degrades model accuracy across every session.

## Portable Root-Relative Paths

- **Never** hardcode machine-local absolute paths (`C:\Users\...`,
  `C:/Users/...`, `/Users/...`, `/home/...`) inside manifests, `mcp_config.json`,
  `.mcp.json`, or `hooks.json`.
- In Claude Code bundles, reference scripts, hook binaries, and local MCP
  launchers via **`${CLAUDE_PLUGIN_ROOT}`** (for example
  `${CLAUDE_PLUGIN_ROOT}/hooks/check.py`).
- In Antigravity, Gemini CLI, and Cursor bundles, use plugin-root-relative
  paths.
- Keep script invocations cross-platform across Windows (PowerShell), macOS,
  and Linux: prefer `uv run python` or `npx` over bash-only one-liners.

## Standing-Rule Byte Budgeting

| Layer | Recommended Cap | Hard Warning | Remediation When Exceeded |
| --- | --- | --- | --- |
| Bundled `always_on` rule | `<= 2--4 KB` | `8,192` bytes (`8 KB`) | Move workflows and tables into lazy `skills/{name}/SKILL.md` |
| Bundled `SKILL.md` | `<= 260` lines | `300` lines | Split depth into 1-hop `references/*.md` |
| Path-scoped `.mdc` / `applyTo` | `<= 60` lines | `alwaysApply: false` default | Scope with narrow file globs |

## MCP Server & Eager Tool-Count Budgeting

- Keep eager MCP servers at **`<= 20`** per plugin bundle.
- Keep eager MCP tools at **`<= 40`** per plugin bundle (degrades tool
  selection accuracy and bloats every turn's schema prompt once exceeded).
- Mark rarely used tools lazy/on-demand where the harness supports it, or split
  unrelated integrations into focused, separately toggleable plugins.

## Bundled `SKILL.md` Frontmatter Hygiene

Every bundled `skills/{dir}/SKILL.md` must satisfy the `agentskills.io`
contract:

- Saved strictly as **UTF-8 without BOM** (so `---` sits at byte `0` for strict
  frontmatter parsers such as JetBrains IDEs and `agentskills.io` loaders).
- Valid YAML frontmatter using canonical keys only (`name`, `description`,
  `license`, `allowed-tools`, `metadata`, `compatibility`).
- `name` matches the enclosing directory slug (kebab-case, `<= 64` chars).
- Concise `description` (`<= 1,024` chars) with zero XML tags.
- Use `SKILL.md.tmpl` (never literal `SKILL.md`) for nested example or starter
  templates inside `examples/` or `assets/`.

## Checklist

- [+] Zero hardcoded `C:\Users\`, `/Users/`, or `/home/` paths in configs.
- [+] Cross-OS launchers (`uv run python`, `npx`) used in hooks and MCP entries.
- [+] Bundled `always_on` rules stay `<= 8 KB`.
- [+] Eager MCP surface stays `<= 20` servers and `<= 40` tools.
- [+] Every bundled `SKILL.md` passes frontmatter and XML-free checks.
