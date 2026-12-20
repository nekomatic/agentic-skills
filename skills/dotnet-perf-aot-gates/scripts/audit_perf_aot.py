# /// script
# requires-python = ">=3.11"
# dependencies = []
# ///
"""Static gate scanner for .NET performance, bounds, and Native AOT hygiene (<= .NET 10).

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
        "PERF001",
        "ERROR",
        "Anti-Pattern",
        re.compile(r"Channel\.CreateUnbounded\s*<"),
        "Unbounded Channel risks OOM under burst load; use CreateBounded with explicit capacity.",
    ),
    (
        "PERF002",
        "WARN",
        "Anti-Pattern",
        re.compile(r"\bstring\.Intern\s*\("),
        "Unbounded string.Intern() leaks permanently for process lifetime; use bounded StringPool.",
    ),
    (
        "PERF003",
        "WARN",
        "Best Practice",
        re.compile(r"ArrayPool<[^>]+>\.Shared\.Rent\s*\("),
        "Verify rented ArrayPool buffer is always returned inside a finally block.",
    ),
    (
        "PERF004",
        "WARN",
        "Best Practice",
        re.compile(r"\bDateTime\.Now\b"),
        "Prefer injectable TimeProvider.GetUtcNow() / DateTimeOffset.UtcNow for determinism and timezone safety.",
    ),
    (
        "PERF005",
        "WARN",
        "Anti-Pattern",
        re.compile(r"\b(Expression\.Compile|Reflection\.Emit|Activator\.CreateInstance)\s*\("),
        "Dynamic codegen/reflection breaks Native AOT & trimming; use source generators or static delegates.",
    ),
    (
        "PERF006",
        "WARN",
        "Anti-Pattern",
        re.compile(r"\bstackalloc\s+[A-Za-z_]\w*\s*\[\s*[a-zA-Z_]\w*\s*\]"),
        "Dynamic-length stackalloc risks StackOverflowException; guard size <= 1024 bytes or rent from ArrayPool.",
    ),
    (
        "PERF008",
        "WARN",
        "Best Practice",
        re.compile(r"\.(?:ToArray|Substring)\s*\("),
        "Potential heap-copying allocation (.ToArray()/.Substring()); prefer ReadOnlySpan<T>, AsSpan(), Slice(), or IBufferWriter<byte> on hot paths.",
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
                if rule_id == "PERF003":
                    window = text[match.start():match.start() + 600]
                    if "finally" in window and ".Return(" in window:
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
    for csproj in sorted(target.rglob("*.csproj")):
        rel_proj = csproj.relative_to(target)
        if any(part in SKIP_DIRS for part in rel_proj.parts) or not csproj.is_file():
            continue
        try:
            xml = csproj.read_text(encoding="utf-8-sig", errors="replace")
        except OSError:
            continue
        rel = rel_proj.as_posix()
        if "PublishAot" in xml and "IsAotCompatible" not in xml and "TrimmerRootDescriptor" not in xml:
            findings.append(
                {
                    "rule": "PERF007",
                    "severity": "WARN",
                    "stage3_ref": "Best Practice",
                    "file": rel,
                    "line": 1,
                    "message": "PublishAot enabled; consider setting TreatWarningsAsErrors for IL2026/IL3050.",
                }
            )
    return findings


def main() -> int:
    parser = argparse.ArgumentParser(description="Static performance/bounds/AOT (.NET 8-10) gate audit.")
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
                "tool": "audit_perf_aot",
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
