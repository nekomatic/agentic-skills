# Workflow: Plugin Architecture Intake & 6-Phase Pipeline

Use this workflow when designing, packaging, hardening, and publishing a new
cross-provider agentic plugin bundle.

## Part 1: Read-Only Socratic Architecture Intake

Do **not** scaffold `plugin.json`, `.claude-plugin/`, `gemini-extension.json`,
`.mcp.json`, or `hooks/hooks.json` until Questions 1--4 are answered and the
1-page ADR (`assets/adr-template.md`) is confirmed (`APPROVED`).

1. **Target Harnesses & Manifests**: Which tools (Antigravity, Claude Code,
   Gemini CLI, Cursor, Copilot) must load this plugin via thin manifests over
   canonical `agentskills.io` + `.mcp.json`?
2. **Bundle Scope & Tool Budget**: Do cohesive skills, agents, scoped rules
   (`<= 8 KB` `always_on`), hooks, and MCP servers fit under `<= 20` servers
   and `<= 40` eager MCP tools, or should they split into separate bundles?
3. **Portable Paths & Hooks**: Confirm all script/config references use
   `${CLAUDE_PLUGIN_ROOT}` or relative paths, explicit hook matchers, env-var
   redaction, and zero remote curl-pipe installers.
4. **Distribution & Enablement**: Team Git registry or
   `.claude-plugin/marketplace.json`, pinned tags/SHAs, and official CLI/UI
   enablement (zero hand-edited global IDE state JSONs)?

### Decision Matrix

| Decision | Recommended Default | Alternative | When Alternative Wins |
| --- | --- | --- | --- |
| Authoring Model | Canonical `agentskills.io` + `.mcp.json` + thin manifests | Separate forks per tool | Never (diverges rapidly) |
| Path Strategy | `${CLAUDE_PLUGIN_ROOT}` or relative paths | Hardcoded absolute paths | Never (breaks portability) |
| Context Footprint | `<= 8 KB` `always_on` + lazy `skills/*/SKILL.md` | Large standing rules | Never (causes context rot) |
| Distribution | `marketplace.json` / pinned Git registry | Manual global state edits | Never (corrupts IDE state) |

## Part 2: Gated 6-Phase Delivery Pipeline

```text
1. Scope & Inventory -> 2. Manifest & Budget Gate -> 3. Author Canonical Core
   -> 4. Emit Thin Provider Shims & Hooks -> 5. Preflight & Gate Scan
   -> 6. Package & Distribute
```

| Phase | Core Activity | Exit Gate |
| --- | --- | --- |
| 1. Scope & Inventory | Define plugin namespace, target harnesses, cohesive skills/agents, hooks, MCP servers, and legacy migration plan. | Plugin boundary card recorded. |
| 2. Manifest & Budget Gate | Cap `always_on` rules `<= 8 KB`, cap MCP surface `<= 20` servers / `<= 40` tools, and list explicit hook matchers + env redaction. | **GATE-1** approved before writing manifests/hooks. |
| 3. Author Canonical Core | Write standard `agentskills.io` `skills/*/SKILL.md`, scoped `agents/*.md`, and shared `.mcp.json` with portable paths only. | Zero hardcoded machine-local paths. |
| 4. Emit Thin Provider Shims & Hooks | Emit `plugin.json`, `.claude-plugin/plugin.json`, `gemini-extension.json`, `.cursor-plugin/plugin.json`, and `hooks/hooks.json`. | **GATE-2** cleared for hooks and MCP permissions. |
| 5. Preflight & Gate Scan | Run name-collision check, skill validator (`--fail-on WARN`), and static plugin hygiene scan. | Zero `ERROR` / `WARN` findings. |
| 6. Package & Distribute | Update `.claude-plugin/marketplace.json` or pinned Git registry; enable via official CLI/UI. | **GATE-3** approved before release. |

### HITL Stop-Gates & Retry Cap

- **GATE-1 (Scope & Budget)**: Tool-budget count and explicit matcher list
  before adding eager MCP servers, `always_on` rules, or hooks.
- **GATE-2 (Security & Hooks)**: Env-var redaction, zero secrets, portable path
  audit, and zero remote curl-pipe installers before shipping hooks/MCP.
- **GATE-3 (Distribution)**: Clean validator + static plugin hygiene scan before
  publishing to `marketplace.json` or a team Git registry.
- **Fix-Cycle Cap**: Maximum **3** fix cycles in Phase 5. After 3 failures,
  stop and escalate exact validator/gate output.

## RFC 2119 Style Checklist

- [+] Canonical `agentskills.io` 6-key `SKILL.md` + thin provider manifests.
- [+] Zero hardcoded `C:\Users\`, `/Users/`, or `/home/` paths.
- [+] Bundled `always_on` rules `<= 8 KB`; eager MCP tools `<= 40`.
- [+] Explicit hook matchers, env-var redaction, zero curl-pipe installs.
- [+] Preflight collision check passed; zero global IDE state JSON edits.

## Sign-Off Template

```markdown
### Plugin Delivery Summary
- Plugin: {name} | Targets: Antigravity | Claude | Gemini | Cursor | Copilot
- Phase Reached: {1..6} | Status: [+] COMPLETE | [ ] AWAITING GATE-{1|2|3} | [-] ESCALATED
- Stop-Gates Cleared: GATE-1 [ ] GATE-2 [ ] GATE-3 [ ]
- Checks: Skill Validator [ ] | Plugin Hygiene Gate [ ] | Portable Paths [ ] | Collisions [ ]
```
