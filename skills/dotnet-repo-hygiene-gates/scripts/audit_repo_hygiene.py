# /// script
# requires-python = ">=3.11"
# dependencies = []
# ///
"""Static repository hygiene audit for .NET + Agentic Coding repos (<= .NET 10).

Checks AGENTS.md line bloat, Layer-1 configs (.editorconfig, Directory.Build.props),
over-broad applyTo globs in *.instructions.md, and .gitignore basics.
Read-only: never modifies files or executes target code.
Exit codes: 0 = pass, 1 = findings reported, 2 = usage/input error.
"""
from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

SKIP_DIRS = {".git", "bin", "obj", "node_modules", ".temp", ".vs"}
BROAD_GLOB = re.compile(r"applyTo\s*:\s*[\"']?\*\*\/\*\.(cs|json|ts|js)\b")
FILE_APP_PKG = re.compile(r"^#:package\s+([A-Za-z0-9._-]+)(?:@([^\s]+))?\s*$", re.MULTILINE)


def scan_dir(target: Path) -> list[dict[str, object]]:
    findings: list[dict[str, object]] = []
    agents_md = target / "AGENTS.md"
    if agents_md.exists():
        lines = len(agents_md.read_text(encoding="utf-8-sig", errors="replace").splitlines())
        if lines > 200:
            findings.append({"rule": "HYG001", "severity": "WARN", "stage3_ref": "BP-01", "file": "AGENTS.md", "line": 1, "message": f"AGENTS.md has {lines} lines (>200); offload detail to on-demand skills or Layer-1 configs."})
    if not (target / ".editorconfig").exists():
        findings.append({"rule": "HYG002", "severity": "WARN", "stage3_ref": "BP-01", "file": ".editorconfig", "line": 1, "message": "Missing root .editorconfig for Layer-1 zero-token formatting & analyzer rules."})
    if not (target / "Directory.Build.props").exists():
        findings.append({"rule": "HYG003", "severity": "WARN", "stage3_ref": "BP-03", "file": "Directory.Build.props", "line": 1, "message": "Missing root Directory.Build.props for centralized .NET build/analyzer gates."})
    if list(target.glob("*.sln")) and not list(target.glob("*.slnx")):
        findings.append({"rule": "HYG007", "severity": "WARN", "stage3_ref": "BP-03", "file": ".", "line": 1, "message": "Legacy .sln detected without .slnx; consider .NET 9/10 XML .slnx for cleaner diffs."})
    if list(target.rglob("*.csproj")) and not (target / "Directory.Packages.props").exists():
        findings.append({"rule": "HYG008", "severity": "WARN", "stage3_ref": "BP-03", "file": "Directory.Packages.props", "line": 1, "message": "Missing root Directory.Packages.props for Central Package Management (CPM)."})
    gi = target / ".gitignore"
    if not gi.exists():
        findings.append({"rule": "HYG004", "severity": "ERROR", "stage3_ref": "BP-01", "file": ".gitignore", "line": 1, "message": "Missing .gitignore; risk of committing bin/, obj/, .env, or secrets."})
    else:
        gtext = gi.read_text(encoding="utf-8-sig", errors="replace")
        for token in ("bin/", "obj/", ".env"):
            if token not in gtext:
                findings.append({"rule": "HYG005", "severity": "WARN", "stage3_ref": "BP-01", "file": ".gitignore", "line": 1, "message": f".gitignore does not mention `{token}`."})
    for path in sorted(target.rglob("*.instructions.md")):
        rel_path = path.relative_to(target)
        if any(part in SKIP_DIRS for part in rel_path.parts) or not path.is_file():
            continue
        text = path.read_text(encoding="utf-8-sig", errors="replace")
        rel = rel_path.as_posix()
        for m in BROAD_GLOB.finditer(text):
            findings.append({"rule": "HYG006", "severity": "ERROR", "stage3_ref": "AP-01", "file": rel, "line": text.count("\n", 0, m.start()) + 1, "message": f"Over-broad applyTo glob `{m.group(0)}` pollutes unrelated files; narrow path scope."})
    for path in sorted(target.rglob("*.cs")):
        rel_path = path.relative_to(target)
        if any(part in SKIP_DIRS for part in rel_path.parts) or not path.is_file():
            continue
        text = path.read_text(encoding="utf-8-sig", errors="replace")
        if "#:package " not in text:
            continue
        rel = rel_path.as_posix()
        for m in FILE_APP_PKG.finditer(text):
            ver = m.group(2)
            if not ver or "*" in ver:
                findings.append({"rule": "HYG009", "severity": "WARN", "stage3_ref": "BP-03", "file": rel, "line": text.count("\n", 0, m.start()) + 1, "message": f".NET 10 file-based app directive `#:package {m.group(1)}` should pin an exact version."})
    return findings


def main() -> int:
    parser = argparse.ArgumentParser(description="Static .NET + agentic repo hygiene audit.")
    parser.add_argument("target_dir", help="Path to target repository root.")
    parser.add_argument("--fail-on", choices=("ERROR", "WARN"), default="ERROR")
    args = parser.parse_args()

    target = Path(args.target_dir)
    if not target.exists() or not target.is_dir():
        print(f"ERROR: target directory not found: {target}", file=sys.stderr)
        return 2

    findings = scan_dir(target)
    errors = sum(1 for f in findings if f["severity"] == "ERROR")
    warns = sum(1 for f in findings if f["severity"] == "WARN")
    print(json.dumps({"tool": "audit_repo_hygiene", "target": target.as_posix(), "summary": {"total": len(findings), "errors": errors, "warnings": warns}, "findings": findings}, indent=2))
    return 1 if (findings if args.fail_on == "WARN" else errors > 0) else 0


if __name__ == "__main__":
    raise SystemExit(main())
