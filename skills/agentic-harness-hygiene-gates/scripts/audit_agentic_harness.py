# /// script
# requires-python = ">=3.11"
# dependencies = []
# ///
"""Static gate scanner for stack-agnostic AI coding agent harness configs.

Checks AGH001-AGH008:
  AGH001: AGENTS.md / CLAUDE.md / GEMINI.md / copilot-instructions.md > 24KB
  AGH002: danger-full-access in sandbox/agent config
  AGH003: network_access explicitly enabled (true)
  AGH004: optional: false / mandatory hook paired with fail-open semantics
  AGH005: Missing or wildcard (*) matcher in hooks.json / hooks YAML
  AGH006: Unredacted env-var forwarding or secret inheritance in hook/MCP config
  AGH007: grep/awk/sed hook JSON parsing or unredirected echo stdout pollution
  AGH008: Disabled folder-trust, broad writable_roots, or omitted writable_roots

Read-only: never executes hooks, MCP servers, or agent CLIs.
Exit codes: 0 = pass, 1 = findings reported, 2 = usage/input error.
"""
from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

SKIP_DIRS = {".git", "bin", "obj", "node_modules", ".temp", ".vs", "__pycache__", ".venv", "venv"}
CONFIG_SUFFIXES = {".json", ".jsonc", ".toml", ".yaml", ".yml"}
SHELL_SUFFIXES = {".sh", ".bash", ".zsh", ".ps1"}
INSTRUCTION_NAMES = {"agents.md", "claude.md", "gemini.md", "copilot-instructions.md"}
HOOK_EVENTS = {"PreToolUse", "BeforeTool", "PostToolUse", "AfterTool", "PermissionRequest"}

DANGER_FULL_ACCESS = re.compile(r"\bdanger-full-access\b", re.IGNORECASE)
NETWORK_ACCESS_TRUE = re.compile(r"""["']?network[_-]?access["']?\s*[:=]\s*["']?true["']?\b""", re.IGNORECASE)
OPTIONAL_FALSE = re.compile(r"""["']?optional["']?\s*[:=]\s*["']?false["']?\b""", re.IGNORECASE)
FAIL_OPEN_MARK = re.compile(
    r"""(?:["']?fail[_-]?open["']?\s*[:=]\s*["']?true["']?\b|["']?fail[_-]?closed["']?\s*[:=]\s*["']?false["']?\b|["']?continue[_-]?on[_-]?error["']?\s*[:=]\s*["']?true["']?\b|warn\s+(?:and|&)\s+continue)""",
    re.IGNORECASE,
)
SECURITY_HOOK_HINT = re.compile(r"\b(?:security|policy|guard|mandatory|block|deny)\b", re.IGNORECASE)
FAIL_CLOSED_FALSE = re.compile(r"""["']?fail[_-]?closed["']?\s*[:=]\s*["']?false["']?\b|["']?fail[_-]?open["']?\s*[:=]\s*["']?true["']?\b""", re.IGNORECASE)
ENV_UNREDACTED = re.compile(
    r"""(?:["']?inherit[_-]?env["']?\s*[:=]\s*["']?true["']?\b|["']?(?:env[_-]?redaction|redact[_-]?env)["']?\s*[:=]\s*["']?false["']?\b|["']?(?:forward[_-]?env|pass[_-]?env|include[_-]?env)["']?\s*[:=]\s*(?:\[\s*)?["']\*["'])""",
    re.IGNORECASE,
)
ENV_SECRET_FWD = re.compile(
    r"""["']?[A-Z0-9_]*(?:API[_-]?KEY|SECRET|TOKEN|PASSWORD)[A-Z0-9_]*["']?\s*[:=]\s*["']?\$\{?[A-Za-z_][A-Za-z0-9_]*\}?["']?""",
    re.IGNORECASE,
)
GREP_JSON = re.compile(
    r"\b(?:grep|awk|sed)\b[^\n]*(?:tool_input|tool_name|permissionDecision|hook_event|hookEvent|\"decision\"|'decision')",
    re.IGNORECASE,
)
ECHO_STDOUT = re.compile(r"""^\s*echo\s+["']?(?:checking|running|starting|debug|info|hook|validating)\b""", re.IGNORECASE)
TRUST_BAD = re.compile(
    r"""(?:["']?(?:trusted[_-]?folders|trust[_-]?workspace)["']?\s*[:=]\s*["']?false["']?\b|["']?(?:skip[_-]?trust|auto[_-]?trust)["']?\s*[:=]\s*["']?true["']?\b)""",
    re.IGNORECASE,
)
WRITABLE_ROOTS_LINE = re.compile(r"""["']?writable[_-]?roots["']?\s*[:=]\s*(.*)""", re.IGNORECASE)
BROAD_ROOT_TOKEN = re.compile(r"""["'](?:/|/\*\*|[A-Za-z]:\\+|[A-Za-z]:/|~|~/|\$HOME|\.\.|\.\./)["']""")
SANDBOX_WORKSPACE_WRITE = re.compile(r"""["']?sandbox[_-]?mode["']?\s*[:=]\s*["']workspace-write["']""", re.IGNORECASE)
YAML_HOOK_EVENT = re.compile(r"^\s*(PreToolUse|BeforeTool|PostToolUse|AfterTool|PermissionRequest)\s*:", re.MULTILINE)
WILDCARD_MATCHER = re.compile(r"""["']?matcher["']?\s*[:=]\s*["'](?:\*|\.\*)["']""")


def _line_no(text: str, index: int) -> int:
    return text.count("\n", 0, index) + 1


def _is_comment_line(line: str, suffix: str) -> bool:
    stripped = line.lstrip()
    if suffix in (".toml", ".yaml", ".yml", ".sh", ".bash", ".zsh", ".ps1"):
        return stripped.startswith("#")
    if suffix == ".jsonc":
        return stripped.startswith("//")
    return False


def _load_config(config_path: Path | None) -> tuple[set[str], int]:
    default_max = 24576
    if config_path is None:
        return set(), default_max
    if not config_path.exists() or not config_path.is_file():
        print(f"ERROR: config file not found: {config_path}", file=sys.stderr)
        raise SystemExit(2)
    try:
        data = json.loads(config_path.read_text(encoding="utf-8-sig"))
    except (OSError, json.JSONDecodeError) as exc:
        print(f"ERROR: failed to parse config {config_path}: {exc}", file=sys.stderr)
        raise SystemExit(2) from exc
    if not isinstance(data, dict):
        return set(), default_max
    disabled = {str(r) for r in data.get("disabledRules", [])}
    max_bytes = data.get("maxInstructionBytes", default_max)
    if not isinstance(max_bytes, int) or max_bytes <= 0:
        print("ERROR: maxInstructionBytes must be a positive integer.", file=sys.stderr)
        raise SystemExit(2)
    return disabled, max_bytes


def _check_hooks_json(rel: str, text: str, emit) -> None:
    try:
        data = json.loads(text)
    except json.JSONDecodeError:
        return
    if not isinstance(data, dict):
        return
    hooks_obj = data.get("hooks") if isinstance(data.get("hooks"), dict) else data
    for event_name, entries in hooks_obj.items():
        if event_name not in HOOK_EVENTS or not isinstance(entries, list):
            continue
        for idx, entry in enumerate(entries, start=1):
            if not isinstance(entry, dict):
                continue
            matcher = entry.get("matcher")
            if matcher is None or (isinstance(matcher, str) and matcher.strip() in ("", "*", ".*")):
                m = re.search(rf'"{re.escape(event_name)}"', text)
                ln = _line_no(text, m.start()) if m else 1
                emit(
                    "AGH005",
                    "WARN",
                    rel,
                    ln,
                    f"Hook event `{event_name}` entry #{idx} has missing or wildcard matcher `{matcher!r}`; scope to narrow tool regexes.",
                )


def _check_hooks_yaml(rel: str, text: str, emit) -> None:
    for m in YAML_HOOK_EVENT.finditer(text):
        event_name = m.group(1)
        start = m.start()
        next_match = YAML_HOOK_EVENT.search(text, m.end())
        block = text[start : next_match.start() if next_match else len(text)]
        if "matcher:" not in block or WILDCARD_MATCHER.search(block):
            emit(
                "AGH005",
                "WARN",
                rel,
                _line_no(text, start),
                f"Hook event `{event_name}` omits matcher or uses wildcard matcher; scope to narrow tool regexes.",
            )


def _check_writable_roots(rel: str, text: str, suffix: str, emit) -> None:
    has_roots_key = False
    lines = text.splitlines()
    for idx, line in enumerate(lines, start=1):
        if _is_comment_line(line, suffix):
            continue
        m = WRITABLE_ROOTS_LINE.search(line)
        if m:
            has_roots_key = True
            rest = m.group(1)
            # Include short multiline JSON/YAML array slice
            window = rest + "\n" + "\n".join(lines[idx : idx + 6]) if "[" in rest and "]" not in rest else rest
            if not window.strip():
                window = "\n".join(lines[idx : idx + 6])
            for bm in BROAD_ROOT_TOKEN.finditer(window):
                emit(
                    "AGH008",
                    "WARN",
                    rel,
                    idx,
                    f"Overly broad writable_roots entry {bm.group(0)}; restrict to explicit minimal workspace subdirectories or [].",
                )
    if suffix in (".toml", ".json", ".jsonc", ".yaml", ".yml"):
        sm = SANDBOX_WORKSPACE_WRITE.search(text)
        if sm and not has_roots_key and "writable_roots" not in text and "writableRoots" not in text:
            emit(
                "AGH008",
                "WARN",
                rel,
                _line_no(text, sm.start()),
                "sandbox_mode `workspace-write` omits explicit `writable_roots` setting; default to `writable_roots = []`.",
            )


def scan_dir(target: Path, disabled: set[str], max_instruction_bytes: int) -> list[dict[str, object]]:
    findings: list[dict[str, object]] = []

    def emit(rule: str, severity: str, rel: str, line: int, message: str) -> None:
        if rule not in disabled:
            findings.append({"rule": rule, "severity": severity, "file": rel, "line": line, "message": message})

    for path in sorted(target.rglob("*")):
        rel_path = path.relative_to(target)
        if any(part in SKIP_DIRS for part in rel_path.parts) or not path.is_file():
            continue
        rel = rel_path.as_posix()
        name_lower = path.name.lower()
        suffix = path.suffix.lower()

        if name_lower in INSTRUCTION_NAMES:
            try:
                size = path.stat().st_size
            except OSError as exc:
                print(f"WARN: failed to stat {path}: {exc}", file=sys.stderr)
                continue
            if size > max_instruction_bytes:
                emit(
                    "AGH001",
                    "WARN",
                    rel,
                    1,
                    f"Instruction file is {size} bytes (exceeds {max_instruction_bytes}-byte budget); trim root rules and delegate details.",
                )

        if suffix not in CONFIG_SUFFIXES and suffix not in SHELL_SUFFIXES and suffix != ".md":
            continue

        try:
            text = path.read_text(encoding="utf-8-sig", errors="replace")
        except OSError as exc:
            print(f"WARN: failed to read {path}: {exc}", file=sys.stderr)
            continue

        lines = text.splitlines()

        if suffix in CONFIG_SUFFIXES:
            for idx, line in enumerate(lines, start=1):
                if _is_comment_line(line, suffix):
                    continue
                if DANGER_FULL_ACCESS.search(line):
                    emit("AGH002", "ERROR", rel, idx, "`danger-full-access` removes OS sandbox containment; use `read-only` or `workspace-write`.")
                if NETWORK_ACCESS_TRUE.search(line):
                    emit("AGH003", "ERROR", rel, idx, "`network_access` enabled; default to `false` and enforce egress allowlists externally.")
                if ENV_UNREDACTED.search(line) or ENV_SECRET_FWD.search(line):
                    emit("AGH006", "ERROR", rel, idx, "Unredacted env-var inheritance or secret forwarding in hook/MCP config; restrict to non-secret allowlist.")
                if TRUST_BAD.search(line):
                    emit("AGH008", "WARN", rel, idx, "Folder-trust gate disabled or auto-trusted; require explicit workspace trust before loading hooks/MCP.")

            if "hooks" in name_lower:
                if suffix == ".json":
                    _check_hooks_json(rel, text, emit)
                elif suffix in (".yaml", ".yml"):
                    _check_hooks_yaml(rel, text, emit)

            _check_writable_roots(rel, text, suffix, emit)

            opt_m = OPTIONAL_FALSE.search(text)
            fo_m = FAIL_OPEN_MARK.search(text)
            if opt_m and fo_m:
                emit("AGH004", "ERROR", rel, _line_no(text, fo_m.start()), "Mandatory entry (`optional: false`) allows fail-open execution; enforce fail-closed blocking.")
            elif FAIL_CLOSED_FALSE.search(text) and SECURITY_HOOK_HINT.search(text):
                fc_m = FAIL_CLOSED_FALSE.search(text)
                assert fc_m is not None
                emit("AGH004", "ERROR", rel, _line_no(text, fc_m.start()), "Security/policy hook config sets fail-open mode; mandatory policy hooks must fail closed.")

        if suffix == ".md":
            opt_m = OPTIONAL_FALSE.search(text)
            fo_m = FAIL_OPEN_MARK.search(text)
            if opt_m and fo_m:
                emit("AGH004", "ERROR", rel, _line_no(text, fo_m.start()), "Workflow instruction marks `optional: false` hook with warn-and-continue/fail-open behavior.")

        if suffix in SHELL_SUFFIXES:
            is_hook_script = "hook" in rel.lower() or "permissionDecision" in text or "tool_input" in text
            for idx, line in enumerate(lines, start=1):
                if _is_comment_line(line, suffix):
                    continue
                if GREP_JSON.search(line):
                    emit("AGH007", "ERROR", rel, idx, "Fragile grep/awk/sed parsing of hook JSON payload; use `jq` or Python `json`.")
                if is_hook_script and ECHO_STDOUT.search(line) and ">&2" not in line and "1>&2" not in line:
                    emit("AGH007", "ERROR", rel, idx, "Unredirected `echo` in hook script pollutes JSON `stdout`; send diagnostics to `stderr` (`>&2`).")

    return findings


def main() -> int:
    parser = argparse.ArgumentParser(description="Static scanner for stack-agnostic AI agent harness hygiene.")
    parser.add_argument("target_dir", help="Path to target repository or config directory.")
    parser.add_argument("--config", type=Path, default=None, help="Optional JSON policy config file.")
    parser.add_argument("--fail-on", choices=("ERROR", "WARN"), default="ERROR")
    args = parser.parse_args()

    target = Path(args.target_dir)
    if not target.exists() or not target.is_dir():
        print(f"ERROR: target directory not found: {target}", file=sys.stderr)
        return 2

    disabled, max_bytes = _load_config(args.config)
    findings = scan_dir(target, disabled, max_bytes)
    errors = sum(1 for f in findings if f["severity"] == "ERROR")
    warns = sum(1 for f in findings if f["severity"] == "WARN")
    print(json.dumps({"tool": "audit_agentic_harness", "target": target.as_posix(), "summary": {"total": len(findings), "errors": errors, "warnings": warns}, "findings": findings}, indent=2))
    return 1 if (findings if args.fail_on == "WARN" else errors > 0) else 0


if __name__ == "__main__":
    raise SystemExit(main())
