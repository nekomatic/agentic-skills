# /// script
# requires-python = ">=3.11"
# dependencies = []
# ///
"""Static gate scanner for .NET test determinism and quality (<= .NET 10).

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

RULES: list[tuple[str, str, str, re.Pattern[str], str]] = [
    (
        "TEST001",
        "ERROR",
        "anti-pattern",
        re.compile(r"\.UseInMemoryDatabase\s*\("),
        "EF Core InMemory skips SQL constraints, transactions, and locks; use Testcontainers real DB.",
    ),
    (
        "TEST002",
        "WARN",
        "anti-pattern",
        re.compile(r"\bTask\.Delay\s*\("),
        "Task.Delay in tests causes slow/flaky CI; inject TimeProvider and advance FakeTimeProvider.",
    ),
    (
        "TEST003",
        "WARN",
        "anti-pattern",
        re.compile(r"\bDateTime\.(UtcNow|Now)\b"),
        "Direct clock reads in tests hurt determinism; inject FakeTimeProvider.",
    ),
    (
        "TEST004",
        "WARN",
        "anti-pattern",
        re.compile(r"\bThread\.Sleep\s*\("),
        "Thread.Sleep blocks test threads and flakes under load; replace with FakeTimeProvider or signals.",
    ),
    (
        "TEST005",
        "WARN",
        "anti-pattern",
        re.compile(r"\.Received\s*\("),
        "Mockist interaction assertion (NSubstitute) detected; confirm Chicago vs. London TDD consistency in repo.",
    ),
]

TEST_ATTR = re.compile(r"\[(Fact|Theory|Test|TestMethod)\b")
FLUENT_V8 = re.compile(r"<Package(?:Reference|Version)\b[^>]*Include\s*=\s*\"FluentAssertions\"[^>]*Version\s*=\s*\"([89]|\d{2,})\.", re.IGNORECASE)
TUNIT_SYNC_BLOCK = re.compile(r"\bAssert\.That\s*\([^\n;]*\.(?:Result\b|Wait\s*\()")
VERIFY_CALL = re.compile(r"\bVerifier\.Verify\w*\s*\(")


def scan_dir(target: Path) -> list[dict[str, object]]:
    findings: list[dict[str, object]] = []
    has_coverage_pkg = False
    has_reportgen = False
    for path in sorted(target.rglob("*")):
        rel_path = path.relative_to(target)
        if any(part in SKIP_DIRS for part in rel_path.parts) or not path.is_file():
            continue
        rel = rel_path.as_posix()
        if path.name.endswith(".received.txt") or ".received." in path.name:
            findings.append(
                {
                    "rule": "TEST009",
                    "severity": "WARN",
                    "category": "trade-off",
                    "file": rel,
                    "line": 1,
                    "message": "Committed Verify *.received.* snapshot artifact found; approve or ignore received files.",
                }
            )
            continue
        if path.suffix.lower() in (".csproj", ".props"):
            xml = path.read_text(encoding="utf-8-sig", errors="replace")
            if "coverlet" in xml.lower():
                has_coverage_pkg = True
            if "ReportGenerator" in xml:
                has_reportgen = True
            for match in FLUENT_V8.finditer(xml):
                findings.append(
                    {
                        "rule": "TEST007",
                        "severity": "WARN",
                        "category": "best-practice",
                        "file": rel,
                        "line": xml.count("\n", 0, match.start()) + 1,
                        "message": "FluentAssertions v8+ requires a commercial license in many teams; verify license or adopt AwesomeAssertions (Apache-2.0).",
                    }
                )
            continue
        if path.suffix.lower() != ".cs":
            continue
        try:
            text = path.read_text(encoding="utf-8-sig", errors="replace")
        except OSError as exc:
            print(f"WARN: failed to read {path}: {exc}", file=sys.stderr)
            continue
        is_test = bool(TEST_ATTR.search(text)) or "Tests" in path.stem
        if not is_test:
            continue
        for rule_id, severity, category, pattern, message in RULES:
            for match in pattern.finditer(text):
                findings.append(
                    {
                        "rule": rule_id,
                        "severity": severity,
                        "category": category,
                        "file": rel,
                        "line": text.count("\n", 0, match.start()) + 1,
                        "message": message,
                    }
                )
        for match in TUNIT_SYNC_BLOCK.finditer(text):
            findings.append(
                {
                    "rule": "TEST008",
                    "severity": "WARN",
                    "category": "best-practice",
                    "file": rel,
                    "line": text.count("\n", 0, match.start()) + 1,
                    "message": "Blocking call (.Result/.Wait()) on TUnit Assert.That; use await Assert.That(...).",
                }
            )
        if VERIFY_CALL.search(text) and "Scrub" not in text:
            findings.append(
                {
                    "rule": "TEST009",
                    "severity": "WARN",
                    "category": "trade-off",
                    "file": rel,
                    "line": 1,
                    "message": "Verify snapshot call detected without visible scrubber; scrub dynamic timestamps/GUIDs if needed.",
                }
            )
        if TEST_ATTR.search(text) and not re.search(r"\b(Assert|Should|Verify|Received)\b", text):
            findings.append(
                {
                    "rule": "TEST006",
                    "severity": "WARN",
                    "category": "best-practice",
                    "file": rel,
                    "line": 1,
                    "message": "Test file contains test attributes without obvious Assert/Should/Verify calls.",
                }
            )
    if has_coverage_pkg and not has_reportgen:
        findings.append(
            {
                "rule": "TEST010",
                "severity": "WARN",
                "category": "best-practice",
                "file": ".",
                "line": 1,
                "message": "Coverage package (coverlet) detected without ReportGenerator for CRAP score risk hotspots.",
            }
        )
    return findings


def main() -> int:
    parser = argparse.ArgumentParser(description="Static .NET test determinism & quality gate audit.")
    parser.add_argument("target_dir", help="Path to target .NET test folder or solution.")
    parser.add_argument("--fail-on", choices=("ERROR", "WARN"), default="ERROR")
    args = parser.parse_args()

    target = Path(args.target_dir)
    if not target.exists() or not target.is_dir():
        print(f"ERROR: target directory not found: {target}", file=sys.stderr)
        return 2

    findings = scan_dir(target)
    errors = sum(1 for f in findings if f["severity"] == "ERROR")
    warns = sum(1 for f in findings if f["severity"] == "WARN")
    print(
        json.dumps(
            {
                "tool": "audit_tests",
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
