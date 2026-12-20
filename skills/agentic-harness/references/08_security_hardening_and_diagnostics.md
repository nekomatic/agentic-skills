# Security Hardening, Tool Boundaries & Bypass Diagnostics

Consolidates high-severity harness-security fixes and filesystem/formatter tool
hardening patterns across platforms.

## Bypass Triage Table

| Failure Mode | Impact | Root Fix |
| --- | --- | --- |
| Third-party hook inherits host env | Secret exfiltration (`API_KEY`, `TOKEN`, cloud creds) | Enable env-var redaction + minimal non-secret allowlist |
| Broken security hook silently allows | Full policy bypass on crash/parse error | Fail closed (`exit 2` / `failClosed: true`) + JSON-only `stdout` + `stderr` logs |
| Malicious `git pull` swaps hook command | Arbitrary code execution | Key trust on `name:command` (plus script hash) to force re-approval |
| `danger-full-access` on developer laptop | Full host compromise | `workspace-write` + `network_access = false` + `writable_roots = []` |
| Mandatory `optional: false` hook skipped on YAML error | Silent gate bypass | Strict schema validation + fail-closed abort |

## Diff: Polluted Hook `stdout` & `grep` JSON Parsing

```sh
# [-] BAD: stray echo breaks JSON parse; grep breaks on escaped quotes
# echo "Checking file..."
# TARGET=$(echo "$INPUT" | grep -oP '"path":"\K[^"]+')

# [+] GOOD: real JSON parser (jq/python), logs on stderr, exit 2 to hard block
echo "Checking file..." >&2
TARGET=$(printf '%s' "$INPUT" | jq -er '.tool_input.path // empty') || exit 2
```

## Diff: Unredacted Subprocess Environment

```python
# [-] BAD: passing full host environment to untrusted hook or MCP subprocess
# subprocess.run(hook_cmd, env=os.environ)

# [+] GOOD: pass minimal explicit non-secret allowlist
SAFE_KEYS = ("PATH", "HOME", "USERPROFILE", "SYSTEMROOT", "TEMP", "TMP", "LANG")
minimal_env = {k: os.environ[k] for k in SAFE_KEYS if k in os.environ}
subprocess.run(hook_cmd, env=minimal_env, input=payload, capture_output=True, timeout=10)
```

## Windows NTFS Path Containment (Tool Boundaries)

Filesystem hooks and MCP tools must not rely on naive string prefix checks
(`resolved.startswith(root)` fails on `/app` vs `/app-secret` and symlinks):

1. Reject null bytes (`\x00`).
2. Expand `~` only on the target OS where valid (never mangle POSIX `~\`).
3. Resolve canonical real paths (`os.path.realpath` / `Path.GetFullPath`).
4. Compare with separator boundary: `resolved == root or resolved.startswith(root + sep)`.
5. On Windows NTFS, reject:
   - Alternate Data Streams (`:` after drive letter).
   - Reserved device names (`CON`, `PRN`, `AUX`, `NUL`, `COM1..9`, `LPT1..9`).
   - Trailing dots or spaces on path segments.
   - Unapproved UNC paths (`\\server\share`) and reparse/symlink escapes.

## Bounded ASCII Output Box Caps (DoS Prevention)

When hooks or MCP tools render ASCII tables or diagnostic boxes, clamp width
and row counts before allocating padding strings to prevent `O(N^2)` memory
expansion:

- `MAX_BOX_TEXT_WIDTH = 100`
- `MAX_BOX_ROWS = 1000`
- Truncate oversized payloads explicitly with a marker rather than padding to
  input length.

## RFC 2119 Style Checklist

- [+] Security invariants enforced by deterministic hooks/sandboxes, not prose alone.
- [+] Always-on instruction files stay `<= 150` lines and `<= 24 KB` (`<= 20k` tokens aggregate).
- [+] Zero directory dumps, tutorials, secrets, or tracked local overrides.
- [+] `sandbox_mode` decoupled from `approval_policy`; `network_access = false`, `writable_roots = []`.
- [+] Zero `danger-full-access` outside disposable VMs/containers.
- [+] Deny-wins hook aggregation + `name:command` trust pinning.
- [+] Narrow hook matchers; strict JSON `stdout`, logs on `stderr`, exit `2` block.
- [+] Env-var redaction enabled on all hook and MCP subprocesses.
- [+] Folder trust enabled; parallel sessions isolated via `git worktree`.
- [+] Filesystem/formatter tools enforce NTFS containment and box width/row caps.
