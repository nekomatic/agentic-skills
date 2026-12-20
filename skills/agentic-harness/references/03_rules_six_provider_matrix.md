# Six-Provider Matrix: Rules, Hooks, Sandboxes & Plugins

Major coding-agent harnesses converge on the same two-layer governance model:
**soft probabilistic instructions** (`*.md` / `.mdc`) paired with **hard
deterministic enforcement** (lifecycle hooks, permission deny lists, OS
sandboxes, and folder trust).

## Cross-Provider Capability Matrix

| Capability | Claude Code | OpenAI Codex CLI | Google Gemini CLI | GitHub Copilot | Cursor | Antigravity |
| --- | --- | --- | --- | --- | --- | --- |
| Instruction File | `CLAUDE.md` | `AGENTS.md` | `GEMINI.md` (`context.fileName`) | `.github/copilot-instructions.md` + `*.instructions.md` | `.cursor/rules/*.mdc` | `AGENTS.md` / `GEMINI.md` / `.agents/rules/*.md` |
| Hard Hook Location | Settings hooks config | Schema `hooks` | `settings.json` hooks | `.github/hooks/*.json` | `.cursor/hooks.json` | `hooks.json` (camelCase protojson) |
| Blocking Action | Exit `2` or JSON deny | `sandbox_mode` + `granular` reject | JSON `decision: "deny"` or exit `2` | `preToolUse` exit code + message | Deny + `failClosed: true` | `allow` / `deny` / `ask` / `force_ask` (+ `overwrite`) |
| Fail-Open vs Closed | Policy `deny` wins | `never` rejects out-of-scope | Invalid JSON warns; `deny` wins | Policy-driven | Configurable `failClosed: true` | User fail-open; org/sandbox fail-closed |
| OS Sandbox | Container / permission rules | Seatbelt, Bubblewrap, Windows | Docker/Podman, Seatbelt, gVisor, LXC, Low-Integrity | Cloud runner + egress firewall | Enterprise gateway + hooks | WSL Docker (`--rm` + mounts) |
| Plugin Bundle | `.claude-plugin/plugin.json` | Skills + `config.toml` + MCP | `gemini-extension.json` | `plugin.json` | `.cursor-plugin/plugin.json` | `plugins/{name}/plugin.json` (`hooks.json` root) |
| Parallel Isolation | Subagents + worktrees | Profile / container | `--worktree` (`-w`) | Cloud PR branch | Multi-workspace | `share` / `branch` workspaces |

## Soft vs. Hard Control Placement

| Requirement | Put in Soft Rules (`*.md`)? | Put in Hard Hook / Sandbox? |
| --- | --- | --- |
| Coding style, naming, architecture idioms | `[+]` Yes (concise pointers) | `[ ]` Optional linter on `Stop` |
| Exact build, lint, single-test commands | `[+]` Yes (top of `AGENTS.md`) | `[ ]` CI enforcement |
| Block reading `.env` / private keys | `[-]` Never rely on prose alone | `[+]` Yes (`PreToolUse` + sandbox) |
| Block `rm -rf`, `curl \| sh`, unapproved push | `[-]` Never rely on prose alone | `[+]` Yes (`PreToolUse` deny / `ask`) |
| Disable unexpected outbound network | `[-]` Never rely on prose alone | `[+]` Yes (`network_access = false`) |

## Decision Rule

If violating a rule could leak credentials, destroy files outside `.temp/`,
mutate protected branches, or exfiltrate code over the network, it **must** live
in a deterministic hook, OS sandbox, or server-side IAM/CI gate. Prose may
summarize the rule so the agent plans cleanly, never as the sole enforcement
mechanism.
