# /// script
# requires-python = ">=3.11"
# dependencies = []
# ///
"""Static gate scanner for C# HttpClient, resilience, and SSRF hygiene (<= .NET 10).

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
        "HTTP001",
        "ERROR",
        "socket-dns-lifetime",
        re.compile(r"\bnew\s+HttpClient\s*\("),
        "Direct `new HttpClient()` risks SNAT/socket exhaustion and stale DNS; use IHttpClientFactory.",
    ),
    (
        "HTTP002",
        "ERROR",
        "shared-header-mutation",
        re.compile(r"DefaultRequestHeaders\.(Add|Remove|Clear)\s*\("),
        "Mutating DefaultRequestHeaders on shared/typed HttpClient causes races; set headers on HttpRequestMessage.",
    ),
    (
        "HTTP003",
        "ERROR",
        "unbounded-timeout",
        re.compile(r"Timeout\s*=\s*Timeout\.InfiniteTimeSpan"),
        "Infinite HttpClient timeout risks hung threads and resource exhaustion.",
    ),
    (
        "HTTP004",
        "ERROR",
        "tls-cert-validation",
        re.compile(r"ServerCertificateCustomValidationCallback\s*="),
        "Verify custom TLS validation callback never returns unconditionally true.",
    ),
    (
        "HTTP005",
        "WARN",
        "cancellation-ssrf-hygiene",
        re.compile(r"\b(GetStringAsync|GetAsync|PostAsync|SendAsync)\s*\([^)]*\)"),
        "Confirm outbound call forwards CancellationToken and validates target host against SSRF allowlist if dynamic.",
    ),
    (
        "HTTP006",
        "WARN",
        "retry-after-clamping",
        re.compile(r"int\.Parse\s*\([^)]*Retry-After|RetryAfter"),
        "Unbounded Retry-After delay can stall workers; clamp retry delay to a hard upper bound.",
    ),
]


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
        for rule_id, severity, stage3_ref, pattern, message in RULES:
            for match in pattern.finditer(text):
                if rule_id == "HTTP005" and "CancellationToken" in match.group(0):
                    continue
                if rule_id == "HTTP005" and "ct" in match.group(0):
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
    parser = argparse.ArgumentParser(description="Static HttpClient (.NET 8-10) gate audit.")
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
                "tool": "audit_httpclient",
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
