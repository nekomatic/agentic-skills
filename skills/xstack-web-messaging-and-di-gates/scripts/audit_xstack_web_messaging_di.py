# /// script
# requires-python = ">=3.11"
# dependencies = []
# ///
"""Static gate scanner for cross-stack Web APIs, messaging, and DI frameworks.

Checks XWM001-XWM008:
  XWM001: Celery pickle serializer enabled in accept_content/task_serializer/result_serializer
  XWM002: Unbounded JetStream stream config or Celery config missing soft/hard time limits
  XWM003: Service-locator calls (GetService/GetRequiredService/scope.get<) in domain code
  XWM004: .NET BuildServiceProvider() missing ValidateOnBuild / ValidateScopes
  XWM005: Blocking sync calls inside FastAPI/Quarkus/Axum async handlers
  XWM006: FastAPI() missing lifespan= or multi-yield Depends dependency
  XWM007: Celery task_acks_late=True missing max_retries / task_reject_on_worker_lost
  XWM008: Unclosed manual DI scope or Scrutor Scan() under PublishAot=true

Read-only: never runs brokers, HTTP servers, or DI containers.
Exit codes: 0 = pass, 1 = findings reported, 2 = usage/input error.
"""
from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

SKIP_DIRS = {".git", "bin", "obj", "build", "target", "node_modules", ".temp", "__pycache__", ".venv", "venv"}
SOURCE_SUFFIXES = {".py", ".rs", ".fs", ".cs", ".java", ".kt", ".yml", ".yaml", ".toml", ".json", ".csproj", ".fsproj", ".props"}

CELERY_PICKLE = re.compile(r"""["']?(?:accept_content|task_serializer|result_serializer)["']?\s*[:=]\s*[^\n]*["']pickle["']""", re.IGNORECASE)
CELERY_CFG = re.compile(r"\b(?:CELERY_CONFIG|celery_app\.conf|task_acks_late)\b")
CELERY_TIMEOUT = re.compile(r"\btask_(?:soft_)?time_limit\b")
JS_STREAM_CFG = re.compile(r"\bstream::Config\s*\{")
JS_LIMITS = re.compile(r"\b(?:max_bytes|max_age|max_messages)\b")
SERVICE_LOCATOR = re.compile(r"\b(?:GetRequiredService|GetService)\s*<|\bscope\.get\s*<")
BUILD_SP = re.compile(r"\.BuildServiceProvider\s*\(")
VALIDATE_ON_BUILD = re.compile(r"\bValidateOnBuild\s*=\s*true\b")
VALIDATE_SCOPES = re.compile(r"\bValidateScopes\s*=\s*true\b")
SYNC_BLOCK = re.compile(r"\b(?:time\.sleep|Thread\.sleep)\s*\(|\brequests\.(?:get|post|put|delete)\s*\(")
FASTAPI_INIT = re.compile(r"\bFastAPI\s*\(")
MULTI_YIELD_DEF = re.compile(r"\basync\s+def\s+(\w+)\s*\([^)]*\)[^{:]*:((?:\n[ \t]+[^\n]*)+)")
ACKS_LATE = re.compile(r"""["']?task_acks_late["']?\s*[:=]\s*True\b""")
RETRY_OR_REJECT = re.compile(r"\b(?:max_retries|task_reject_on_worker_lost)\b")
MANUAL_SCOPE = re.compile(r"\b(?:BeginLifetimeScope|CreateScope|createScope)\s*\(")
SCOPE_CLOSE = re.compile(r"\b(?:await\s+using|using\s+var|using\s*\(|\.close\s*\()")
SCRUTOR_SCAN = re.compile(r"\.Scan\s*\(\s*scan\s*=>")


def _line_no(text: str, pos: int) -> int:
    return text.count("\n", 0, pos) + 1


def _load_disabled(config_path: Path | None) -> set[str]:
    if config_path is None:
        return set()
    if not config_path.is_file():
        print(f"ERROR: config file not found: {config_path}", file=sys.stderr)
        raise SystemExit(2)
    try:
        data = json.loads(config_path.read_text(encoding="utf-8-sig"))
    except (OSError, json.JSONDecodeError) as exc:
        print(f"ERROR: failed to parse config {config_path}: {exc}", file=sys.stderr)
        raise SystemExit(2) from exc
    if not isinstance(data, dict):
        return set()
    return {str(r) for r in data.get("disabledRules", [])}


def scan_dir(target: Path, disabled: set[str]) -> list[dict[str, object]]:
    findings: list[dict[str, object]] = []

    def emit(rule: str, severity: str, rel: str, line: int, message: str) -> None:
        if rule not in disabled:
            findings.append({"rule": rule, "severity": severity, "file": rel, "line": line, "message": message})

    # Detect PublishAot across project files
    has_aot = False
    for p in target.rglob("*"):
        if any(part in SKIP_DIRS for part in p.relative_to(target).parts) or not p.is_file():
            continue
        if p.suffix.lower() in (".csproj", ".fsproj", ".props"):
            try:
                if re.search(r"<PublishAot>\s*true\s*</PublishAot>", p.read_text(encoding="utf-8-sig", errors="replace"), re.IGNORECASE):
                    has_aot = True
            except OSError:
                pass

    for path in sorted(target.rglob("*")):
        rel_path = path.relative_to(target)
        if any(part in SKIP_DIRS for part in rel_path.parts) or not path.is_file():
            continue
        suffix = path.suffix.lower()
        if suffix not in SOURCE_SUFFIXES or suffix in (".csproj", ".fsproj", ".props"):
            continue
        try:
            text = path.read_text(encoding="utf-8-sig", errors="replace")
        except OSError as exc:
            print(f"WARN: failed to read {path}: {exc}", file=sys.stderr)
            continue

        rel = rel_path.as_posix()
        lines = text.splitlines()
        rel_low = rel.lower()
        is_adapter = any(k in rel_low for k in ("adapter", "composition", "program", "startup", "di_setup"))
        is_web_async = any(k in text for k in ("FastAPI", "@app.", "Router<", "quarkus", "@Path", "axum"))

        for idx, line in enumerate(lines, start=1):
            stripped = line.lstrip()
            if stripped.startswith(("//", "#")):
                continue
            if CELERY_PICKLE.search(line):
                emit("XWM001", "ERROR", rel, idx, "Celery enables `pickle` serializer (RCE risk); enforce JSON-only `accept_content`.")
            if SERVICE_LOCATOR.search(line) and not is_adapter and any(k in rel_low for k in ("service", "domain", "handler")):
                emit("XWM003", "ERROR", rel, idx, "Service-locator call inside domain/service code hides dependencies; use constructor injection.")
            if is_web_async and SYNC_BLOCK.search(line):
                emit("XWM005", "ERROR", rel, idx, "Blocking synchronous call inside async web handler stalls event loop; use async I/O or worker offload.")
            if ACKS_LATE.search(line) and not RETRY_OR_REJECT.search(text):
                emit("XWM007", "WARN", rel, idx, "`task_acks_late=True` lacks `max_retries` or `task_reject_on_worker_lost`.")
            if SCRUTOR_SCAN.search(line) and has_aot:
                emit("XWM008", "WARN", rel, idx, "`Scrutor` reflection `Scan()` breaks Native AOT trimming (`PublishAot=true`).")

        if CELERY_CFG.search(text) and not CELERY_TIMEOUT.search(text):
            emit("XWM002", "ERROR", rel, _line_no(text, CELERY_CFG.search(text).start()), "Celery configuration lacks `task_soft_time_limit`/`task_time_limit`; hung tasks can wedge workers.")

        for m in JS_STREAM_CFG.finditer(text):
            window = text[m.start() : m.start() + 500]
            if not JS_LIMITS.search(window):
                emit("XWM002", "ERROR", rel, _line_no(text, m.start()), "JetStream `stream::Config` lacks bounded `max_bytes`/`max_age`/`max_messages`.")

        for m in BUILD_SP.finditer(text):
            window = text[m.start() : m.start() + 300]
            if not (VALIDATE_ON_BUILD.search(window) and VALIDATE_SCOPES.search(window)):
                emit("XWM004", "ERROR", rel, _line_no(text, m.start()), "`BuildServiceProvider()` omits `ValidateOnBuild = true` and `ValidateScopes = true`.")

        for m in FASTAPI_INIT.finditer(text):
            window = text[m.start() : m.start() + 200]
            if "lifespan" not in window:
                emit("XWM006", "WARN", rel, _line_no(text, m.start()), "`FastAPI()` omits typed `lifespan=` async context manager for graceful pool drain.")

        if suffix == ".py":
            for m in MULTI_YIELD_DEF.finditer(text):
                body = m.group(2)
                if len(re.findall(r"\byield\b", body)) > 1:
                    emit("XWM006", "WARN", rel, _line_no(text, m.start()), f"Dependency generator `{m.group(1)}` has multiple `yield` statements; use a single `yield`.")

        for m in MANUAL_SCOPE.finditer(text):
            line_start = text.rfind("\n", 0, m.start()) + 1
            window = text[line_start : m.start() + 250]
            if not SCOPE_CLOSE.search(window):
                emit("XWM008", "WARN", rel, _line_no(text, m.start()), "Manual DI scope lacks deterministic `await using`/`using`/`close()` teardown.")

    return findings


def main() -> int:
    parser = argparse.ArgumentParser(description="Static scanner for cross-stack Web APIs, messaging, and DI gates.")
    parser.add_argument("target_dir", help="Path to target repository or source directory.")
    parser.add_argument("--config", type=Path, default=None, help="Optional JSON policy config file.")
    parser.add_argument("--fail-on", choices=("ERROR", "WARN"), default="ERROR")
    args = parser.parse_args()

    target = Path(args.target_dir)
    if not target.is_dir():
        print(f"ERROR: target directory not found: {target}", file=sys.stderr)
        return 2

    disabled = _load_disabled(args.config)
    findings = scan_dir(target, disabled)
    errors = sum(1 for f in findings if f["severity"] == "ERROR")
    warns = sum(1 for f in findings if f["severity"] == "WARN")
    print(json.dumps({"tool": "audit_xstack_web_messaging_di", "target": target.as_posix(), "summary": {"total": len(findings), "errors": errors, "warnings": warns}, "findings": findings}, indent=2))
    return 1 if (findings if args.fail_on == "WARN" else errors > 0) else 0


if __name__ == "__main__":
    raise SystemExit(main())
