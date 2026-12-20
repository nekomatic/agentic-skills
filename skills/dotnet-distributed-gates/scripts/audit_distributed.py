# /// script
# requires-python = ">=3.11"
# dependencies = []
# ///
"""Static gate scanner for YARP, messaging, outbox, and multi-node state (<= .NET 10).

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
        "DIST001",
        "ERROR",
        "anti-pattern",
        re.compile(r"\bKnownNetworks\b"),
        "Obsolete KnownNetworks (ASPDEPR005); use KnownIPNetworks with System.Net.IPNetwork on .NET 10.",
    ),
    (
        "DIST002",
        "ERROR",
        "anti-pattern",
        re.compile(r"KnownIPNetworks\.Clear\s*\(\s*\)(?!.{0,220}KnownIPNetworks\.Add)", re.DOTALL),
        "KnownIPNetworks.Clear() without explicit CIDR AllowList trusts spoofed X-Forwarded-* headers.",
    ),
    (
        "DIST003",
        "ERROR",
        "anti-pattern",
        re.compile(r"catch\s*\([^)]*\)\s*\{[^}]{0,300}BasicAckAsync", re.DOTALL),
        "BasicAckAsync inside catch block silently drops failed messages; route via BasicNackAsync(requeue: false) to DLX.",
    ),
    (
        "DIST004",
        "WARN",
        "anti-pattern",
        re.compile(r"PersistKeysToStackExchangeRedis\s*\([^)]*\)"),
        "Verify Data Protection keys persisted to Redis are encrypted at rest via ProtectKeysWith*().",
    ),
    (
        "DIST005",
        "WARN",
        "best-practice",
        re.compile(r"ConnectionMultiplexer\.Connect\s*\("),
        "Verify ConnectionMultiplexer is a DI singleton configured with TLS (ssl=true) and least-privilege ACLs.",
    ),
    (
        "DIST006",
        "WARN",
        "anti-pattern",
        re.compile(r"TryAcquireLockAsync\s*\("),
        "Verify distributed lock links handle.HandleLostToken and guards writes with DB fencing/idempotency.",
    ),
    (
        "DIST007",
        "WARN",
        "anti-pattern",
        re.compile(r"\.AddRateLimiter\s*\("),
        "Built-in AddRateLimiter is per-node in-memory; use gateway/Redis Lua for cluster-wide quotas.",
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
        for rule_id, severity, category, pattern, message in RULES:
            for match in pattern.finditer(text):
                if rule_id == "DIST004" and "ProtectKeysWith" in text[match.start():match.start() + 350]:
                    continue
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
    return findings


def main() -> int:
    parser = argparse.ArgumentParser(description="Static distributed-systems/YARP (.NET 8-10) gate audit.")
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
                "tool": "audit_distributed",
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
