# Hook Events, JSON `stdout` Contract & Exit Code `2`

Across Claude Code, Gemini CLI, GitHub Copilot, Cursor, and Antigravity,
lifecycle hooks run synchronously inside the agent loop as external commands
communicating over **`stdin` JSON -> `stdout` JSON + `stderr` diagnostics +
exit code**.

## Cross-Provider Event Mapping & Frequency

| Lifecycle Moment | Typical Event Names | Best Use | Latency Rule |
| --- | --- | --- | --- |
| Session boot | `SessionStart` | Inject brief environment metadata | Once per session |
| Before tool call | `PreToolUse`, `BeforeTool`, `beforeShellExecution`, `beforeMCPExecution`, `beforeReadFile` | Block secrets, unsafe commands, disallowed paths | Narrow regex matcher (`"write_file\|edit_file"`), never `"*"` |
| After tool call | `PostToolUse`, `AfterTool`, `afterFileEdit` | Fast targeted formatter or syntax check | Keep `< 200 ms`; scope by file extension |
| Turn / loop finish | `Stop`, `SubagentStop`, `AfterAgent`, `SessionEnd` | Full lint/test verification gate once | Never run heavy checks per streaming model chunk |

## Interoperable Stream & Exit-Code Contract

- **`stdout`**: **strictly valid JSON** -- zero banner text, zero `echo` debug
  lines, zero ANSI color escapes.
- **`stderr`**: all human-readable diagnostic logs, trace lines, and rejection
  reasons.
- **Exit `0`**: parse JSON output:
  - `{"decision": "allow"}` -- permit call (unless another hook denies).
  - `{"decision": "deny", "reason": "..."}` -- block tool call.
  - `{"decision": "ask", "reason": "..."}` -- escalate to human confirmation.
  - `{"continue": false, "reason": "..."}` -- abort loop immediately.
- **Exit `2`**: **hard blocking denial** -- harness feeds `stderr` back to the
  model as the rejection reason.

## Minimal Cross-Provider `PreToolUse` Hook (Python Stdlib)

```python
#!/usr/bin/env python3
"""Minimal PreToolUse hook blocking .env access and piped remote installs."""
import json
import sys


def extract_target(payload: dict) -> tuple[str, str]:
    tool_input = payload.get("tool_input") or payload.get("toolCall", {}).get("args", {})
    path = str(tool_input.get("path") or tool_input.get("Path") or "")
    command = str(tool_input.get("command") or tool_input.get("CommandLine") or "")
    return path.replace("\\", "/").lower(), command.lower()


def main() -> int:
    try:
        payload = json.load(sys.stdin)
    except json.JSONDecodeError as exc:
        print(f"Blocked: invalid hook JSON input ({exc})", file=sys.stderr)
        return 2  # Fail closed on malformed input.

    path, command = extract_target(payload)
    if path == ".env" or path.endswith("/.env") or "/.env." in path:
        print(json.dumps({"decision": "deny", "reason": "Access to .env files is blocked."}))
        return 0
    if "rm -rf /" in command or ("curl " in command and "| sh" in command):
        print("Blocked destructive or piped-download command.", file=sys.stderr)
        return 2

    print(json.dumps({"decision": "allow"}))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
```

## Matcher Discipline

- Always set an explicit narrow regex `matcher` on `PreToolUse`, `BeforeTool`,
  `PostToolUse`, `AfterTool`, and `PermissionRequest` hooks.
- Never omit `matcher` or use wildcard `"*"` / `".*"`.
- Test hooks offline with piped JSON fixtures before enabling them in team
  repositories.
- When a hook rewrites tool arguments via `overwrite`, emit an explicit notice
  so the model knows which keys changed.

## Checklist

- [+] Narrow regex matchers only (no absent or `"*"` wildcards).
- [+] Real JSON parser (`jq` or Python `json`), never `grep`, `awk`, or `sed`.
- [+] Strict JSON on `stdout`; diagnostics strictly on `stderr`.
- [+] Fail closed (`exit 2`) on malformed JSON input in security hooks.
