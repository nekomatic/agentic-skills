# /// script
# requires-python = ">=3.11"
# dependencies = []
# ///
"""Static gate scanner for .NET (<= .NET 10) security, auth, and secret hygiene.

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
        "SEC001",
        "ERROR",
        "secrets-and-pii",
        re.compile(r"\bClientSecret\s*=\s*\"(?!<|\$|change-me)[^\"]{4,}\""),
        "Potential hardcoded ClientSecret literal; load from secret store or managed identity.",
    ),
    (
        "SEC002",
        "ERROR",
        "jwt-validation",
        re.compile(r"RequireHttpsMetadata\s*=\s*false"),
        "RequireHttpsMetadata disabled; enforce HTTPS metadata in non-development environments.",
    ),
    (
        "SEC003",
        "ERROR",
        "jwt-validation",
        re.compile(r"ValidateAudience\s*=\s*false"),
        "JWT ValidateAudience disabled; enables cross-API token confusion.",
    ),
    (
        "SEC004",
        "ERROR",
        "tls-and-certificates",
        re.compile(r"\bRevocationMode\s*=\s*X509RevocationMode\.NoCheck\b"),
        "Certificate revocation checking disabled; enable Online/Offline revocation.",
    ),
    (
        "SEC005",
        "ERROR",
        "tls-and-certificates",
        re.compile(r"AllowAnyClientCertificate|DangerousAcceptAnyServerCertificateValidator"),
        "TLS certificate validation bypassed; never ship in production.",
    ),
    (
        "SEC006",
        "ERROR",
        "unsafe-deserialization",
        re.compile(r"\bBinaryFormatter\b"),
        "BinaryFormatter is unsafe (RCE) and removed/obsolete in modern .NET.",
    ),
    (
        "SEC007",
        "ERROR",
        "sql-injection",
        re.compile(r"\bFromSqlRaw\s*\(\s*\$\""),
        "Interpolated SQL passed to FromSqlRaw; use parameterized FromSql() / FromSqlInterpolated().",
    ),
    (
        "SEC008",
        "WARN",
        "weak-cryptography",
        re.compile(r"\b(MD5|SHA1)\.Create\s*\("),
        "Weak hash algorithm (MD5/SHA1); use SHA256/SHA512 or PBKDF2/Argon2 for passwords.",
    ),
    (
        "SEC009",
        "ERROR",
        "cors-configuration",
        re.compile(r"\.AllowAnyOrigin\s*\(\s*\).*?\.AllowCredentials\s*\(", re.DOTALL),
        "CORS AllowAnyOrigin combined with AllowCredentials is invalid and dangerous.",
    ),
    (
        "SEC010",
        "WARN",
        "secrets-and-pii",
        re.compile(r"IdentityModelEventSource\.ShowPII\s*=\s*true"),
        "ShowPII = true leaks tokens/claims in logs; restrict strictly to local dev.",
    ),
]


def iter_files(root: Path, exts: tuple[str, ...]) -> list[Path]:
    return sorted(
        p for p in root.rglob("*")
        if not any(part in SKIP_DIRS for part in p.parts) and p.is_file() and p.suffix.lower() in exts
    )


def scan_dir(target: Path) -> list[dict[str, object]]:
    findings: list[dict[str, object]] = []
    for path in iter_files(target, (".cs", ".json")):
        try:
            text = path.read_text(encoding="utf-8-sig", errors="replace")
        except OSError as exc:
            print(f"WARN: failed to read {path}: {exc}", file=sys.stderr)
            continue
        rel = path.relative_to(target).as_posix()
        for rule_id, severity, category, pattern, message in RULES:
            for match in pattern.finditer(text):
                findings.append(
                    {
                        "rule": rule_id,
                        "severity": severity,
                        "stage3_ref": category,
                        "file": rel,
                        "line": text.count("\n", 0, match.start()) + 1,
                        "message": message,
                    }
                )
    return findings


def main() -> int:
    parser = argparse.ArgumentParser(description="Static .NET security gate audit.")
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
                "tool": "audit_security",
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
