# Deny-Wins Aggregation, Trust Pinning & Env-Var Redaction

When organization, user, project, and plugin hooks coexist on the same event,
composition **must** fail safe: no permissive downstream hook may override an
earlier security denial, and repository updates swapping hook commands must
invalidate stored trust automatically.

## Deny-Wins OR Aggregation Precedence

```text
Highest precedence
  1. continue: false / exit 2  -> Abort loop or hard block immediately
  2. decision: "deny"          -> Block tool call (cannot be overridden by "allow")
  3. decision: "ask"           -> Escalate to human confirmation
  4. decision: "allow"         -> Permit only if zero hooks denied or asked
Lowest precedence
```

```python
def merge_hook_decisions(results: list[dict]) -> dict:
    """Deny-wins OR composition across org/user/project/plugin hooks."""
    for res in results:
        if res.get("continue") is False:
            return {
                "continue": False,
                "decision": "deny",
                "reason": res.get("reason", "Halted by hook"),
            }
    for res in results:
        if res.get("decision") == "deny":
            return {
                "decision": "deny",
                "reason": res.get("reason", "Denied by policy hook"),
            }
    for res in results:
        if res.get("decision") == "ask":
            return {
                "decision": "ask",
                "reason": res.get("reason", "Approval required"),
            }
    return {"decision": "allow"}
```

Never implement "last hook wins" override semantics for security hooks.

## Command-Identity Drift Detection

Never trust a project hook by **name alone** (such as `"lint-check"`). Pin
trust decisions to **`name:command`** (and optionally the SHA-256 digest of the
target script file):

- If a PR modifies the hook command and a teammate pulls it, the identity key
  changes immediately.
- The harness downgrades the hook to **untrusted** and re-prompts before
  executing it.

## Fail-Closed Org Hooks vs. Fail-Open User Hooks

| Hook Tier | On Parse / Crash / Timeout Error | Rationale |
| --- | --- | --- |
| Organization / Security / Sandbox | **Fail-Closed** (deny / block tool call) | A broken security gate must never silently become `"allow"` |
| Mandatory Extension (`optional: false`) | **Fail-Closed** (strict schema validation + abort) | Malformed config must not skip required policy checks |
| User Convenience (formatters, sounds) | May Fail-Open (log error clearly) | Avoids blocking inner-loop edits on optional tooling bugs |

## Environment-Variable Redaction

Hooks execute as the invoking user and inherit every environment variable
(`OPENAI_API_KEY`, `GITHUB_TOKEN`, cloud credentials) unless explicitly
filtered. Several harnesses leave env-var redaction **disabled by default**.

```python
import os
import subprocess

ALLOWED_ENV_KEYS = ("PATH", "HOME", "USERPROFILE", "SYSTEMROOT", "TEMP", "TMP", "LANG")


def run_hook_safely(cmd: list[str], payload_bytes: bytes) -> subprocess.CompletedProcess[bytes]:
    """Run a hook subprocess with a minimal non-secret environment allowlist."""
    minimal_env = {k: os.environ[k] for k in ALLOWED_ENV_KEYS if k in os.environ}
    return subprocess.run(
        cmd,
        input=payload_bytes,
        env=minimal_env,
        capture_output=True,
        timeout=10,
        check=False,
    )
```

Never configure `inherit_env: true`, `env_redaction: false`, `forward_env: "*"`,
or direct forwarding of secret-named variables (`API_KEY`, `TOKEN`, `SECRET`,
`PASSWORD`) in hook or MCP configs.

## Checklist

- [+] Layered hooks evaluate `halt > deny > ask > allow`.
- [+] Stored project hook trust keys include `name:command` (plus digest where practical).
- [+] Mandatory policy hooks fail closed on parse error, crash, or timeout.
- [+] Hook subprocesses receive a minimal non-secret env allowlist.
