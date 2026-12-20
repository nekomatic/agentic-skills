#!/usr/bin/env python3
"""Minimal fail-closed PreToolUse hook blocking .env access and piped installs."""
import json
import sys


def main() -> int:
    try:
        payload = json.load(sys.stdin)
    except json.JSONDecodeError as exc:
        print(f"Blocked: malformed hook JSON ({exc})", file=sys.stderr)
        return 2

    tool_input = payload.get("tool_input") or {}
    raw_path = str(tool_input.get("path") or tool_input.get("Path") or "")
    norm_path = raw_path.replace("\\", "/").lower()
    if norm_path == ".env" or norm_path.endswith("/.env") or "/.env." in norm_path:
        print(json.dumps({"decision": "deny", "reason": "Access to .env files is blocked."}))
        return 0

    cmd = str(tool_input.get("command") or tool_input.get("CommandLine") or "").lower()
    if "rm -rf /" in cmd or ("curl " in cmd and "| sh" in cmd):
        print("Blocked destructive or piped-download command.", file=sys.stderr)
        return 2

    print(json.dumps({"decision": "allow"}))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
