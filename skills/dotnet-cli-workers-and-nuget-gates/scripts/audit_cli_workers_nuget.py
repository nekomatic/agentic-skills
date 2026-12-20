# /// script
# requires-python = ">=3.11"
# dependencies = []
# ///
"""Static gate scanner for .NET CLIs, workers, schedulers & NuGet packaging (<= .NET 10).

Checks CWN001-CWN008:
  CWN001: EnvironmentVariablesDirective secret/env-override risk
  CWN002: Raw AnsiConsole.Markup($"...") / MarkupLine($"...") injection
  CWN003: [PersistJobDataAfterExecution] without [DisallowConcurrentExecution]
  CWN004: <LangVersion>preview</LangVersion> in library .csproj
  CWN005: Packable library missing IsTrimmable or EnablePackageValidation
  CWN006: Console.SetOut( / Console.SetError( global mutation
  CWN007: Hangfire (LGPL-3.0/Pro) or TickerQ (commercial 5.x+) license notice
  CWN008: Gratuitous public *Helper/*Worker/*Job/*Command class

Read-only: never compiles, packs, or executes target repository code.
Exit codes: 0 = pass, 1 = findings reported, 2 = usage/input error.
"""
from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

SKIP_DIRS = {".git", "bin", "obj", "node_modules", ".temp", ".vs"}

ENV_DIRECTIVE = re.compile(r"\bEnvironmentVariablesDirective\b")
RAW_MARKUP = re.compile(r"\bAnsiConsole\.(?:Markup|MarkupLine)\s*\(\s*\$\"")
PERSIST_JOB = re.compile(r"\[\s*PersistJobDataAfterExecution\b")
DISALLOW_CONC = re.compile(r"\[\s*DisallowConcurrentExecution\b")
PREVIEW_LANG = re.compile(r"<LangVersion>\s*preview\s*</LangVersion>", re.IGNORECASE)
CONSOLE_SETOUT = re.compile(r"\bConsole\.(?:SetOut|SetError)\s*\(")
LICENSE_PKGS = re.compile(r"<Package(?:Reference|Version)\b[^>]*Include\s*=\s*\"(Hangfire|TickerQ)[^\"]*\"", re.IGNORECASE)
PUBLIC_APP_TYPE = re.compile(r"\bpublic\s+(?:sealed\s+|partial\s+)*class\s+(\w*(?:Helper|Worker|Job|Command))\b")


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
        rel = rel_path.as_posix()
        suffix = path.suffix.lower()

        if suffix in (".csproj", ".props"):
            xml = path.read_text(encoding="utf-8-sig", errors="replace")
            for m in PREVIEW_LANG.finditer(xml):
                emit("CWN004", "ERROR", rel, _line_no(xml, m.start()), "LangVersion=preview should not ship in production/NuGet library projects.")
            if suffix == ".csproj" and ("<PackageId>" in xml or "<GeneratePackageOnBuild>true</GeneratePackageOnBuild>" in xml):
                if "IsTrimmable" not in xml or "EnablePackageValidation" not in xml:
                    emit("CWN005", "WARN", rel, 1, "Packable library missing <IsTrimmable>true</IsTrimmable> or <EnablePackageValidation>true</EnablePackageValidation>.")
            for m in LICENSE_PKGS.finditer(xml):
                emit("CWN007", "WARN", rel, _line_no(xml, m.start()), f"{m.group(1)} package carries LGPL-3.0/commercial licensing terms; verify legal approval or consider Quartz.NET (Apache-2.0).")
            continue

        if suffix != ".cs":
            continue

        try:
            text = path.read_text(encoding="utf-8-sig", errors="replace")
        except OSError as exc:
            print(f"WARN: failed to read {path}: {exc}", file=sys.stderr)
            continue

        for m in ENV_DIRECTIVE.finditer(text):
            emit("CWN001", "ERROR", rel, _line_no(text, m.start()), "EnvironmentVariablesDirective allows [env:key=value] overrides; avoid on untrusted CLIs/secrets.")

        for m in RAW_MARKUP.finditer(text):
            emit("CWN002", "ERROR", rel, _line_no(text, m.start()), "Raw interpolated AnsiConsole.Markup risks bracket injection; use MarkupInterpolated/MarkupLineInterpolated.")

        if PERSIST_JOB.search(text) and not DISALLOW_CONC.search(text):
            m = PERSIST_JOB.search(text)
            assert m is not None
            emit("CWN003", "ERROR", rel, _line_no(text, m.start()), "[PersistJobDataAfterExecution] without [DisallowConcurrentExecution] causes JobDataMap race conditions.")

        for m in CONSOLE_SETOUT.finditer(text):
            emit("CWN006", "WARN", rel, _line_no(text, m.start()), "Global Console.SetOut/SetError breaks parallel tests; inject TextWriter/TestConsole.")

        for m in PUBLIC_APP_TYPE.finditer(text):
            emit("CWN008", "WARN", rel, _line_no(text, m.start()), f"Concrete type `{m.group(1)}` should default to `internal sealed` unless part of a public SDK contract.")

    return findings


def main() -> int:
    parser = argparse.ArgumentParser(description="Static .NET CLI/worker/scheduler/NuGet gate scanner.")
    parser.add_argument("target_dir", help="Path to target .NET repository or project root.")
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
    print(json.dumps({"tool": "audit_cli_workers_nuget", "target": target.as_posix(), "summary": {"total": len(findings), "errors": errors, "warnings": warns}, "findings": findings}, indent=2))
    return 1 if (findings if args.fail_on == "WARN" else errors > 0) else 0


if __name__ == "__main__":
    raise SystemExit(main())
