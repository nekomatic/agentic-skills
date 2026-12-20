# /// script
# requires-python = ">=3.11"
# dependencies = []
# ///
"""Static gate scanner for ASP.NET Core (.NET 8-10) API and middleware hygiene.

Read-only: never compiles or executes target repository code.
Exit codes: 0 = pass (no findings), 1 = findings reported, 2 = usage/input error.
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
        "ASP001",
        "ERROR",
        "AP-01",
        re.compile(r"\.UseAuthorization\s*\([^)]*\).*?\.UseAuthentication\s*\(", re.DOTALL),
        "UseAuthorization appears before UseAuthentication in middleware pipeline.",
    ),
    (
        "ASP002",
        "WARN",
        "BP-01",
        re.compile(r"app\.MapOpenApi\s*\(\s*\)"),
        "Verify MapOpenApi() is gated to Development or protected by authorization.",
    ),
    (
        "ASP003",
        "WARN",
        "BP-02",
        re.compile(r"Results\.Ok\s*\(\s*ex\.Message\s*\)|Results\.Problem\s*\([^)]*ex\.ToString\s*\("),
        "Potential exception detail leakage in HTTP response; return RFC 9457 ProblemDetails.",
    ),
    (
        "ASP004",
        "WARN",
        "AP-02",
        re.compile(r"\bKnownNetworks\b"),
        "Obsolete ForwardedHeadersOptions.KnownNetworks (ASPDEPR005); use KnownIPNetworks on .NET 10.",
    ),
    (
        "ASP005",
        "WARN",
        "BP-04",
        re.compile(r"\.AddMvc\s*\(\s*\)|\.AddControllers\s*\("),
        "Controller MVC surface detected; confirm Minimal API/TypedResults or explicit [ApiController] rationale.",
    ),
    (
        "ASP006",
        "ERROR",
        "AP-03",
        re.compile(r"app\.UseDeveloperExceptionPage\s*\(\s*\)"),
        "Ensure UseDeveloperExceptionPage() is strictly gated inside app.Environment.IsDevelopment().",
    ),
    (
        "ASP009",
        "WARN",
        "BP-04",
        re.compile(r"\bpublic\s+(?:sealed\s+)?class\s+\w*(?:Handler|Middleware|Endpoint|Validator|Service)\b"),
        "Concrete app/endpoint/handler class should default to `internal sealed` (or `file`); reserve `public` for exported APIs.",
    ),
]


def iter_source_files(root: Path, exts: tuple[str, ...]) -> list[Path]:
    files: list[Path] = []
    for path in root.rglob("*"):
        if any(part in SKIP_DIRS for part in path.relative_to(root).parts):
            continue
        if path.is_file() and path.suffix.lower() in exts:
            files.append(path)
    return sorted(files)


def scan_dir(target: Path) -> list[dict[str, object]]:
    findings: list[dict[str, object]] = []
    for path in iter_source_files(target, (".cs",)):
        try:
            text = path.read_text(encoding="utf-8-sig", errors="replace")
        except OSError as exc:
            print(f"WARN: failed to read {path}: {exc}", file=sys.stderr)
            continue
        rel = path.relative_to(target).as_posix()
        for rule_id, severity, stage3_ref, pattern, message in RULES:
            for match in pattern.finditer(text):
                line_no = text.count("\n", 0, match.start()) + 1
                findings.append(
                    {
                        "rule": rule_id,
                        "severity": severity,
                        "stage3_ref": stage3_ref,
                        "file": rel,
                        "line": line_no,
                        "message": message,
                    }
                )
        if path.name == "Program.cs":
            if "UseExceptionHandler" not in text and "AddProblemDetails" not in text:
                findings.append(
                    {
                        "rule": "ASP007",
                        "severity": "WARN",
                        "stage3_ref": "BP-03",
                        "file": rel,
                        "line": 1,
                        "message": "Program.cs lacks AddProblemDetails() / UseExceptionHandler() centralized error handling.",
                    }
                )
            if "MapGet(" in text or "MapPost(" in text:
                if "JsonSerializerContext" not in text and "TypeInfoResolverChain" not in text:
                    findings.append(
                        {
                            "rule": "ASP008",
                            "severity": "WARN",
                            "stage3_ref": "BP-06",
                            "file": rel,
                            "line": 1,
                            "message": "Minimal API host without visible JsonSerializerContext / TypeInfoResolverChain (AOT check).",
                        }
                    )
    return findings


def main() -> int:
    parser = argparse.ArgumentParser(description="Static ASP.NET Core (.NET 8-10) gate audit.")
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
                "tool": "audit_aspnetcore",
                "target": target.as_posix(),
                "summary": {"total": len(findings), "errors": errors, "warnings": warns},
                "findings": findings,
            },
            indent=2,
        )
    )
    if args.fail_on == "WARN":
        return 1 if findings else 0
    return 1 if errors > 0 else 0


if __name__ == "__main__":
    raise SystemExit(main())
