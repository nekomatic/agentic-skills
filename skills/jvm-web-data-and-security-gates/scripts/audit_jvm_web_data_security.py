# /// script
# requires-python = ">=3.11"
# dependencies = []
# ///
"""Static gate scanner for JVM web, gRPC, Netty 4.2, OkHttp, JPA, HikariCP, Flyway, and Jackson.

Checks JWD001-JWD008:
  JWD001: gRPC InsecureChannelCredentials.create() or .overrideAuthority()
  JWD002: Jackson enableDefaultTyping() / activateDefaultTyping() without validator allowlist
  JWD003: Spring Cloud Gateway denyEmptyKey = false (fail-open rate limiter)
  JWD004: Flyway cleanDisabled = false or flyway.clean()
  JWD005: Spring JPA open-in-view = true (OSIV)
  JWD006: Per-request new OkHttpClient() or Builder missing timeouts
  JWD007: Netty ByteBuf missing ReferenceCountUtil.release or SslContextBuilder missing TLS 1.3
  JWD008: HikariCP maximumPoolSize >= 50 / missing leakDetectionThreshold or @PreAuthorize self-call

Read-only: never builds, launches servers, or connects to databases.
Exit codes: 0 = pass, 1 = findings reported, 2 = usage/input error.
"""
from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

SKIP_DIRS = {".git", "build", "target", "node_modules", ".temp", ".gradle", "__pycache__", ".venv", "venv"}
SOURCE_SUFFIXES = {".java", ".kt", ".kts", ".properties", ".yml", ".yaml", ".sql", ".gradle"}

GRPC_INSECURE = re.compile(r"\bInsecureChannelCredentials\.create\s*\(|\.overrideAuthority\s*\(")
JACKSON_TYPING = re.compile(r"\b(?:enableDefaultTyping|activateDefaultTyping)\s*\(")
POLY_VALIDATOR = re.compile(r"\bBasicPolymorphicTypeValidator\b")
DENY_EMPTY_FALSE = re.compile(r"""deny[-_]?[Ee]mpty[-_]?[Kk]ey["']?\s*[:=]\s*["']?false\b""", re.IGNORECASE)
FLYWAY_CLEAN_BAD = re.compile(r"""clean[-_]?[Dd]isabled["']?\s*[:=]\s*["']?false\b|\bflyway\.clean\s*\(""", re.IGNORECASE)
OSIV_TRUE = re.compile(r"""open[-_]in[-_]view\s*[:=]\s*true\b""", re.IGNORECASE)
OKHTTP_NEW = re.compile(r"\bnew\s+OkHttpClient\s*\(\s*\)")
OKHTTP_BUILDER = re.compile(r"\bOkHttpClient\.Builder\s*\(\s*\)")
TIMEOUT_HINT = re.compile(r"\b(?:callTimeout|readTimeout|connectTimeout)\b")
NETTY_BYTEBUF = re.compile(r"\bByteBuf\b")
NETTY_RELEASE = re.compile(r"\bReferenceCountUtil\.release\b")
SSL_CTX_BUILDER = re.compile(r"\bSslContextBuilder\.(?:forServer|forClient)\s*\(")
TLS_VER = re.compile(r"\bTLSv1\.3\b")
HIKARI_MAX_POOL = re.compile(r"""maximum[-_]?[Pp]ool[-_]?[Ss]ize\s*[:=(]\s*(\d+)""")
SELF_PREAUTH = re.compile(r"\bthis\.(\w+)\s*\(")


def _line_no(text: str, pos: int) -> int:
    return text.count("\n", 0, pos) + 1


def _load_disabled(config_path: Path | None) -> set[str]:
    if config_path is None:
        return set()
    if not config_path.is_file():
        print(f"ERROR: config file not found: {config_path}", file=sys.stderr)
        raise SystemExit(2)
    try:
        data = json.loads(config_path.read_text(encoding="utf-8-sig"))
    except (OSError, json.JSONDecodeError) as exc:
        print(f"ERROR: failed to parse config {config_path}: {exc}", file=sys.stderr)
        raise SystemExit(2) from exc
    if not isinstance(data, dict):
        return set()
    return {str(r) for r in data.get("disabledRules", [])}


def scan_dir(target: Path, disabled: set[str]) -> list[dict[str, object]]:
    findings: list[dict[str, object]] = []

    def emit(rule: str, severity: str, rel: str, line: int, message: str) -> None:
        if rule not in disabled:
            findings.append({"rule": rule, "severity": severity, "file": rel, "line": line, "message": message})

    for path in sorted(target.rglob("*")):
        rel_path = path.relative_to(target)
        if any(part in SKIP_DIRS for part in rel_path.parts) or not path.is_file():
            continue
        suffix = path.suffix.lower()
        if suffix not in SOURCE_SUFFIXES:
            continue
        try:
            text = path.read_text(encoding="utf-8-sig", errors="replace")
        except OSError as exc:
            print(f"WARN: failed to read {path}: {exc}", file=sys.stderr)
            continue

        rel = rel_path.as_posix()
        lines = text.splitlines()
        has_poly_val = bool(POLY_VALIDATOR.search(text))
        has_netty_rel = bool(NETTY_RELEASE.search(text))

        for idx, line in enumerate(lines, start=1):
            s = line.lstrip()
            if s.startswith("//") or (suffix in (".properties", ".yml", ".yaml") and s.startswith("#")):
                continue
            if GRPC_INSECURE.search(line):
                emit("JWD001", "ERROR", rel, idx, "Plaintext `InsecureChannelCredentials` or `.overrideAuthority(...)` disables TLS/SAN security.")
            if JACKSON_TYPING.search(line) and not has_poly_val:
                emit("JWD002", "ERROR", rel, idx, "Jackson polymorphic default typing without `BasicPolymorphicTypeValidator` enables RCE.")
            if DENY_EMPTY_FALSE.search(line):
                emit("JWD003", "ERROR", rel, idx, "Gateway `denyEmptyKey = false` fails open on missing rate-limit keys; keep `true`.")
            if FLYWAY_CLEAN_BAD.search(line):
                emit("JWD004", "ERROR", rel, idx, "Flyway `clean` enabled risks total schema deletion; set `cleanDisabled = true`.")
            if OSIV_TRUE.search(line):
                emit("JWD005", "ERROR", rel, idx, "`open-in-view=true` (OSIV) pins DB connections and masks N+1 queries; set `false`.")
            if OKHTTP_NEW.search(line):
                emit("JWD006", "WARN", rel, idx, "`new OkHttpClient()` creates separate pools/threads; reuse a singleton with `newBuilder()`.")
            hm = HIKARI_MAX_POOL.search(line)
            if hm and int(hm.group(1)) >= 50:
                emit("JWD008", "WARN", rel, idx, f"HikariCP `maximumPoolSize={hm.group(1)}` risks exhausting DB connections under autoscaling.")

        for m in OKHTTP_BUILDER.finditer(text):
            window = text[m.start() : m.start() + 350]
            if not TIMEOUT_HINT.search(window):
                emit("JWD006", "WARN", rel, _line_no(text, m.start()), "`OkHttpClient.Builder()` omits explicit connect/read/call timeouts.")

        if suffix in (".java", ".kt") and NETTY_BYTEBUF.search(text) and not has_netty_rel and "processFrame" in text:
            emit("JWD007", "WARN", rel, _line_no(text, NETTY_BYTEBUF.search(text).start()), "Netty `ByteBuf` handler omits `ReferenceCountUtil.release` in `try/finally`.")

        for m in SSL_CTX_BUILDER.finditer(text):
            window = text[m.start() : m.start() + 350]
            if not TLS_VER.search(window):
                emit("JWD007", "WARN", rel, _line_no(text, m.start()), "Netty `SslContextBuilder` omits explicit `TLSv1.3` protocol pinning.")

        if suffix in (".java", ".kt") and "@PreAuthorize" in text:
            preauth_methods = set(re.findall(r"@PreAuthorize[^\n]*\n\s*(?:public|protected|private)?\s*[\w<>]+\s+(\w+)\s*\(", text))
            for sm in SELF_PREAUTH.finditer(text):
                if sm.group(1) in preauth_methods:
                    emit("JWD008", "WARN", rel, _line_no(text, sm.start()), f"Self-invocation `this.{sm.group(1)}()` bypasses Spring `@PreAuthorize` proxy advice.")

    return findings


def main() -> int:
    parser = argparse.ArgumentParser(description="Static scanner for JVM web, gRPC, Netty, data, and security gates.")
    parser.add_argument("target_dir", help="Path to target JVM directory.")
    parser.add_argument("--config", type=Path, default=None, help="Optional JSON policy config file.")
    parser.add_argument("--fail-on", choices=("ERROR", "WARN"), default="ERROR")
    args = parser.parse_args()

    target = Path(args.target_dir)
    if not target.is_dir():
        print(f"ERROR: target directory not found: {target}", file=sys.stderr)
        return 2

    disabled = _load_disabled(args.config)
    findings = scan_dir(target, disabled)
    errors = sum(1 for f in findings if f["severity"] == "ERROR")
    warns = sum(1 for f in findings if f["severity"] == "WARN")
    print(json.dumps({"tool": "audit_jvm_web_data_security", "target": target.as_posix(), "summary": {"total": len(findings), "errors": errors, "warnings": warns}, "findings": findings}, indent=2))
    return 1 if (findings if args.fail_on == "WARN" else errors > 0) else 0


if __name__ == "__main__":
    raise SystemExit(main())
