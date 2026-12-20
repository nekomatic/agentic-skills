# /// script
# requires-python = ">=3.11"
# dependencies = []
# ///
"""Static gate scanner for cross-provider AI coding agent plugin packages.

Checks PLG001-PLG008:
  PLG001: Missing or invalid plugin manifest (plugin.json / .claude-plugin / gemini-extension / .cursor-plugin)
  PLG002: Hardcoded machine-local absolute paths instead of ${CLAUDE_PLUGIN_ROOT} or relative paths
  PLG003: Wildcard/empty/missing hook matchers in hooks.json
  PLG004: Unredacted secret literals or env-var forwarding in MCP/hook configs
  PLG005: Bloated always_on rule files (> maxAlwaysOnRuleBytes, default 8192)
  PLG006: Excessive eager MCP server (>20) or tool (>40) count
  PLG007: Invalid bundled skills/<name>/SKILL.md frontmatter
  PLG008: Remote curl/wget pipe-to-shell or iex/irm install commands

Read-only: never executes hooks, MCP servers, or installers.
Exit codes: 0 = pass, 1 = findings reported, 2 = usage/input error.
"""
from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

SKIP_DIRS = {".git", "node_modules", ".temp", "__pycache__", ".venv", "venv"}
MANIFEST_REL_PATHS = (
    "plugin.json",
    ".claude-plugin/plugin.json",
    "gemini-extension.json",
    ".cursor-plugin/plugin.json",
)
HOOK_EVENTS = {"PreToolUse", "BeforeTool", "PostToolUse", "AfterTool", "PermissionRequest"}
ABS_USER_PATH = re.compile(r"(?:[A-Za-z]:\\+Users\\+|[A-Za-z]:/+Users/+|(?<!\$\{CLAUDE_PLUGIN_ROOT\})/Users/[A-Za-z0-9._-]+/|/home/[A-Za-z0-9._-]+/)")
INHERIT_ENV_TRUE = re.compile(r"""["']?(?:inherit[_-]?env)["']?\s*[:=]\s*["']?true["']?\b|["']?(?:env[_-]?redaction|redact[_-]?env)["']?\s*[:=]\s*["']?false["']?\b|["']?(?:forward[_-]?env|pass[_-]?env)["']?\s*[:=]\s*(?:\[\s*)?["']\*["']""", re.IGNORECASE)
SECRET_LITERAL = re.compile(r"""["'][A-Z0-9_]*(?:API[_-]?KEY|SECRET|TOKEN|PASSWORD)[A-Z0-9_]*["']\s*[:=]\s*["'](?!\$\{?|\$[A-Z_]|<)[^"']{8,}["']""", re.IGNORECASE)
CURL_PIPE = re.compile(r"(?:\b(?:curl|wget)\b[^\n|]*\|\s*(?:sh|bash|zsh)\b|\b(?:iex|Invoke-Expression)\s*\(\s*(?:irm|Invoke-RestMethod)\b)", re.IGNORECASE)
FM_BLOCK = re.compile(r"\A\ufeff?---\r?\n(.*?)\r?\n---(?:\r?\n|\Z)", re.DOTALL)
XML_TAG = re.compile(r"</?[A-Za-z][A-Za-z0-9_-]*(?:\s[^>]*)?>")


def _line_no(text: str, pos: int) -> int:
    return text.count("\n", 0, pos) + 1


def _load_policy(config_path: Path | None) -> tuple[set[str], int, int, int]:
    max_rule_bytes, max_servers, max_tools = 8192, 20, 40
    if config_path is None:
        return set(), max_rule_bytes, max_servers, max_tools
    if not config_path.is_file():
        print(f"ERROR: config file not found: {config_path}", file=sys.stderr)
        raise SystemExit(2)
    try:
        data = json.loads(config_path.read_text(encoding="utf-8-sig"))
    except (OSError, json.JSONDecodeError) as exc:
        print(f"ERROR: failed to parse config {config_path}: {exc}", file=sys.stderr)
        raise SystemExit(2) from exc
    if not isinstance(data, dict):
        return set(), max_rule_bytes, max_servers, max_tools
    disabled = {str(r) for r in data.get("disabledRules", [])}
    max_rule_bytes = int(data.get("maxAlwaysOnRuleBytes", max_rule_bytes))
    max_servers = int(data.get("maxMcpServers", max_servers))
    max_tools = int(data.get("maxMcpTools", max_tools))
    return disabled, max_rule_bytes, max_servers, max_tools


def _check_manifests(target: Path, emit) -> None:
    found_any = False
    for rel in MANIFEST_REL_PATHS:
        mp = target / rel
        if not mp.is_file():
            continue
        found_any = True
        try:
            obj = json.loads(mp.read_text(encoding="utf-8-sig"))
        except (OSError, json.JSONDecodeError) as exc:
            emit("PLG001", "ERROR", rel, 1, f"Invalid plugin manifest JSON: {exc}")
            continue
        if not isinstance(obj, dict) or not isinstance(obj.get("name"), str) or not obj["name"].strip():
            emit("PLG001", "ERROR", rel, 1, "Plugin manifest must be a JSON object with a non-empty string `name`.")
    if not found_any:
        emit("PLG001", "ERROR", ".", 1, "No plugin manifest found (`plugin.json`, `.claude-plugin/plugin.json`, `gemini-extension.json`, or `.cursor-plugin/plugin.json`).")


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
                emit("PLG003", "WARN", rel, _line_no(text, m.start()) if m else 1, f"Hook event `{event_name}` entry #{idx} has missing, empty, or wildcard matcher.")


def _check_mcp_json(rel: str, text: str, max_servers: int, max_tools: int, emit) -> None:
    try:
        data = json.loads(text)
    except json.JSONDecodeError:
        return
    if not isinstance(data, dict):
        return
    servers = data.get("mcpServers") if isinstance(data.get("mcpServers"), dict) else (data.get("servers") if isinstance(data.get("servers"), dict) else None)
    if isinstance(servers, dict):
        if len(servers) > max_servers:
            emit("PLG006", "WARN", rel, 1, f"MCP config declares {len(servers)} eager servers (limit {max_servers}); split or lazy-load.")
        tool_total = 0
        for cfg in servers.values():
            if isinstance(cfg, dict) and isinstance(cfg.get("tools"), list):
                tool_total += len(cfg["tools"])
        if tool_total > max_tools:
            emit("PLG006", "WARN", rel, 1, f"MCP config declares {tool_total} eager tools (limit {max_tools}); trim tool surface.")
    if isinstance(data.get("tools"), list) and len(data["tools"]) > max_tools:
        emit("PLG006", "WARN", rel, 1, f"MCP config declares {len(data['tools'])} eager tools (limit {max_tools}).")


def _check_bundled_skill(skill_md: Path, rel: str, emit) -> None:
    try:
        raw = skill_md.read_bytes()
    except OSError:
        emit("PLG007", "ERROR", rel, 1, "Failed to read bundled `SKILL.md`.")
        return
    if raw.startswith(b"\xef\xbb\xbf"):
        emit("PLG007", "ERROR", rel, 1, "Bundled `SKILL.md` must be UTF-8 without BOM (leading BOM breaks strict frontmatter parsers such as JetBrains IDE).")
    text = raw.decode("utf-8-sig", errors="replace")
    m = FM_BLOCK.match(text)
    if not m:
        emit("PLG007", "ERROR", rel, 1, "Bundled `SKILL.md` is missing YAML frontmatter block.")
        return
    fm = m.group(1)
    if XML_TAG.search(fm):
        emit("PLG007", "ERROR", rel, 1, "XML-like `<...>` tag found inside bundled `SKILL.md` YAML frontmatter.")
    nm = re.search(r"(?m)^name:\s*(\S+)\s*$", fm)
    if not nm:
        emit("PLG007", "ERROR", rel, 1, "Bundled `SKILL.md` frontmatter is missing `name:`.")
    elif nm.group(1).strip('"\'') != skill_md.parent.name:
        emit("PLG007", "ERROR", rel, 1, f"Bundled `SKILL.md` `name:` (`{nm.group(1)}`) does not match directory `{skill_md.parent.name}`.")
    if not re.search(r"(?m)^description:\s*\S+", fm):
        emit("PLG007", "ERROR", rel, 1, "Bundled `SKILL.md` frontmatter is missing `description:`.")


def scan_dir(target: Path, disabled: set[str], max_rule_bytes: int, max_servers: int, max_tools: int) -> list[dict[str, object]]:
    findings: list[dict[str, object]] = []

    def emit(rule: str, severity: str, rel: str, line: int, message: str) -> None:
        if rule not in disabled:
            findings.append({"rule": rule, "severity": severity, "file": rel, "line": line, "message": message})

    _check_manifests(target, emit)

    for path in sorted(target.rglob("*")):
        rel_path = path.relative_to(target)
        if any(part in SKIP_DIRS for part in rel_path.parts) or not path.is_file():
            continue
        rel = rel_path.as_posix()
        name_lower = path.name.lower()
        suffix = path.suffix.lower()

        if name_lower == "skill.md" and "skills" in rel_path.parts:
            _check_bundled_skill(path, rel, emit)

        if suffix not in (".json", ".jsonc", ".md", ".yaml", ".yml", ".toml", ".sh", ".ps1", ".bash"):
            continue
        try:
            text = path.read_text(encoding="utf-8-sig", errors="replace")
        except OSError as exc:
            print(f"WARN: failed to read {path}: {exc}", file=sys.stderr)
            continue

        if suffix == ".md" and ("always_on" in text.lower() or "alwaysapply: true" in text.lower() or name_lower in ("agents.md", "gemini.md", "claude.md")):
            size = path.stat().st_size
            if size > max_rule_bytes:
                emit("PLG005", "WARN", rel, 1, f"Standing `always_on` rule file is {size} bytes (limit {max_rule_bytes}); move deep guides to lazy skills.")

        is_config = suffix in (".json", ".jsonc", ".yaml", ".yml", ".toml")
        for idx, line in enumerate(text.splitlines(), start=1):
            stripped = line.lstrip()
            if suffix in (".sh", ".bash", ".ps1", ".yaml", ".yml", ".toml") and stripped.startswith("#"):
                continue
            if is_config and ABS_USER_PATH.search(line):
                emit("PLG002", "ERROR", rel, idx, "Hardcoded machine-local absolute path; use `${CLAUDE_PLUGIN_ROOT}` or relative paths.")
            if is_config and ("mcp" in name_lower or "hook" in name_lower or "plugin" in name_lower):
                if INHERIT_ENV_TRUE.search(line) or SECRET_LITERAL.search(line):
                    emit("PLG004", "ERROR", rel, idx, "Unredacted secret literal or env-var forwarding in plugin MCP/hook config.")
            if CURL_PIPE.search(line):
                emit("PLG008", "ERROR", rel, idx, "Remote `curl`/`wget` pipe-to-shell or `iex (irm ...)` install command is prohibited.")

        if suffix == ".json" and "hook" in name_lower:
            _check_hooks_json(rel, text, emit)
        if suffix == ".json" and "mcp" in name_lower:
            _check_mcp_json(rel, text, max_servers, max_tools, emit)

    return findings


def main() -> int:
    parser = argparse.ArgumentParser(description="Static scanner for cross-provider AI coding agent plugin packages.")
    parser.add_argument("plugin_dir", help="Path to plugin root directory.")
    parser.add_argument("--config", type=Path, default=None, help="Optional JSON policy config file.")
    parser.add_argument("--fail-on", choices=("ERROR", "WARN"), default="ERROR")
    args = parser.parse_args()

    target = Path(args.plugin_dir)
    if not target.is_dir():
        print(f"ERROR: plugin directory not found: {target}", file=sys.stderr)
        return 2

    disabled, max_rule_bytes, max_servers, max_tools = _load_policy(args.config)
    findings = scan_dir(target, disabled, max_rule_bytes, max_servers, max_tools)
    errors = sum(1 for f in findings if f["severity"] == "ERROR")
    warns = sum(1 for f in findings if f["severity"] == "WARN")
    print(json.dumps({"tool": "audit_agentic_plugins", "target": target.as_posix(), "summary": {"total": len(findings), "errors": errors, "warnings": warns}, "findings": findings}, indent=2))
    return 1 if (findings if args.fail_on == "WARN" else errors > 0) else 0


if __name__ == "__main__":
    raise SystemExit(main())
