---
name: agentic-harness
description: >-
  Configure coding-agent instruction hierarchies, lifecycle hooks, folder trust,
  and least-privilege sandboxes across Claude Code, OpenAI Codex CLI, Gemini
  CLI, GitHub Copilot, Cursor, and Antigravity. USE FOR: single-source
  AGENTS.md authoring, @AGENTS.md and GEMINI.md shims, 24KB instruction budgets,
  PreToolUse and PostToolUse JSON stdout/stderr exit-2 contracts, deny-wins hook
  aggregation, command-identity trust pinning, env-var redaction, and dual-axis
  sandbox_mode and approval_policy setup. DO NOT USE FOR: multi-harness plugin
  manifests and marketplaces, SDD or RPI feature planning, autonomous iteration
  loops, multi-agent swarms, or static CI policy scanning.
license: MIT
compatibility: "Stack-agnostic (OpenAI Codex CLI, Claude Code, Gemini CLI, GitHub Copilot, Cursor, Antigravity). Passive technical reference; no shell execution required."
metadata:
  style: tech
---

# Agentic Harness: Rules, Hooks & Sandboxes

This skill provides the cross-provider engineering knowledge needed to author
lean instruction hierarchies, fail-closed lifecycle hooks, folder-trust gates,
and default-closed OS sandboxes across six coding-agent harnesses: OpenAI Codex
CLI, Anthropic Claude Code, Google Gemini CLI, GitHub Copilot, Cursor, and
Antigravity.

## How to use this skill

1. Identify the active provider set, repository layout (single repo vs monorepo),
   and risk posture (local workstation, headless CI, or disposable container).
   Read the **Security boundary** and **Mental model** below before editing any
   instruction file, hook script, or sandbox profile.
2. Pick the matching reference file from the **Capability index** and read it
   before authoring changes. Do not bulk-read every reference file.
3. For concrete, lint-clean layouts showing how root instructions, thin shims,
   hook JSON contracts, and sandbox configs align, open the matching folder
   under `examples/`.
4. Before declaring any harness change done, walk the **Pre-flight checklist**.

Never invent provider hook event names, config keys, or manifest filenames.
Hook schemas and JSON field names differ subtly across harnesses; verify exact
keys in the target harness documentation or schema before enabling a policy.

## Security boundary

Two-layer defense-in-depth applies to every rule, hook, and sandbox config:

- **Soft instructions (`*.md` / `.mdc`) guide judgment; they never enforce
  security.** Secret blocks, destructive command bans, and network egress limits
  belong in deterministic lifecycle hooks, permission deny lists, and OS
  sandboxes -- never in Markdown prose alone.
- **Fail closed for policy and organization hooks.** Parse errors, timeouts,
  crashes, and malformed JSON on mandatory security hooks must block the tool
  call (exit `2` or `failClosed: true`). Only optional ergonomics hooks (such
  as formatters or audio pings) may fail open with visible warnings.
- **Redact host credentials by default.** Third-party hooks execute with the
  invoking user's privileges. Pass an explicit minimal allowlist of non-secret
  environment variables rather than inheriting the full process environment.
- **Treat local config files as accidental-misuse guardrails, not hard admin
  boundaries.** Enforce authoritative controls server-side via CI, IAM, branch
  protection, and egress firewalls.

## Mental model -- five invariants you must hold

These five invariants govern predictable, low-risk agent harnesses:

1. **One canonical `AGENTS.md` prevents rule drift.** Maintain shared build,
   lint, single-test commands, and hard invariants strictly in root `AGENTS.md`.
   Route Claude Code (`@AGENTS.md`), Gemini CLI/Antigravity (`GEMINI.md`),
   Copilot, and Cursor back to it with thin shims rather than parallel copies.
2. **Always-on tokens compound on every turn.** Every byte in root rules is
   re-sent on each model turn, diluting attention and accelerating context rot.
   Target `40--100` lines (hard cap `<= 150` lines / `<= 24 KB` per file and
   `<= 20k` tokens aggregate), pushing depth into path-scoped rules and lazy
   `SKILL.md` directories.
3. **Hooks speak strict JSON `stdout`, logs on `stderr`, and exit `2`.** One
   stray `echo` or banner line on `stdout` breaks JSON deserialization and can
   cause fail-open harnesses to allow a blocked action. Parse `stdin` with real
   JSON libraries (`jq` or Python `json`), never `grep`, `awk`, or `sed`.
4. **Composition is deny-wins and trust is identity-pinned.** When layering org,
   user, project, and plugin hooks, evaluate `continue: false` / `deny` before
   `ask` before `allow`. Key stored trust approvals on `name:command` (plus
   script digest where practical) so a `git pull` mutating a hook invalidates
   trust and re-prompts before execution.
5. **Decouple capability (`sandbox_mode`) from prompting (`approval_policy`).**
   Default to `workspace-write`, `network_access = false`, and
   `writable_roots = []`. In headless mode, `approval_policy = "never"` must
   suppress prompts by *rejecting* out-of-scope operations -- never by elevating
   privileges.

## Capability index

Start with the single most specific reference matching your task, then add a
companion reference only when the change crosses that boundary.

- [01_rules_agents_md_single_source.md](references/01_rules_agents_md_single_source.md): Single-source root `AGENTS.md`, `AGENTS.override.md`, Claude Code `@AGENTS.md` and `.claude/rules/`, Antigravity/Gemini `GEMINI.md` and `.agents/rules/`, Copilot `applyTo`, Cursor `.mdc`, and monorepo nesting.
- [02_rules_budgets_and_hierarchy.md](references/02_rules_budgets_and_hierarchy.md): Upward discovery and deduplication, `40--100` line sweet spot, `150L` / `24 KB` / `20k` token caps, command-first layout, `/init` curation, and directory-dump anti-patterns.
- [03_rules_six_provider_matrix.md](references/03_rules_six_provider_matrix.md): Side-by-side matrix of instruction files, hook locations, blocking semantics, fail-closed posture, OS sandboxes, plugin layouts, and soft-vs-hard control placement across six providers.
- [04_hooks_json_contract_and_exit2.md](references/04_hooks_json_contract_and_exit2.md): Lifecycle event mapping (`SessionStart`, `PreToolUse`, `PostToolUse`, `Stop`), narrow regex matchers, strict `stdout`/`stderr` streams, exit `2` blocking, and Python `PreToolUse` pattern.
- [05_hooks_deny_wins_and_trust.md](references/05_hooks_deny_wins_and_trust.md): Deny-wins OR aggregation (`halt > deny > ask > allow`), command-identity drift detection after `git pull`, fail-closed org vs fail-open user tiers, and subprocess env-var redaction.
- [06_sandbox_dual_axis_and_isolation.md](references/06_sandbox_dual_axis_and_isolation.md): Orthogonal `sandbox_mode` x `approval_policy`, `network_access = false`, Seatbelt/Bubblewrap/gVisor/Docker/Windows Low-Integrity backends, folder-trust gate ordering, and `git worktree` isolation.
- [07_workflow_intake_and_pipeline.md](references/07_workflow_intake_and_pipeline.md): Read-only Socratic architecture intake (`Q1--Q4`), gated 6-phase delivery pipeline (`GATE-1/2/3`), retry caps, and sign-off template.
- [08_security_hardening_and_diagnostics.md](references/08_security_hardening_and_diagnostics.md): Windows NTFS path containment (ADS, reserved device names, reparse escapes), bounded ASCII output box DoS caps, bypass triage diffs, and RFC 2119 style checklist.

## Common task playbooks

Pick the shortest sequence matching your immediate task:

| Task | Load Reference | Verification Step |
| --- | --- | --- |
| Consolidate drifting rule files | `01_rules_agents_md_single_source.md`, `02_rules_budgets_and_hierarchy.md` | Check line count (`<= 150L`) and UTF-8 bytes (`<= 24 KB`) |
| Add a blocking `PreToolUse` hook | `04_hooks_json_contract_and_exit2.md`, `05_hooks_deny_wins_and_trust.md` | Pipe malformed and `.env` JSON fixtures; verify exit `2` / `deny` |
| Configure a least-privilege sandbox | `06_sandbox_dual_axis_and_isolation.md` | Confirm `network_access = false`, `writable_roots = []`, trust on |
| Harden MCP file/box helper tools | `08_security_hardening_and_diagnostics.md` | Test NTFS ADS, `NUL.txt`, symlink escape, and 60 KB box line |

## High-signal replacements

| Do (`[+]`) | Never (`[-]`) |
| --- | --- |
| Single root `AGENTS.md` + thin `@AGENTS.md` shims | Divergent rule copies across provider files |
| `40--100` lines, exact single-test commands first | Raw `/init` directory tree or language tutorial dumps |
| Deterministic hook (`exit 2`) + OS sandbox | Prose-only security bans or secrets in Markdown |
| Strict JSON `stdout` + `stderr` logs + `jq`/Python | Stray `echo` on `stdout` or `grep` JSON scraping |
| Deny-wins OR merge + `name:command` trust key | Last-hook-wins or silent `git pull` hook swaps |
| `workspace-write` + `network_access = false` | `danger-full-access` on developer workstations |
| Gitignored `AGENTS.override.md` / `CLAUDE.local.md` | Tracking personal machine overrides in Git |

## Reusable template asset

- [assets/adr-template.md](assets/adr-template.md): 1-page MADR ADR and EARS acceptance clause template for locking down `AGENTS.md` hierarchy decisions before editing repository rule files.

## Pre-flight checklist before declaring work done

Walk every item whenever you add or modify instruction files, hooks, or sandbox
profiles.

- [ ] Root `AGENTS.md` is the single source of truth; provider files (`CLAUDE.md`, `GEMINI.md`, `.github/copilot-instructions.md`) act as thin shims with zero divergent copies.
- [ ] Every always-on instruction file stays `<= 150` lines and `<= 24 KB` (target `40--100` lines) with exact build, lint, and single-test commands at the top.
- [ ] Raw `/init` dumps, directory trees, generic language tutorials, and secrets are absent from all tracked instruction files.
- [ ] Personal override files (`AGENTS.override.md`, `CLAUDE.local.md`) are listed in `.gitignore` and untracked.
- [ ] Stack-specific guidance lives in path-scoped rules (`.claude/rules/`, `applyTo`, `.mdc`) or lazy `SKILL.md` directories.
- [ ] Every security, secret, and destructive-command rule is backed by a deterministic hook, deny list, or OS sandbox -- not prose alone.
- [ ] Every hook entry specifies a narrow regex `matcher` (no absent or `"*"` wildcards), emits strictly valid JSON on `stdout`, logs on `stderr`, and exits `2` on policy block.
- [ ] Hook scripts parse `stdin` with `jq` or Python `json` (never `grep`, `awk`, or `sed`).
- [ ] Mandatory policy/security hooks fail closed on parse error, crash, or timeout; subprocesses receive a minimal redacted env allowlist.
- [ ] Layered hooks compose with deny-wins precedence and pin project hook trust on `name:command`.
- [ ] Sandbox defaults to `workspace-write`, `network_access = false`, `writable_roots = []`, with folder trust explicitly enabled and zero `danger-full-access` outside disposable VMs/containers.
- [ ] Concurrent coding sessions isolate working copies via `git worktree` (detect existing worktrees before creating new ones).
- [ ] Filesystem and formatting helper tools enforce canonical NTFS path containment and bounded box width/row caps.

Report each check as passed (`[+]`), failed (`[-]`), or not assessed (`[ ]`)
with the exact command, target directory, and observed output.

## Conventions used across this skill

- `[+]` = pass / recommended pattern; `[-]` = fail / anti-pattern; `[ ]` = not yet assessed or conditional option.
- Byte limits use exact UTF-8 byte length on disk (`24,576` bytes = `24 KiB`; Antigravity enforces `24,000` bytes per file).
- Hook examples use Python standard library only (`json`, `os`, `subprocess`, `sys`) and target cross-platform invocation via `uv run python`.
- Windows shell guidance uses native PowerShell commands; POSIX snippets are marked `sh` explicitly.

## Where to look inside this skill

This skill is self-contained -- references explain the *why*, assets provide the
ADR template, and examples show clean *how* layouts:

- `references/` -- capability-indexed deep dives covering rules, hooks, sandboxes, workflows, and diagnostics.
- `assets/adr-template.md` -- MADR ADR + EARS acceptance clause starter.
- `examples/single_source_repo/` -- lean root `AGENTS.md` paired with thin `CLAUDE.md`, `GEMINI.md`, and path-scoped `.cursor/rules/python.mdc`.
- `examples/fail_closed_hook/` -- narrow-matcher `hooks.json` paired with a stdlib Python `PreToolUse` hook blocking `.env` access.
- `examples/workspace_sandbox/` -- default-closed dual-axis `config.toml` sandbox configuration.

When a provider introduces a new hook event or config key not covered here,
stop and verify against the provider's official schema before deploying it.
