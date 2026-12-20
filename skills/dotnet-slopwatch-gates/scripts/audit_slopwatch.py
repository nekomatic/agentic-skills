# /// script
# requires-python = ">=3.11"
# dependencies = []
# ///
"""Static C# anti-reward-hacking (slopwatch) gate scanner (<= .NET 10).

Scans .cs, .csproj, and Directory.Build.props for SW001-SW007 shortcuts:
  SW001: Disabled tests (Skip = / [Ignore])
  SW002: #pragma warning disable
  SW003: Empty catch blocks
  SW004: Global <NoWarn>
  SW005: Task.Delay / Thread.Sleep inside *Test*.cs
  SW006: Inline PackageReference Version="..." when Directory.Packages.props exists
  SW007: Null-forgiving operator abuse (null! / !.)

Read-only: never compiles or executes target repository code.
Exit codes: 0 = pass, 1 = findings reported, 2 = usage/input error.
"""
from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

SKIP_DIRS = {".git", "bin", "obj", "node_modules", ".temp", ".vs"}

SW001_SKIP = re.compile(r"\[(?:Fact|Theory|Test|TestMethod|TestCase)\s*\([^)]*\bSkip\s*=", re.DOTALL)
SW001_IGNORE = re.compile(r"\[\s*Ignore\b")
SW002_PRAGMA = re.compile(r"^\s*#\s*pragma\s+warning\s+disable\b[^\n]*", re.MULTILINE)
SW003_EMPTY_CATCH = re.compile(r"\bcatch\b(?:\s*\([^)]*\))?(?:\s+when\s*\([^)]*\))?\s*\{\s*(?://[^\n]*\s*)*\}", re.DOTALL)
SW004_NOWARN = re.compile(r"<NoWarn\b[^>]*>(.*?)</NoWarn>", re.DOTALL | re.IGNORECASE)
SW005_SLEEP = re.compile(r"\b(?:Task\.Delay|Thread\.Sleep)\s*\(")
SW006_INLINE_VER = re.compile(
    r"<PackageReference\b[^>]*\bVersion\s*=\s*\"[^\"]+\"[^>]*>",
    re.DOTALL | re.IGNORECASE,
)
SW007_NULL_FORGIVING = re.compile(r"\bnull!|\b[A-Za-z_]\w*!\.")


def _line_no(text: str, index: int) -> int:
    return text.count("\n", 0, index) + 1


def _load_baseline(path: Path | None) -> set[tuple[str, str]]:
    if path is None:
        return set()
    if not path.exists() or not path.is_file():
        print(f"ERROR: baseline file not found: {path}", file=sys.stderr)
        raise SystemExit(2)
    try:
        data = json.loads(path.read_text(encoding="utf-8-sig"))
    except (OSError, json.JSONDecodeError) as exc:
        print(f"ERROR: failed to parse baseline {path}: {exc}", file=sys.stderr)
        raise SystemExit(2) from exc
    entries = data.get("allow", []) if isinstance(data, dict) else []
    allowed: set[tuple[str, str]] = set()
    for item in entries:
        if isinstance(item, dict) and "rule" in item and "file" in item:
            allowed.add((str(item["rule"]), str(item["file"]).replace("\\", "/")))
    return allowed


def scan_dir(target: Path, allowed: set[tuple[str, str]]) -> list[dict[str, object]]:
    findings: list[dict[str, object]] = []
    has_cpm = (target / "Directory.Packages.props").exists()

    def record(rule: str, severity: str, rel: str, line: int, message: str) -> None:
        if (rule, rel) in allowed:
            return
        findings.append(
            {
                "rule": rule,
                "severity": severity,
                "file": rel,
                "line": line,
                "message": message,
            }
        )

    for path in sorted(target.rglob("*")):
        rel_path = path.relative_to(target)
        if any(part in SKIP_DIRS for part in rel_path.parts) or not path.is_file():
            continue
        rel = rel_path.as_posix()
        suffix = path.suffix.lower()

        if suffix == ".cs":
            try:
                text = path.read_text(encoding="utf-8-sig", errors="replace")
            except OSError as exc:
                print(f"WARN: failed to read {path}: {exc}", file=sys.stderr)
                continue

            for m in SW001_SKIP.finditer(text):
                record("SW001", "ERROR", rel, _line_no(text, m.start()), "Disabled test attribute (Skip =) hides failing regressions.")
            for m in SW001_IGNORE.finditer(text):
                record("SW001", "ERROR", rel, _line_no(text, m.start()), "Disabled test attribute ([Ignore]) hides failing regressions.")
            for m in SW002_PRAGMA.finditer(text):
                record("SW002", "WARN", rel, _line_no(text, m.start()), "Suppression pragma disables compiler/analyzer warning; verify tight restore and rationale.")
            for m in SW003_EMPTY_CATCH.finditer(text):
                record("SW003", "ERROR", rel, _line_no(text, m.start()), "Empty catch block silently swallows exceptions.")
            for m in SW007_NULL_FORGIVING.finditer(text):
                record("SW007", "WARN", rel, _line_no(text, m.start()), "Null-forgiving operator (null!/!.) masks nullable defects; prefer required init, Option/Result/ErrorOr, or explicit guards.")
            if "test" in path.stem.lower():
                for m in SW005_SLEEP.finditer(text):
                    record("SW005", "WARN", rel, _line_no(text, m.start()), "Task.Delay/Thread.Sleep inside *Test*.cs risks slow, flaky tests; prefer FakeTimeProvider or signals.")

        elif suffix == ".csproj" or path.name.lower() == "directory.build.props":
            try:
                xml = path.read_text(encoding="utf-8-sig", errors="replace")
            except OSError as exc:
                print(f"WARN: failed to read {path}: {exc}", file=sys.stderr)
                continue

            for m in SW004_NOWARN.finditer(xml):
                val = m.group(1).strip()
                if val and val != "$(NoWarn)":
                    record("SW004", "ERROR", rel, _line_no(xml, m.start()), f"Global <NoWarn> suppresses diagnostics ({val}); fix root cause or scope narrowly.")
            if has_cpm and suffix == ".csproj":
                for m in SW006_INLINE_VER.finditer(xml):
                    if "VersionOverride" in m.group(0):
                        continue
                    record("SW006", "WARN", rel, _line_no(xml, m.start()), "Inline PackageReference Version bypasses Directory.Packages.props (CPM).")

    return findings


def main() -> int:
    parser = argparse.ArgumentParser(description="Static .NET slopwatch anti-reward-hacking gate scanner.")
    parser.add_argument("target_dir", help="Path to target .NET repository or project folder.")
    parser.add_argument("--baseline", type=Path, default=None, help="Optional JSON baseline allowlist.")
    parser.add_argument("--fail-on", choices=("ERROR", "WARN"), default="ERROR")
    args = parser.parse_args()

    target = Path(args.target_dir)
    if not target.exists() or not target.is_dir():
        print(f"ERROR: target directory not found: {target}", file=sys.stderr)
        return 2

    allowed = _load_baseline(args.baseline)
    findings = scan_dir(target, allowed)
    errors = sum(1 for f in findings if f["severity"] == "ERROR")
    warns = sum(1 for f in findings if f["severity"] == "WARN")
    print(
        json.dumps(
            {
                "tool": "audit_slopwatch",
                "target": target.as_posix(),
                "summary": {"total": len(findings), "errors": errors, "warnings": warns},
                "findings": findings,
            },
            indent=2,
        )
    )
    return 1 if (findings if args.fail_on == "WARN" else errors > 0) else 0


if __name__ == "__main__":
    raise SystemExit(main())
