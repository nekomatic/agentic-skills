# /// script
# requires-python = ">=3.11"
# dependencies = []
# ///
"""Static gate scanner for .NET Clean Architecture & SOLID boundaries (<= .NET 10).

Checks project references (.csproj) and using directives (.cs) for inward-dependency
violations across Domain, Application, and Infrastructure layers.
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

USING_INFRA_IN_DOMAIN = re.compile(
    r"^\s*using\s+(Microsoft\.EntityFrameworkCore|Microsoft\.AspNetCore|System\.Net\.Http|[\w.]*\.Infrastructure)\b",
    re.MULTILINE,
)
SCRUTOR_SCAN = re.compile(r"\.Scan\s*\(\s*\w+\s*=>")
DISPATCH_PROXY = re.compile(r"\bDispatchProxy\.Create\s*<")
STATELESS_SINGLETON = re.compile(r"AddSingleton\s*<\s*StateMachine<")


def scan_dir(target: Path) -> list[dict[str, object]]:
    findings: list[dict[str, object]] = []
    for path in sorted(target.rglob("*.cs")):
        if any(part in SKIP_DIRS for part in path.parts) or not path.is_file():
            continue
        try:
            text = path.read_text(encoding="utf-8-sig", errors="replace")
        except OSError as exc:
            print(f"WARN: failed to read {path}: {exc}", file=sys.stderr)
            continue
        rel = path.relative_to(target).as_posix()
        if "/Domain/" in f"/{rel}":
            for match in USING_INFRA_IN_DOMAIN.finditer(text):
                findings.append(
                    {
                        "rule": "ARCH001",
                        "severity": "ERROR",
                        "category": "best-practice",
                        "file": rel,
                        "line": text.count("\n", 0, match.start()) + 1,
                        "message": f"Domain layer depends on outer namespace `{match.group(1)}`.",
                    }
                )
        for match in SCRUTOR_SCAN.finditer(text):
            findings.append(
                {
                    "rule": "ARCH002",
                    "severity": "WARN",
                    "category": "anti-pattern",
                    "file": rel,
                    "line": text.count("\n", 0, match.start()) + 1,
                    "message": "Assembly-scanning DI (Scrutor.Scan) breaks trimming/AOT and can register unintended types.",
                }
            )
        for match in DISPATCH_PROXY.finditer(text):
            findings.append(
                {
                    "rule": "ARCH003",
                    "severity": "WARN",
                    "category": "anti-pattern",
                    "file": rel,
                    "line": text.count("\n", 0, match.start()) + 1,
                    "message": "Runtime DispatchProxy.Create breaks Native AOT; prefer explicit decorators or source generators.",
                }
            )
        for match in STATELESS_SINGLETON.finditer(text):
            findings.append(
                {
                    "rule": "ARCH004",
                    "severity": "ERROR",
                    "category": "anti-pattern",
                    "file": rel,
                    "line": text.count("\n", 0, match.start()) + 1,
                    "message": "Stateless StateMachine registered as Singleton; StateMachine is not thread-safe.",
                }
            )
    for csproj in sorted(target.rglob("*.csproj")):
        if any(part in SKIP_DIRS for part in csproj.parts) or not csproj.is_file():
            continue
        rel = csproj.relative_to(target).as_posix()
        if "Domain" in csproj.stem:
            try:
                xml = csproj.read_text(encoding="utf-8-sig", errors="replace")
            except OSError:
                continue
            if "Infrastructure" in xml or "Microsoft.EntityFrameworkCore" in xml:
                findings.append(
                    {
                        "rule": "ARCH005",
                        "severity": "ERROR",
                        "category": "best-practice",
                        "file": rel,
                        "line": 1,
                        "message": "Domain .csproj references Infrastructure or EF Core directly.",
                    }
                )
    return findings


def main() -> int:
    parser = argparse.ArgumentParser(description="Static architecture & AOT DI gate audit.")
    parser.add_argument("target_dir", help="Path to target .NET repository or solution folder.")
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
                "tool": "audit_architecture",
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
