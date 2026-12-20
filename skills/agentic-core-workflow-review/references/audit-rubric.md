# Agentic Workflow, Prompt & Hook Audit Rubric

Detailed Pass 1 scan criteria, Pass 2 false-positive filters, and minimal diffs for `agentic-core-workflow-review`.

## Contents

- [1. Instructions, Specs & Budget](#1-instructions-specs--budget)
- [2. Hooks, Env Secrets & Sandbox Config](#2-hooks-env-secrets--sandbox-config)
- [3. Memory & MCP Tool Boundaries](#3-memory--mcp-tool-boundaries)
- [4. Pass 2 False-Positive Filter Checklist](#4-pass-2-false-positive-filter-checklist)

## 1. Instructions, Specs & Budget

| Rule ID | Severity | What to Grep / Inspect | Pass 2 Verification | Replacement |
| --- | --- | --- | --- | --- |
| Anti-Pattern | `BLOCK` | `NEVER` / `MUST NOT` security bans in `AGENTS.md`/`CLAUDE.md`/`GEMINI.md` | Check whether matching `permissions.deny`, `PreToolUse` hook, or OS sandbox actually enforces the rule | Deterministic hook (`exit 2`), OS sandbox, server-side IAM/branch protection |
| Anti-Pattern | `CONCERNS` | Rule files `>24 KB`, aggregate always-on rules `>20k` tokens, `AGENTS.md` `>150L` with directory trees/README dumps | Check if content is already split into on-demand `SKILL.md` / `references/` / `llms.txt` | Trim always-on file to irreducible commands/invariants (`<150L`); link on-demand spokes |
| Anti-Pattern | `CONCERNS` | Feature specs missing acceptance scenarios, `[NEEDS CLARIFICATION]`, or `Review Focus`; multi-file PRs with no plan artifact | Exempt trivial 1-file typo/config fixes (avoid heavy SDD ceremony on tiny edits) | Repo scan + `<=5` targeted Qs + vertical-slice spec + `Consumes`/`Produces` plan |

### Minimal Bad -> Good Diff

```diff
- # AGENTS.md (1,400 lines with full folder tree)
- NEVER read .env files or run git push --force.
+ # AGENTS.md (<150 lines -- irreducible pointers only)
+ - Security bans (.env reads, force pushes) are enforced by `.hooks/pre-tool.py` + sandbox.
+ - Deep guides: load `guides/INDEX.md` on demand.
```

## 2. Hooks, Env Secrets & Sandbox Config

| Rule ID | Severity | What to Grep / Inspect | Pass 2 Verification | Replacement |
| --- | --- | --- | --- | --- |
| Anti-Pattern | `BLOCK` | `.specify/extensions.yml`, `optional:\s*false` with warning-and-continue on YAML parse error, missing `failClosed: true` on security hooks | Exempt `optional: true` convenience formatters/notifiers | Strict schema validation + **fail-closed** abort on mandatory hook errors |
| Anti-Pattern | `BLOCK` | Third-party hooks/plugins inheriting full host env (`API_KEY`, `GITHUB_TOKEN`, `AWS_*`) with redaction disabled | Confirm secret files live outside mounted workspaces | Enable env-var redaction + explicit minimal allowlist |
| Anti-Pattern | `BLOCK` | Hook scripts running `echo`/`print` to `stdout` before JSON, `grep -oP` on JSON payloads, or swallowing errors to exit `0` | Confirm diagnostics write exclusively to `stderr` and real JSON parser is used | Strict JSON on `stdout`, logs on `stderr`, `jq`/Python `json`, `exit 2` block |
| Anti-Pattern | `BLOCK` | `danger-full-access`, `network_access\s*=\s*true`, broad `writable_roots`, disabled folder trust (`trustedFolders`) | Exempt ephemeral `--rm` container/VM sandboxes with egress firewall allowlist | `sandbox_mode = "workspace-write"`, `network_access = false`, `writable_roots = []`, trust gate |

### Minimal Bad -> Good Diff

```diff
- echo "checking command..."
- CMD=$(echo "$INPUT" | grep -oP '"command":"\K[^"]+')
- if [[ "$CMD" == *"rm -rf /"* ]]; then echo '{"decision":"deny"}'; fi
+ #!/usr/bin/env python3
+ import json, sys
+ cmd = str(json.load(sys.stdin).get("tool_input", {}).get("command", ""))
+ if "rm -rf /" in cmd:
+     print("Blocked destructive command.", file=sys.stderr)
+     sys.exit(2)
+ print(json.dumps({"decision": "allow"}))
```

```diff
- sandbox_mode = "danger-full-access"
- network_access = true
+ sandbox_mode = "workspace-write"
+ approval_policy = "on-request"
+ [sandbox_workspace_write]
+ network_access = false
+ writable_roots = []
```

## 3. Memory & MCP Tool Boundaries

| Rule ID | Severity | What to Grep / Inspect | Pass 2 Verification | Replacement |
| --- | --- | --- | --- | --- |
| Anti-Pattern | `BLOCK` | Raw assistant reflections, secrets, or user PII auto-written to global memory without schema/scope/TTL | Confirm project facts are separated from operator preferences and return `Found`/`Replaced` | Schema-validated writes, scope tags, provenance, PII redaction, TTL/delete hook |
| Anti-Pattern | `BLOCK` | `startsWith\(allowedRoot\)`, missing `realpath`/symlink check, no Windows NTFS ADS (`:`)/device (`CON`/`NUL`)/trailing-dot/UNC guard, POSIX `~\` mangling | Confirm platform check gates `~\` strictly to Windows and appends path separator | Canonical realpath + separator boundary + NTFS rejects + Windows-only `~\` |
| Anti-Pattern | `CONCERNS` | Unbounded `repeat\(' ',\s*maxLen\)` / ASCII box rendering with no width or row caps | Check if input length is already clamped upstream (`<=100` cols / `<=1000` rows) | Enforce `MAX_BOX_TEXT_WIDTH = 100` and `MAX_BOX_ROWS = 1000` |

### Minimal Bad -> Good Diff

```diff
- if (!path.resolve(root, input).startsWith(root)) throw new Error("escape");
+ // Reject null bytes, symlinks escaping root, sibling prefix (/app vs /app-secret),
+ // Windows NTFS ADS (:), reserved device names (CON/NUL/COM1..9), trailing dots/spaces,
+ // and unapproved UNC paths; expand "~\..." only when isWindows() is true.
+ const resolved = fs.realpathSync(path.resolve(root, safeExpandTilde(input, isWindows())));
+ if (resolved !== root && !resolved.startsWith(root + path.sep)) throw new Error("escape");
```

## 4. Pass 2 False-Positive Filter Checklist

- `[ ]` Confirm `optional: true` convenience hooks are NOT blocked as mandatory policy bypasses.
- `[ ]` Do NOT flag prose mentions of security policy in `AGENTS.md` when a matching hook/sandbox/CI gate exists.
- `[ ]` Do NOT flag trivial 1-file typo fixes for lacking a full `Spec-Kit` feature directory.
- `[ ]` Confirm local enterprise JSON configs are NOT treated as a security boundary against local admins (hard controls live server-side in IAM/CI/firewalls).
- `[ ]` Verify no proprietary or `CC-BY-SA-4.0` text was copied verbatim into repo rules or templates.
