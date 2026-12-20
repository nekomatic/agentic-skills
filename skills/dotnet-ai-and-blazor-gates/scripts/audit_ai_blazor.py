# /// script
# requires-python = ">=3.11"
# dependencies = []
# ///
"""Static gate scanner for .NET AI, MCP C# SDK & Blazor Web Apps (<= .NET 10).

Checks AIB001-AIB008:
  AIB001: EnableSensitiveData = true PII telemetry leak
  AIB002: Wildcard AddSource("*") / AddMeter("*")
  AIB003: new HttpClient( in MCP tool / Blazor component
  AIB004: (MarkupString) unescaped HTML XSS vector
  AIB005: Model!. / null! in .razor / .cs
  AIB006: Plaintext http:// JWT/MCP audience string
  AIB007: Console.Write* corrupting MCP stdio JSON-RPC stdout
  AIB008: Broad catch (Exception) in DisposeAsync instead of JSDisconnectedException

Read-only: never calls LLMs, starts MCP servers, or runs Blazor hosts.
Exit codes: 0 = pass, 1 = findings reported, 2 = usage/input error.
"""
from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

SKIP_DIRS = {".git", "bin", "obj", "node_modules", ".temp", ".vs"}

SENSITIVE_DATA = re.compile(r"\bEnableSensitiveData\s*=\s*true\b")
WILDCARD_OTEL = re.compile(r"\bAdd(?:Source|Meter)\s*\(\s*\"\*\"\s*\)")
NEW_HTTPCLIENT = re.compile(r"\bnew\s+HttpClient\s*\(")
MARKUP_STRING = re.compile(r"\(\s*MarkupString\s*\)|\bnew\s+MarkupString\s*\(")
RAZOR_NULL_FORGIVING = re.compile(r"\b(?:Model|\w+)!\.|\bnull!")
HTTP_AUDIENCE = re.compile(r"(?:Valid)?Audience(?:s)?\s*[:=]\s*(?:new\s*\[[^\]]*\]\s*)?\"http://[^\"]+\"", re.IGNORECASE)
CONSOLE_WRITE = re.compile(r"\bConsole\.Write(?:Line)?\s*\(")
DISPOSE_ASYNC_CATCH = re.compile(r"DisposeAsync\s*\([^)]*\)[\s\S]{0,600}\bcatch\s*\(\s*Exception\b")


def _line_no(text: str, index: int) -> int:
    return text.count("\n", 0, index) + 1


def _load_disabled(config_path: Path | None) -> set[str]:
    if config_path is None:
        return set()
    if not config_path.exists() or not config_path.is_file():
        print(f"ERROR: config file not found: {config_path}", file=sys.stderr)
        raise SystemExit(2)
    try:
        data = json.loads(config_path.read_text(encoding="utf-8-sig"))
    except (OSError, json.JSONDecodeError) as exc:
        print(f"ERROR: failed to parse config {config_path}: {exc}", file=sys.stderr)
        raise SystemExit(2) from exc
    return {str(r) for r in data.get("disabledRules", [])} if isinstance(data, dict) else set()


def scan_dir(target: Path, disabled: set[str]) -> list[dict[str, object]]:
    findings: list[dict[str, object]] = []

    def emit(rule: str, severity: str, rel: str, line: int, message: str) -> None:
        if rule not in disabled:
            findings.append({"rule": rule, "severity": severity, "file": rel, "line": line, "message": message})

    for path in sorted(target.rglob("*")):
        rel_path = path.relative_to(target)
        if any(part in SKIP_DIRS for part in rel_path.parts) or not path.is_file():
            continue
        if path.suffix.lower() not in (".cs", ".razor"):
            continue
        rel = rel_path.as_posix()
        try:
            text = path.read_text(encoding="utf-8-sig", errors="replace")
        except OSError as exc:
            print(f"WARN: failed to read {path}: {exc}", file=sys.stderr)
            continue

        for m in SENSITIVE_DATA.finditer(text):
            emit("AIB001", "ERROR", rel, _line_no(text, m.start()), "EnableSensitiveData=true logs raw prompts/PII to telemetry sinks.")

        for m in WILDCARD_OTEL.finditer(text):
            emit("AIB002", "WARN", rel, _line_no(text, m.start()), "Wildcard AddSource(\"*\")/AddMeter(\"*\") explodes OTel cardinality/cost.")

        is_mcp_or_blazor = path.suffix.lower() == ".razor" or any(k in text for k in ("McpServerTool", "WithStdioServerTransport", "IChatClient", "JSRuntime", "ComponentBase"))
        if is_mcp_or_blazor:
            for m in NEW_HTTPCLIENT.finditer(text):
                emit("AIB003", "ERROR", rel, _line_no(text, m.start()), "new HttpClient() in MCP/Blazor causes socket exhaustion; inject IHttpClientFactory.")

        for m in MARKUP_STRING.finditer(text):
            emit("AIB004", "ERROR", rel, _line_no(text, m.start()), "MarkupString bypasses Razor encoding (XSS risk); sanitize strictly or render plain text.")

        for m in RAZOR_NULL_FORGIVING.finditer(text):
            emit("AIB005", "WARN", rel, _line_no(text, m.start()), "Null-forgiving operator (Model!./null!) hides uninitialized state; guard explicitly.")

        for m in HTTP_AUDIENCE.finditer(text):
            emit("AIB006", "ERROR", rel, _line_no(text, m.start()), "Plaintext http:// audience URI weakens JWT/MCP resource validation; require https://.")

        is_mcp_stdio = "WithStdioServerTransport" in text or "StdioServerTransport" in text or ("stdio" in path.stem.lower() and "mcp" in path.stem.lower())
        if is_mcp_stdio:
            for m in CONSOLE_WRITE.finditer(text):
                emit("AIB007", "ERROR", rel, _line_no(text, m.start()), "Console.Write* corrupts MCP stdio JSON-RPC stdout framing; log to stderr/ILogger.")

        for m in DISPOSE_ASYNC_CATCH.finditer(text):
            snippet = m.group(0)
            if "JSDisconnectedException" not in snippet:
                emit("AIB008", "WARN", rel, _line_no(text, m.start()), "Broad catch(Exception) in DisposeAsync; catch JSDisconnectedException specifically.")

    return findings


def main() -> int:
    parser = argparse.ArgumentParser(description="Static .NET AI, MCP SDK & Blazor Web gate scanner.")
    parser.add_argument("target_dir", help="Path to target .NET project or solution root.")
    parser.add_argument("--config", type=Path, default=None, help="Optional JSON policy config file.")
    parser.add_argument("--fail-on", choices=("ERROR", "WARN"), default="ERROR")
    args = parser.parse_args()

    target = Path(args.target_dir)
    if not target.exists() or not target.is_dir():
        print(f"ERROR: target directory not found: {target}", file=sys.stderr)
        return 2

    disabled = _load_disabled(args.config)
    findings = scan_dir(target, disabled)
    errors = sum(1 for f in findings if f["severity"] == "ERROR")
    warns = sum(1 for f in findings if f["severity"] == "WARN")
    print(json.dumps({"tool": "audit_ai_blazor", "target": target.as_posix(), "summary": {"total": len(findings), "errors": errors, "warnings": warns}, "findings": findings}, indent=2))
    return 1 if (findings if args.fail_on == "WARN" else errors > 0) else 0


if __name__ == "__main__":
    raise SystemExit(main())
