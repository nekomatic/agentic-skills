# /// script
# requires-python = ">=3.11"
# dependencies = []
# ///
"""Static gate scanner for .NET P/Invoke, concurrency, globalization & IDisposable (<= .NET 10).

Checks SYS001-SYS008:
  SYS001: [DllImport] without LibraryImport migration
  SYS002: Missing [DefaultDllImportSearchPaths] on native import
  SYS003: Unbounded new string(sbyte*) / PtrToStringAnsi
  SYS004: new TaskCompletionSource without RunContinuationsAsynchronously
  SYS005: Random.Shared near token/secret/nonce/key identifiers
  SYS006: .ToLower() / .ToUpper() without explicit culture/ordinal
  SYS007: null! / !. null-forgiving abuse
  SYS008: Unsealed IDisposable class lacking Dispose implementation

Read-only: never compiles or executes native libraries or target binaries.
Exit codes: 0 = pass, 1 = findings reported, 2 = usage/input error.
"""
from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

SKIP_DIRS = {".git", "bin", "obj", "node_modules", ".temp", ".vs"}

DLL_IMPORT = re.compile(r"\[\s*DllImport\s*\(")
ANY_NATIVE_IMPORT = re.compile(r"\[\s*(?:DllImport|LibraryImport)\s*\(")
UNBOUNDED_SBYTE_STR = re.compile(r"\bnew\s+string\s*\(\s*\([^)]*sbyte\s*\*\)|\bMarshal\.PtrToStringAnsi\s*\(\s*[^,)]+\)")
TCS_CTOR = re.compile(r"\bnew\s+TaskCompletionSource(?:<[^>]+>)?\s*\([^;\n]*\)")
RANDOM_SHARED = re.compile(r"\bRandom\.Shared\b")
SECRET_NEAR = re.compile(r"\b(token|secret|nonce|password|apikey|api_key|key|otp|pin)\b", re.IGNORECASE)
CULTURE_BLIND = re.compile(r"\.(?:ToLower|ToUpper)\s*\(\s*\)")
NULL_FORGIVING = re.compile(r"\bnull!|\b[A-Za-z_]\w*!\.")
UNSEALED_DISPOSABLE = re.compile(r"\b(?:public|internal|private)?\s*class\s+(\w+)[^{;]*:\s*[^{;]*\bIDisposable\b")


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

    for path in sorted(target.rglob("*.cs")):
        rel_path = path.relative_to(target)
        if any(part in SKIP_DIRS for part in rel_path.parts) or not path.is_file():
            continue
        rel = rel_path.as_posix()
        try:
            text = path.read_text(encoding="utf-8-sig", errors="replace")
        except OSError as exc:
            print(f"WARN: failed to read {path}: {exc}", file=sys.stderr)
            continue

        for m in DLL_IMPORT.finditer(text):
            emit("SYS001", "WARN", rel, _line_no(text, m.start()), "[DllImport] detected; migrate to source-generated [LibraryImport] for Native AOT.")

        if ANY_NATIVE_IMPORT.search(text) and "DefaultDllImportSearchPaths" not in text:
            m = ANY_NATIVE_IMPORT.search(text)
            assert m is not None
            emit("SYS002", "ERROR", rel, _line_no(text, m.start()), "Native import lacks [DefaultDllImportSearchPaths] (DLL planting risk).")

        for m in UNBOUNDED_SBYTE_STR.finditer(text):
            emit("SYS003", "ERROR", rel, _line_no(text, m.start()), "Unbounded native string conversion risks buffer over-read; use bounded span/Utf8StringMarshaller.")

        for m in TCS_CTOR.finditer(text):
            if "RunContinuationsAsynchronously" not in m.group(0):
                emit("SYS004", "WARN", rel, _line_no(text, m.start()), "TaskCompletionSource constructed without RunContinuationsAsynchronously.")

        for m in RANDOM_SHARED.finditer(text):
            lo = max(0, m.start() - 120)
            hi = min(len(text), m.end() + 120)
            if SECRET_NEAR.search(text[lo:hi]):
                emit("SYS005", "ERROR", rel, _line_no(text, m.start()), "Random.Shared used near token/secret/key context; use RandomNumberGenerator.")

        for m in CULTURE_BLIND.finditer(text):
            emit("SYS006", "WARN", rel, _line_no(text, m.start()), "Culture-blind ToLower()/ToUpper(); prefer ToLowerInvariant()/StringComparison.Ordinal.")

        for m in NULL_FORGIVING.finditer(text):
            emit("SYS007", "WARN", rel, _line_no(text, m.start()), "Null-forgiving operator (null!/!.) masks nullable defects.")

        for m in UNSEALED_DISPOSABLE.finditer(text):
            prefix = text[max(0, m.start() - 12):m.start() + 30]
            if "sealed " in prefix or "abstract " in prefix:
                continue
            if "void Dispose(" not in text and "Dispose(bool" not in text:
                emit("SYS008", "WARN", rel, _line_no(text, m.start()), f"Unsealed IDisposable class `{m.group(1)}` lacks visible Dispose() / Dispose(bool) method.")

    return findings


def main() -> int:
    parser = argparse.ArgumentParser(description="Static .NET systems interop/concurrency/BCL gate scanner.")
    parser.add_argument("target_dir", help="Path to target .NET source folder.")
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
    print(json.dumps({"tool": "audit_interop_bcl", "target": target.as_posix(), "summary": {"total": len(findings), "errors": errors, "warnings": warns}, "findings": findings}, indent=2))
    return 1 if (findings if args.fail_on == "WARN" else errors > 0) else 0


if __name__ == "__main__":
    raise SystemExit(main())
