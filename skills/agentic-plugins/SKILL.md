---
name: agentic-plugins
description: >-
  Package, secure, and distribute reusable multi-harness agentic plugins
  across Antigravity, Claude Code, Gemini CLI, Cursor, and GitHub Copilot.
  USE FOR: canonical agentskills.io and shared .mcp.json bundles, thin
  provider manifests (plugin.json, gemini-extension.json, marketplace.json),
  portable CLAUDE_PLUGIN_ROOT paths, always_on 8KB rule budgets, eager MCP
  tool-count caps, explicit hook matchers, collision preflight checks, and
  legacy settings migration. DO NOT USE FOR: root AGENTS.md instruction
  hierarchies and OS sandbox configs, SDD or RPI feature planning, autonomous
  iteration loops, multi-agent swarms, or static plugin CI scanning.
license: MIT
compatibility: "Stack-agnostic (Antigravity, Claude Code, Gemini CLI, Cursor, GitHub Copilot). Passive technical reference; no shell execution required."
metadata:
  style: tech
---

# Cross-Provider Agentic Plugins & Marketplaces

This skill provides the cross-provider packaging knowledge required to design,
secure, convert, and distribute cohesive agentic plugins across five coding
harnesses: Google Antigravity, Anthropic Claude Code, Gemini CLI, Cursor, and
GitHub Copilot.

## How to use this skill

1. List the target harnesses, cohesive plugin boundary (skills, scoped agents,
   rules, hooks, MCP servers), and distribution channel (team Git registry or
   marketplace). Read the **Trust boundary** and **Mental model** below before
   creating manifests or MCP configs.
2. Pick the matching reference file from the **Capability index** and read it
   before editing. Do not bulk-read every reference file.
3. For concrete, lint-clean bundle shapes showing how manifests, hooks, MCP
   configs, and marketplace catalogs align, open the matching folder under
   `examples/`.
4. Before publishing or tagging a release, walk the **Pre-flight checklist**.

Never fabricate manifest fields, provider path variables, or marketplace
schema keys. Exact filenames and hook directories differ across harnesses;
verify against each target provider's specification before distributing.

## Trust boundary

Plugin bundles execute local code (hooks, MCP server launchers, setup scripts)
and inject instructions into every active session:

- **Zero hardcoded machine-local paths.** Never embed `C:\Users\`, `/Users/`,
  or `/home/` in manifests, hook commands, or MCP configs. Use
  `${CLAUDE_PLUGIN_ROOT}` or clean plugin-relative paths.
- **Zero unredacted secret inheritance.** Pass only explicit, allowlisted
  non-secret variable references into hook and MCP subprocesses. Never commit
  literal tokens or API keys inside plugin files.
- **Zero remote curl-pipe or unsafe installers.** Never ship `curl | sh`,
  `wget | bash`, or PowerShell `iex (irm ...)` inside plugin hooks, scripts, or
  manifests. Use pinned, checksum-verified local or package installations.
- **Official enablement and migration only.** Never hand-edit global IDE
  runtime plugin state JSON files to force-enable or disable plugins. Use the
  provider's official CLI, UI, or migration helpers (`/migrate-agent-settings`).

## Mental model -- five invariants you must hold

These five invariants keep multi-harness plugins portable, lean, and safe:

1. **Author canonical core once; emit thin provider manifests.** Write
   `skills/{name}/SKILL.md` (`agentskills.io` 6-key YAML), scoped agents,
   shared scripts, and `.mcp.json` once. Wrap them with thin manifests
   (`plugin.json`, `.claude-plugin/plugin.json`, `gemini-extension.json`,
   `.cursor-plugin/plugin.json`) generated from one source tree so versions
   and capabilities never drift.
2. **Keep standing rules tiny and push depth into lazy skills.** Cap bundled
   `always_on` rules at `<= 8 KB` so enabling a plugin does not bloat idle
   prompts across unrelated tasks. Move workflows and checklists into
   description-triggered `skills/{name}/SKILL.md` with 1-hop `references/`.
3. **Budget eager MCP surfaces tightly.** Exceeding `20` MCP servers or `40`
   eager MCP tools degrades model tool-selection accuracy and eats context
   tokens. Split unrelated integrations into focused, namespaced plugins.
4. **Scope every hook matcher explicitly.** Omit nothing and avoid `"*"` /
   `".*"` wildcards in `hooks.json`. Narrow tool regexes cut latency, shrink
   failure surface, and prevent noisy accidental denials.
5. **Version atomically and preflight collisions.** Bundle related skills,
   agents, rules, hooks, and MCP configs as one namespaced unit, pin immutable
   tags/SHAs in CI registries, and run name-collision checks across commands,
   agents, and skills before publishing.

## Capability index

Start with the single most specific reference matching your task, then add a
companion reference only when the work crosses that boundary.

- [01_manifests_canonical_anatomy.md](references/01_manifests_canonical_anatomy.md): Single-unit namespaced bundling, canonical cross-harness directory layout, `agentskills.io` frontmatter contract, and progressive disclosure inside plugins.
- [02_manifests_five_provider_matrix.md](references/02_manifests_five_provider_matrix.md): Side-by-side anatomy matrix and practical quirks across Antigravity, Claude Code, Gemini CLI, Cursor, and GitHub Copilot.
- [03_portability_paths_and_budgets.md](references/03_portability_paths_and_budgets.md): Portable root variables (`${CLAUDE_PLUGIN_ROOT}` and relative paths), cross-OS invocation (`uv run` / `npx`), `<= 8 KB` `always_on` rule budgets, and `<= 20` server / `<= 40` eager MCP tool caps.
- [04_security_hooks_mcp_and_trust.md](references/04_security_hooks_mcp_and_trust.md): Explicit hook matchers, env-var redaction, JSON parsing rules, banning remote curl-pipe/`iex` installers, and MCP subprocess trust boundaries.
- [05_distribution_marketplaces_and_migration.md](references/05_distribution_marketplaces_and_migration.md): Team distribution via `.claude-plugin/marketplace.json` and pinned Git registries, collision preflight checks, local dev vs cache separation, `/migrate-agent-settings`, and state-file integrity.
- [06_workflow_intake_and_pipeline.md](references/06_workflow_intake_and_pipeline.md): Read-only Socratic architecture intake (`Q1--Q4`), decision matrix, gated 6-phase delivery pipeline (`GATE-1/2/3`), retry caps, RFC 2119 style checklist, and sign-off template.

## Common task playbooks

| Task | Load Reference | Verification Step |
| --- | --- | --- |
| Scaffold a new multi-harness bundle | `01_manifests_canonical_anatomy.md`, `02_manifests_five_provider_matrix.md` | Confirm identical `name`/`version` across all manifests |
| Make a plugin portable across OSes | `03_portability_paths_and_budgets.md` | Grep for `C:\Users\`, `/Users/`, `/home/`; verify `0` hits |
| Audit plugin hooks and MCP trust | `04_security_hooks_mcp_and_trust.md` | Confirm narrow matchers, env redaction, zero `curl \| sh` |
| Publish to a team marketplace | `05_distribution_marketplaces_and_migration.md` | Run collision check; pin immutable tag or commit SHA |

## High-signal replacements

| Do (`[+]`) | Never (`[-]`) |
| --- | --- |
| Canonical `agentskills.io` + `.mcp.json` + thin manifests | Forked duplicate skill prose per provider |
| `${CLAUDE_PLUGIN_ROOT}` or plugin-relative paths | Hardcoded machine-local absolute paths |
| `<= 8 KB` `always_on` rules + lazy `SKILL.md` | Multi-KB standing rules inflating idle prompts |
| `<= 20` MCP servers and `<= 40` eager tools | 40+ eager tools degrading tool selection |
| Explicit narrow hook matchers + redacted env | Absent/`"*"` matchers or inherited host secrets |
| Pinned local/package installs + official CLI/UI | Remote `curl \| sh` or hand-edited IDE state JSONs |

## Reusable template asset

- [assets/adr-template.md](assets/adr-template.md): 1-page MADR ADR and EARS acceptance clause template for locking down plugin boundaries, manifests, budgets, and distribution before scaffolding files.

## Pre-flight checklist before declaring work done

Walk every item before cutting a release tag or publishing a plugin bundle.

- [ ] Cohesive namespace bundles related skills, agents, scoped rules, hooks, and MCP configs without unrelated sprawl.
- [ ] Canonical `skills/{name}/SKILL.md` files use valid 6-key `agentskills.io` YAML frontmatter with `name` matching directory and zero XML tags.
- [ ] Thin provider manifests exist for every target harness (`plugin.json`, `.claude-plugin/plugin.json`, `gemini-extension.json`, `.cursor-plugin/plugin.json`) with consistent name and version.
- [ ] Zero hardcoded machine-local absolute paths (`C:\Users\`, `/Users/`, `/home/`) in manifests, hooks, or MCP configs.
- [ ] Every hook entry defines an explicit narrow `matcher` (no absent, empty, or `"*"` wildcards) and redacts host secrets.
- [ ] Zero literal tokens/API keys and zero remote `curl | sh`, `wget | bash`, or `iex (irm ...)` installers anywhere in the bundle.
- [ ] Bundled `always_on` rule files stay `<= 8 KB` each; deep playbooks live in lazy `skills/*/SKILL.md`.
- [ ] Eager MCP surface stays `<= 20` servers and `<= 40` tools.
- [ ] Preflight name-collision check passed across skills, commands, agents, and MCP server names.
- [ ] Distribution uses `.claude-plugin/marketplace.json` or pinned Git registries (immutable tag/SHA); zero hand-edits to global IDE plugin state JSON files.
- [ ] Legacy workspace migrations use official helpers (such as `/migrate-agent-settings`) rather than manual path edits.
- [ ] Static plugin hygiene scan passes with exit code `0` (`--fail-on WARN`).

Report each check as passed (`[+]`), failed (`[-]`), or not assessed (`[ ]`)
with the exact command, target directory, and observed result.

## Conventions used across this skill

- `[+]` = pass / recommended pattern; `[-]` = fail / anti-pattern; `[ ]` = not yet assessed or conditional option.
- Byte limits use exact UTF-8 byte length on disk (`8,192` bytes = `8 KiB` for plugin `always_on` rules).
- Hook locations follow provider conventions: Antigravity native plugins read root `hooks.json`; Claude Code plugins read `hooks/hooks.json`.
- Cross-platform scripts prefer `uv run python` or `npx` over bash-only one-liners.

## Where to look inside this skill

This skill is self-contained -- references explain the *why*, assets provide the
ADR template, and examples show clean *how* layouts:

- `references/` -- capability-indexed deep dives covering manifests, portability, security, distribution, and workflows.
- `assets/adr-template.md` -- MADR ADR + EARS acceptance clause starter.
- `examples/multi_harness_plugin/` -- single-source canonical plugin emitting manifests for Antigravity/Copilot, Claude Code, Gemini CLI, and Cursor alongside portable hooks, lean rules, and a valid bundled `SKILL.md`.
- `examples/team_marketplace/` -- minimal `.claude-plugin/marketplace.json` catalog pinning plugins for team distribution.

Stop and verify against the target provider's official manifest schema if a
new harness introduces unfamiliar fields or hook directory conventions.
