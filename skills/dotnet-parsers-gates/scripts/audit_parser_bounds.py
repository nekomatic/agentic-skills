# /// script
# requires-python = ">=3.11"
# dependencies = []
# ///
"""Static gate scanner for C# parsers, regex ReDoS, and binary bounds (<= .NET 10).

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
        "PRS001",
        "ERROR",
        "AP-01",
        re.compile(r"\bnew\s+Regex\s*\([^;\n)]+\)"),
        "Regex constructed without visible TimeSpan matchTimeout or RegexOptions.NonBacktracking (ReDoS risk).",
    ),
    (
        "PRS002",
        "ERROR",
        "AP-02",
        re.compile(r"MaxBufferedCharacters\s*=\s*int\.MaxValue"),
        "Parlot MaxBufferedCharacters = int.MaxValue disables streaming memory bound.",
    ),
    (
        "PRS003",
        "ERROR",
        "AP-03",
        re.compile(r"\b(DeflateStream|GZipStream|ZLibStream)\b[\s\S]{0,220}\.CopyTo\s*\("),
        "Unbounded decompression CopyTo() risks zip/zlib bomb OOM; read in a capped loop.",
    ),
    (
        "PRS004",
        "WARN",
        "BP-03",
        re.compile(r"_totalSize\s*=\s*_headerSize\s*\+\s*bodyLength|headerSize\s*\+\s*bodyLength"),
        "Ensure frame length addition uses `checked(...)` and compares against maxFrameBytes.",
    ),
    (
        "PRS005",
        "WARN",
        "AP-01",
        re.compile(r"\bBYTEBUFFER_NO_BOUNDS_CHECK\b"),
        "FlatBuffers BYTEBUFFER_NO_BOUNDS_CHECK strips bounds checks; unsafe on untrusted buffers.",
    ),
    (
        "PRS006",
        "WARN",
        "AP-04",
        re.compile(r"\b(Expression\.Compile|memo_table)\b"),
        "Flagged AOT/memory hazard: Expression.Compile() breaks AOT; unbounded memo tables risk OOM.",
    ),
    (
        "PRS007",
        "WARN",
        "BP-03",
        re.compile(r"\.Substring\s*\("),
        "String .Substring() allocates on parser hot paths; prefer ReadOnlySpan<char>.Slice() or .AsSpan().",
    ),
]


def scan_dir(target: Path) -> list[dict[str, object]]:
    findings: list[dict[str, object]] = []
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
        for rule_id, severity, stage3_ref, pattern, message in RULES:
            for match in pattern.finditer(text):
                if rule_id == "PRS001":
                    snippet = match.group(0)
                    if "NonBacktracking" in snippet or "TimeSpan" in snippet:
                        continue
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
    return findings


def main() -> int:
    parser = argparse.ArgumentParser(description="Static parser security & bounds (.NET 8-10) gate audit.")
    parser.add_argument("target_dir", help="Path to target .NET parser project folder.")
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
                "tool": "audit_parser_bounds",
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
