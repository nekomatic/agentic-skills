# /// script
# requires-python = ">=3.11"
# dependencies = []
# ///
"""Static gate scanner for EF Core, Dapper, file uploads, and serialization (<= .NET 10).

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
        "DATA001",
        "ERROR",
        "sqli-raw-sql",
        re.compile(r"\b(FromSqlRaw|ExecuteSqlRaw|ExecuteSqlRawAsync)\s*\(\s*\$\""),
        "SQL injection risk: interpolated string passed to *SqlRaw; use FromSql()/ExecuteSql() parameterized APIs.",
    ),
    (
        "DATA002",
        "ERROR",
        "deserialization-rce",
        re.compile(r"TypeNameHandling\s*=\s*TypeNameHandling\.(All|Auto|Objects|Arrays)"),
        "Newtonsoft TypeNameHandling allows arbitrary type instantiation (RCE); migrate to System.Text.Json.",
    ),
    (
        "DATA003",
        "WARN",
        "path-traversal",
        re.compile(r"Path\.Combine\s*\([^)]*\.FileName\b"),
        "Path traversal risk: never pass untrusted IFormFile.FileName directly to Path.Combine().",
    ),
    (
        "DATA004",
        "WARN",
        "inmemory-test-db",
        re.compile(r"\.UseInMemoryDatabase\s*\("),
        "EF Core InMemory skips SQL constraints, transactions, and locks; avoid outside trivial unit mocks.",
    ),
    (
        "DATA005",
        "WARN",
        "unbounded-in-clause",
        re.compile(r"\.Where\s*\([^)]*ids\.Contains\s*\("),
        "Verify collection passed to Contains() is bounded to avoid oversized SQL IN clauses / DoS.",
    ),
    (
        "DATA006",
        "WARN",
        "legacy-json-serializer",
        re.compile(r"JsonConvert\.DeserializeObject\s*<"),
        "Legacy Newtonsoft JsonConvert call detected; prefer System.Text.Json (with JsonSerializerContext for AOT).",
    ),
]


def scan_dir(target: Path) -> list[dict[str, object]]:
    findings: list[dict[str, object]] = []
    mutable_dto = re.compile(
        r"\b(?:class|record)\s+\w*(?:Dto|Request|Response|Command|Query)\b[\s\S]{0,500}\{\s*get;\s*set;\s*\}"
    )
    for path in sorted(target.rglob("*.cs")):
        rel_path = path.relative_to(target)
        if any(part in SKIP_DIRS for part in rel_path.parts) or not path.is_file():
            continue
        try:
            text = path.read_text(encoding="utf-8-sig", errors="replace")
        except OSError as exc:
            print(f"WARN: failed to read {path}: {exc}", file=sys.stderr)
            continue
        rel = rel_path.as_posix()
        for match in mutable_dto.finditer(text):
            findings.append(
                {
                    "rule": "DATA008",
                    "severity": "WARN",
                    "stage3_ref": "mutable-dto",
                    "file": rel,
                    "line": text.count("\n", 0, match.start()) + 1,
                    "message": "Mutable { get; set; } on DTO/Request/Response/Command/Query; prefer immutable sealed record with init/required init.",
                }
            )
        for rule_id, severity, stage3_ref, pattern, message in RULES:
            for match in pattern.finditer(text):
                findings.append(
                    {
                        "rule": rule_id,
                        "severity": severity,
                        "stage3_ref": stage3_ref,
                        "file": rel,
                        "line": text.count("\n", 0, match.start()) + 1,
                        "message": message,
                    }
                )
        if ".ToListAsync(" in text and "AsNoTracking" not in text and "SaveChangesAsync" not in text:
            findings.append(
                {
                    "rule": "DATA007",
                    "severity": "WARN",
                    "stage3_ref": "missing-asnotracking",
                    "file": rel,
                    "line": 1,
                    "message": "Read-only query file calls ToListAsync() without AsNoTracking(); verify intent.",
                }
            )
    return findings


def main() -> int:
    parser = argparse.ArgumentParser(description="Static data & serialization (.NET 8-10) gate audit.")
    parser.add_argument("target_dir", help="Path to target .NET repository or project folder.")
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
                "tool": "audit_data",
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
