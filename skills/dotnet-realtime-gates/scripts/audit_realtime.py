# /// script
# requires-python = ">=3.11"
# dependencies = []
# ///
"""Static gate scanner for SignalR, WebSockets, gRPC, and SSE hygiene (<= .NET 10).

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
        "RT001",
        "ERROR",
        "Anti-Pattern: Unbounded SignalR Message Cap",
        re.compile(r"MaximumReceiveMessageSize\s*=\s*null"),
        "SignalR MaximumReceiveMessageSize = null removes payload DoS cap; set an explicit byte limit.",
    ),
    (
        "RT002",
        "ERROR",
        "Anti-Pattern: Unbounded gRPC Message Cap",
        re.compile(r"MaxReceiveMessageSize\s*=\s*null"),
        "gRPC MaxReceiveMessageSize = null removes payload DoS cap; configure a finite limit.",
    ),
    (
        "RT003",
        "WARN",
        "Anti-Pattern: Unbounded Rx Async Bridge",
        re.compile(r"\.ToAsyncEnumerable\s*\(\s*\)"),
        "Verify Rx ToAsyncEnumerable() is bounded; naive unbounded queues can OOM slow streaming clients.",
    ),
    (
        "RT004",
        "WARN",
        "Best Practice: Hub Authorization",
        re.compile(r"class\s+\w+\s*:\s*Hub\b"),
        "Verify SignalR Hub enforces [Authorize] (or explicit anonymous rationale) and validates inputs.",
    ),
    (
        "RT005",
        "WARN",
        "Best Practice: WebSocket Bounds and Keep-Alive",
        re.compile(r"AcceptWebSocketAsync\s*\("),
        "Verify WebSocket loop caps message size, handles Close handshake, and sets KeepAliveInterval.",
    ),
    (
        "RT006",
        "WARN",
        "Best Practice: TLS gRPC Channel",
        re.compile(r"GrpcChannel\.ForAddress\s*\([^)]*\"http://"),
        "Plaintext http:// gRPC channel detected; enforce https:// TLS outside isolated loopback/mesh.",
    ),
    (
        "RT007",
        "WARN",
        "Anti-Pattern: Disabled Keep-Alive",
        re.compile(r"\bKeepAliveInterval\s*=\s*Timeout\.InfiniteTimeSpan"),
        "Disabled keep-alive risks leaked half-open connections behind proxies/load balancers.",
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
                if rule_id == "RT004":
                    prefix = text[max(0, match.start() - 120):match.start()]
                    if "[Authorize" in prefix:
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
    parser = argparse.ArgumentParser(description="Static realtime/RPC (.NET 8-10) gate audit.")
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
                "tool": "audit_realtime",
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
