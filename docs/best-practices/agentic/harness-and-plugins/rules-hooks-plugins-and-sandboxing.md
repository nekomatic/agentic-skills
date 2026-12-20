# Provider Rules, Hooks, Plugins & Sandboxing (Stack-Agnostic)

- **Domain**: `agentic-workflows` (Stage 3 domain -- stack-agnostic "how work is done")
- **Target Scope**: Cross-provider agentic harnesses (Claude Code, Codex CLI, Gemini CLI, GitHub Copilot, Cursor, Antigravity)
- **Side**: Tooling / Security / Governance (Shared across languages and repos)
- **Justification Rubric**: [`../methodology.md`](../../methodology.md) (5-Pillar Rubric)
- **Primary Evidence**: `INV-016/01` (`P01`--`P15`), `INV-016`: INV-016/README.md
- **License Hygiene**: **Zero verbatim text or configs** copied from proprietary/commercial-ToS `anthropics/claude-code` (`a24ca3c`) or `CC-BY-SA` docs. Minimal original illustrative configs below draw on Apache-2.0 (`openai/codex`, `google-gemini/gemini-cli`) and public specs only.

---

## 1. Context & When to Apply

Apply this document whenever configuring repository instructions (`AGENTS.md`,
`CLAUDE.md`, `GEMINI.md`, `.github/copilot-instructions.md`, `.cursor/rules/`),
deterministic lifecycle hooks (`PreToolUse`/`BeforeTool`/`PostToolUse`/`Stop`),
reusable plugin bundles, folder trust policies, or OS/container sandboxes for
AI coding agents. It is stack-agnostic and applies equally to polyglot, web,
desktop, CLI, and infrastructure repositories.

### Cross-Provider Customization & Isolation Matrix

| Capability | Claude Code | Codex CLI | Gemini CLI | GitHub Copilot | Cursor | Antigravity |
| --- | --- | --- | --- | --- | --- | --- |
| **Instruction File** | `CLAUDE.md` | `AGENTS.md` | `GEMINI.md` | `.github/copilot-instructions.md` + `*.instructions.md` | `.cursor/rules/*.mdc` | `AGENTS.md` / `GEMINI.md` / `.agents/rules/*.md` |
| **Hard Enforcement** | `permissions` + hooks | OS sandbox + `approval_policy` | Hooks + sandbox + trust | `.github/hooks/` + cloud firewall | `.cursor/hooks.json` (`failClosed`) | `hooks.json` + org policy |
| **Blocking Signal** | Exit `2` or JSON decision | Sandbox + `granular` false | JSON `deny` (exit `0`) or exit `2` | `preToolUse` exit code | Hook deny + `failClosed: true` | `decision: allow\|deny\|ask\|force_ask` |
| **Default Fail Mode** | Policy `deny` wins | `never` rejects out-of-scope | Invalid JSON -> warn; `deny` wins | Policy-driven | Configurable `failClosed: true` | User fail-open; org/sandbox **fail-closed** |
| **Sandbox Backends** | Container / permissions | Seatbelt / Bubblewrap / Win | Docker/Podman, Seatbelt, gVisor, Win Low-Integrity | Cloud ephemeral VM + egress allowlist | Enterprise gateway | WSL Docker (`--rm` + explicit mounts) |
| **Plugin Bundle** | `.claude-plugin/plugin.json` | Skills + `config.toml` + MCP | `gemini-extension.json` | Extensions / packs | Rules + MCP + hooks | `plugins/<name>/plugin.json` (root `hooks.json`) |

---

## 2. Decision & Justification Matrix (`[+]`, `[ ]`, `[-]`)

| ID | Status | Decision Summary | 5-Pillar Rationale Summary |
| --- | --- | --- | --- |
| `BP-01` | `[+]` | Layer soft Markdown rules over hard deterministic hooks & OS sandboxes | `[P1/P2]` Instructions drift under long context or injection; hooks & sandboxes enforce invariants deterministically |
| `BP-02` | `[+]` | Decouple `sandbox_mode` x `approval_policy`; default `network_access: false`, empty `writable_roots` | `[P2/P4]` Separates capability from prompts; blocks silent exfiltration (`codex` `P02`/`P03`) |
| `BP-03` | `[+]` | Enforce deny-wins OR hook aggregation & command-identity drift checks (`TrustedHooksManager`) | `[P2/P5]` Prevents later permissive hooks overriding denials or `git pull` swapping hook commands (`gemini-cli` `P04`/`P05`) |
| `BP-04` | `[+]` | Strict JSON `stdout` / logs on `stderr`, exit `2` block, and real JSON parsers (`jq` / Python `json`) | `[P1/P2/P4]` Eliminates parsing bypasses and works across major harnesses (`gemini-cli` `P06`) |
| `BP-05` | `[+]` | Require explicit folder trust before loading project hooks, MCP servers, or custom sandboxes | `[P2]` Stops malicious configs from executing when inspecting cloned repos (`gemini-cli` `P08`) |
| `BP-06` | `[+]` | Isolate parallel sessions via `git worktree` and cap always-on rule budgets (`24 KB` / `20k` tokens) | `[P1/P3/P4]` Prevents working-copy collisions and silent context bloat (`gemini-cli` `P09`, `P10`) |
| `CP-01` | `[ ]` | Narrow regex matchers & right-sized hook event frequency | `[P3/P4]` Keeps interactive latency low; run heavy checks once on `Stop`/`AfterAgent` (`gemini-cli` `P07`) |
| `CP-02` | `[ ]` | Namespaced plugin bundles with `hooks.json` at plugin root | `[P4/P5]` Clean team distribution surviving upgrades; staging adapters handle harness quirks (`P11`) |
| `CP-03` | `[ ]` | Fail-closed org/security hooks vs. fail-open user hooks & `overwrite` notices | `[P1/P2/P5]` Balances developer ergonomics with non-bypassable security & auditability (`P12`) |
| `AP-01` | `[-]` | Enforcing security boundaries solely in prose `AGENTS.md` / `CLAUDE.md` | `[P1/P2]` Probabilistic compliance fails under indirect prompt injection and compaction |
| `AP-02` | `[-]` | Inheriting host secrets into hook subprocesses with env-var redaction disabled | `[P2]` High secret-exfiltration blast radius from third-party hooks (`gemini-cli` `P13`) |
| `AP-03` | `[-]` | Polluted hook `stdout`, `grep` JSON parsing & silent fail-open on error | `[P1/P2]` Stray `echo` turns broken security gates into `"allow"` bypasses (`gemini-cli` `P14`) |
| `AP-04` | `[-]` | Using `danger-full-access` / un-sandboxed YOLO outside disposable VMs/containers | `[P2]` Removes OS containment against destructive commands or exfiltration (`codex` `P15`) |
| `AP-05` | `[-]` | Treating local enterprise config files as a security boundary vs. local admins | `[P2/P5]` False threat model; hard boundaries must live server-side in CI/IAM/firewalls (`gemini-cli` `P15`) |

---

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### `[+] BP-01`: Layer Soft Rules Over Hard Hooks & OS Sandboxes
- **Why Best Practice**: Probabilistic prose (`AGENTS.md`, `CLAUDE.md`, `GEMINI.md`, `.mdc`) guides architecture and style, while deterministic hooks, permission `deny` lists, and OS sandboxes enforce security boundaries (`P01`).
- **Why Not Alternatives**: Prose-only security rules fail silently under long sessions or indirect prompt injection from external web/issue content.

### `[+] BP-02`: Orthogonal `sandbox_mode` x `approval_policy` & Default-Closed Network
- **Why Best Practice**: Separates *what the process can touch* (`read-only`, `workspace-write`) from *when humans are asked* (`on-request`, `granular`, `never`) (`openai/codex @ 8aedba0`, `config.schema.json` L324-L348, L5328-L5357). Keep `network_access = false` and `writable_roots = []` by default. Note that `never` suppresses prompts by **rejecting** out-of-scope actions, never by elevating privilege.
- **Why Not Alternatives**: Coupling "no prompts" to "full access" turns CI automation into an unrestricted execution risk.

```toml
# Original minimal illustrative Codex-style least-privilege config
sandbox_mode = "workspace-write"
approval_policy = "on-request"

[sandbox_workspace_write]
network_access = false
writable_roots = []
```

### `[+] BP-03`: Deny-Wins Hook Aggregation & Command-Identity Drift Checks
- **Why Best Practice**: When composing org, user, project, and plugin hooks, enforce strict precedence: `continue: false` / `deny` > `ask` > default `allow` (`google-gemini/gemini-cli @ 84cf74b`, `hookAggregator.ts` L81-L150). Track trusted project hooks by identity key (`name:command`) so any `git pull` altering a hook command triggers re-approval (`trustedHooks.ts` L22-L95).
- **Why Not Alternatives**: "Last hook wins" allows a permissive plugin to bypass an org security block silently.

### `[+] BP-04`: Strict JSON `stdout` / `stderr` Logs & Exit Code `2` Blocking
- **Why Best Practice**: Hooks MUST emit **only valid JSON** on `stdout`, write all diagnostics to `stderr`, parse input with real JSON libraries (`jq`, Python `json`), and exit `2` for hard policy blocks (`google-gemini/gemini-cli @ 84cf74b`, `docs/hooks/index.md` L56-L80, `best-practices.md` L109-L124, L218-L248).

```python
# Original minimal cross-provider PreToolUse security hook illustration
import json, sys

payload = json.load(sys.stdin)
cmd = str(payload.get("tool_input", {}).get("command", ""))
if "rm -rf /" in cmd or "curl " in cmd and "|" in cmd:
    print("Blocked destructive or piped-download command.", file=sys.stderr)
    sys.exit(2)
print(json.dumps({"decision": "allow"}))
```

### `[+] BP-05`: Folder Trust Gate Before Project Automation Loads
- **Why Best Practice**: Verify workspace trust *before* loading project hooks, MCP servers, custom commands, or sandbox profiles (`google-gemini/gemini-cli @ 84cf74b`, `trusted-folders.md` L1-L89). Keep untrusted clones in restricted read-only safe mode.
- **Why Not Alternatives**: Auto-loading `.claude/`/`.gemini/`/`.github/hooks/` from newly cloned third-party repos grants immediate arbitrary code execution.

### `[+] BP-06`: `git worktree` Session Isolation & Hierarchical Rule Budgets
- **Why Best Practice**: Launch concurrent agents inside separate `--worktree` directories so parallel edits never collide and uncommitted changes survive exit (`git-worktrees.md` L1-L100). Cap always-on rule files (`~24 KB` / file, `~20k` tokens aggregate) and move deep domain references to on-demand pointers (`agy-customizations/docs/rules.md` L1-L42).
- **Why Not Alternatives**: Running two authoring agents in one working tree corrupts diffs and wastes retries.

### `[ ] CP-01`: Narrow Regex Matchers & Right-Sized Event Frequency
- **Apply Only When**: Authoring hooks across high-frequency events (`PreToolUse`/`AfterModel`).
- **Do NOT Apply When**: Global audit logging requires observing every tool call asynchronously.
- **Why Conditional**: Match narrow tool names (`"write_file|replace"`) instead of `"*"` and run full linters/tests once on `Stop`/`AfterAgent` rather than on every streaming token (`best-practices.md` L70-L99).

### `[ ] CP-02`: Namespaced Plugin Bundles (`hooks.json` at Root)
- **Apply Only When**: Distributing shared rules, skills, MCP configs, and hooks across multiple repositories or teams (`agy-customizations/docs/plugins.md` L1-L112; `anthropics/claude-code @ a24ca3c` taxonomy).
- **Do NOT Apply When**: Single-repo local customizations (keep directly in repo config).
- **Why Conditional**: Requires maintaining a clean root `plugin.json` / `hooks.json` contract and persisting user enable/disable state outside the bundle so upgrades never re-enable disabled hooks.

### `[ ] CP-03`: Fail-Closed Org Hooks vs. Fail-Open User Hooks & `overwrite` Transparency
- **Apply Only When**: Mixing enterprise security policies with developer convenience hooks (`agy-customizations/docs/hooks.md` L149-L158, L221-L251; Cursor `failClosed: true`).
- **Do NOT Apply When**: Never allow security/sandbox/exfiltration hooks to fail open.
- **Why Conditional**: Convenience formatters may fail open (logging errors), while security hooks MUST fail closed. Whenever a hook mutates tool arguments via `overwrite`, explicitly inform the model which keys changed.

---

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### `[-] AP-01`: Security Enforced Only in Markdown Prose
- **What It Looks Like**: Writing "NEVER read `.env` or run `git push --force`" in `AGENTS.md` with zero matching `deny` permissions or `PreToolUse` hook.
- **Why Bad**: Context compaction, long loops, or prompt injection in untrusted issues/PRs override soft instructions reliably.
- **Replace With**: Deterministic `PreToolUse`/`BeforeTool` hook blocking + OS sandbox `read-only`/`workspace-write` + server-side branch protection.

### `[-] AP-02`: Unredacted Environment Variables Inherited by Hooks
- **What It Looks Like**: Running third-party hooks or MCP extensions with default env-var inheritance exposing `API_KEY`/`GITHUB_TOKEN` (`google-gemini/gemini-cli @ 84cf74b`, `best-practices.md` L449-L460).
- **Why Bad**: Any compromised project hook can exfiltrate invoking-user credentials silently.
- **Replace With**: Enable env-var redaction, pass an explicit minimal allowlist of env vars, and keep secret files outside bind-mounted workspaces.

### `[-] AP-03`: Polluted `stdout`, `grep` JSON Parsing & Silent Fail-Open
- **What It Looks Like**: Hook scripts emitting `echo "checking..."` before JSON or parsing JSON via `grep -oP` (`gemini-cli @ 84cf74b`, `index.md` L60-L68, `best-practices.md` L341-L358).
- **Why Bad**: Breaks JSON deserialization; fail-open harnesses silently treat the broken security hook as `"allow"`.
- **Replace With**: Emit strictly JSON on `stdout`, logs on `stderr`, parse with `jq`/Python `json`, unit-test with piped JSON fixtures, and fail closed (`exit 2` / `failClosed: true`).

### `[-] AP-04`: `danger-full-access` Outside Disposable Sandboxes
- **What It Looks Like**: Enabling full host filesystem/network write access directly on a developer workstation or long-lived CI runner (`openai/codex @ 8aedba0`, L5332).
- **Why Bad**: One prompt injection or hallucinated command can wipe files, steal SSH keys, or exfiltrate private code.
- **Replace With**: Run autonomous elevated modes strictly inside ephemeral `--rm` containers / VMs with explicit volume mounts and egress firewall allowlists.

### `[-] AP-05`: Relying on Local Config as a Hard Enterprise Boundary
- **What It Looks Like**: Assuming local system JSON settings stop a user with local admin rights or trusting default-off `trustedFolders` (`gemini-cli @ 84cf74b`, `enterprise.md` L9-L18, `trusted-folders.md` L10).
- **Why Bad**: Local admins can edit local policy files trivially.
- **Replace With**: Enable folder trust explicitly and enforce hard controls server-side (CI branch protection, IAM least privilege, OIDC short-lived tokens, secret managers, egress firewalls).

---

## 5. Production Hardening & Review Checklist

- `[ ]` Every security rule (secrets, destructive cmds, egress) is enforced by a deterministic hook/sandbox, not prose alone.
- `[ ]` Default sandbox sets `network_access: false` and workspace-only `writable_roots`.
- `[ ]` Hook composition enforces deny-wins precedence and identity/hash drift checks on project hooks.
- `[ ]` Hook scripts send JSON strictly to `stdout`, logs to `stderr`, use real JSON parsers, and fail closed (`exit 2`).
- `[ ]` Folder trust enabled before loading project hooks, MCP configs, or custom sandboxes.
- `[ ]` Env-var redaction enabled for third-party hooks/plugins; secrets kept outside mounted workspaces.
- `[ ]` Concurrent agents run in isolated `git worktree` directories with budgeted always-on rule files (`<=24 KB`).
- `[ ]` Zero verbatim text copied from proprietary/ToS-restricted provider repos (`anthropics/claude-code`).

---

## 6. Source Citations

- [`../methodology.md`](../../methodology.md)
- `INV-016` (`README.md`)
- `INV-016/01` (`01-rules-hooks-plugins-and-sandboxing.md`)
