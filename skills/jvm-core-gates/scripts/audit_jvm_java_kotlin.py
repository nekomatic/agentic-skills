# /// script
# requires-python = ">=3.11"
# dependencies = []
# ///
"""Static gate scanner for Java 21+ (Spring Boot, Error Prone) and Kotlin (Ktor, Arrow-kt).

Checks JVM001-JVM008:
  JVM001: Spring Actuator toAnyEndpoint() paired with .permitAll()
  JVM002: Kotlin !! assertion or Ktor call.receive(typeInfo)
  JVM003: new BigDecimal(double_literal) or BigDecimal .equals() comparison
  JVM004: lock.lock() not immediately before try, or synchronized wrapping blocking I/O
  JVM005: Unbounded Arrow parMap / parMapOrAccumulate without concurrency = N
  JVM006: @AutoConfiguration / @Configuration missing proxyBeanMethods = false
  JVM007: Discarded CompletableFuture.*Async() or shared WebClient.Builder mutation
  JVM008: Boxed List<Double>/List<Float> or build manifest missing Error Prone

Read-only: never invokes javac, Gradle, Maven, or JVM runtimes.
Exit codes: 0 = pass, 1 = findings reported, 2 = usage/input error.
"""
from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

SKIP_DIRS = {".git", "build", "target", "node_modules", ".temp", ".gradle", "__pycache__", ".venv", "venv"}
JVM_SUFFIXES = {".java", ".kt", ".kts"}
BUILD_NAMES = {"build.gradle", "build.gradle.kts", "pom.xml"}

ACTUATOR_ANY = re.compile(r"\btoAnyEndpoint\s*\(")
PERMIT_ALL = re.compile(r"\.permitAll\s*\(")
KT_BANG_BANG = re.compile(r"(?<![=!])!!(?![=])")
KTOR_RECEIVE_TYPEINFO = re.compile(r"\breceive\s*\(\s*typeInfo\b")
BIGDEC_DOUBLE = re.compile(r"\bnew\s+BigDecimal\s*\(\s*-?\d+\.\d+[dDfF]?\s*\)")
BIGDEC_EQUALS = re.compile(r"\.equals\s*\(")
LOCK_CALL = re.compile(r"\.lock\s*\(\s*\)\s*;")
SYNC_BLOCK = re.compile(r"\bsynchronized\s*\(")
BLOCKING_IO = re.compile(r"\b(?:jdbc|RestClient|HttpClient|executeQuery|performBlockingIo|InputStream|socket\.|Thread\.sleep)\b", re.IGNORECASE)
PARMAP_CALL = re.compile(r"\b(?:parMap|parMapOrAccumulate)\s*\{")
PARMAP_BOUNDED = re.compile(r"\b(?:parMap|parMapOrAccumulate)\s*\([^)]*concurrency\s*=")
AUTO_CONFIG = re.compile(r"@(?:AutoConfiguration|Configuration)\b")
DISCARDED_FUTURE = re.compile(r"^\s*CompletableFuture\.(?:runAsync|supplyAsync)\s*\(")
WEBCLIENT_MUTATE = re.compile(r"\bbuilder\.(?:baseUrl|defaultHeader|filter)\s*\(")
BOXED_NUM_LIST = re.compile(r"\bList\s*<\s*(?:Double|Float)\s*>")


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
        rel = rel_path.as_posix()
        name_lower = path.name.lower()
        suffix = path.suffix.lower()

        if name_lower in BUILD_NAMES:
            try:
                btext = path.read_text(encoding="utf-8-sig", errors="replace")
            except OSError as exc:
                print(f"WARN: failed to read {path}: {exc}", file=sys.stderr)
                continue
            if "errorprone" not in btext.lower() and "error_prone" not in btext.lower():
                emit("JVM008", "WARN", rel, 1, "Build manifest does not configure `Error Prone` static analysis gates.")
            continue

        if suffix not in JVM_SUFFIXES:
            continue
        try:
            text = path.read_text(encoding="utf-8-sig", errors="replace")
        except OSError as exc:
            print(f"WARN: failed to read {path}: {exc}", file=sys.stderr)
            continue

        lines = text.splitlines()
        has_bigdec = "BigDecimal" in text
        has_clone = ".clone()" in text

        if ACTUATOR_ANY.search(text):
            for idx, line in enumerate(lines, start=1):
                if line.lstrip().startswith("//"):
                    continue
                if PERMIT_ALL.search(line) and "health" not in line.lower():
                    emit("JVM001", "ERROR", rel, idx, "Spring Actuator `toAnyEndpoint()` paired with `.permitAll()` leaks sensitive endpoints; require `ENDPOINT_ADMIN`.")

        for idx, line in enumerate(lines, start=1):
            stripped = line.lstrip()
            if stripped.startswith("//") or stripped.startswith("*"):
                continue
            if suffix in (".kt", ".kts"):
                # Avoid matching string literals containing "!!" crudely
                code_part = re.sub(r'"[^"\\]*(?:\\.[^"\\]*)*"', '""', line)
                if KT_BANG_BANG.search(code_part):
                    emit("JVM002", "ERROR", rel, idx, "Kotlin `!!` assertion risks runtime `NullPointerException`; use safe calls, `receiveOrNull`, or `Raise<E>`.")
                if KTOR_RECEIVE_TYPEINFO.search(code_part):
                    emit("JVM002", "ERROR", rel, idx, "Ktor `receive(typeInfo)` uses internal `!!`; prefer `receiveOrNull<T>()` with explicit error response.")
                if PARMAP_CALL.search(code_part) and not PARMAP_BOUNDED.search(code_part):
                    emit("JVM005", "ERROR", rel, idx, "Unbounded Arrow `parMap` without `concurrency = N`; cap parallelism to protect downstreams.")
            if BIGDEC_DOUBLE.search(line):
                emit("JVM003", "ERROR", rel, idx, "`new BigDecimal(double)` captures binary rounding noise; pass a `String` literal instead.")
            if has_bigdec and BIGDEC_EQUALS.search(line) and re.search(r"\b(?:amount|price|total|balance|big|dec)\w*\.equals\s*\(", line, re.IGNORECASE):
                emit("JVM003", "ERROR", rel, idx, "`BigDecimal.equals` compares scale as well as value; use `.compareTo(...) == 0`.")
            if LOCK_CALL.search(line):
                next_nonempty = ""
                for nxt in lines[idx : idx + 3]:
                    if nxt.strip() and not nxt.lstrip().startswith("//"):
                        next_nonempty = nxt.strip()
                        break
                if not next_nonempty.startswith("try"):
                    emit("JVM004", "ERROR", rel, idx, "`lock.lock()` is not immediately followed by `try {`; gap statements can leak the lock.")
            if SYNC_BLOCK.search(line):
                window = "\n".join(lines[idx - 1 : idx + 6])
                if BLOCKING_IO.search(window):
                    emit("JVM004", "ERROR", rel, idx, "`synchronized` wraps blocking I/O (Virtual Thread pinning hazard on JDK 21-23); use `ReentrantLock`.")
            if AUTO_CONFIG.search(line) and "proxyBeanMethods = false" not in line and "proxyBeanMethods=false" not in line:
                emit("JVM006", "WARN", rel, idx, "`@Configuration`/`@AutoConfiguration` omits `proxyBeanMethods = false`; enables unnecessary CGLIB proxies.")
            if DISCARDED_FUTURE.search(line):
                emit("JVM007", "WARN", rel, idx, "Discarded `CompletableFuture` return value silently drops background exceptions.")
            if WEBCLIENT_MUTATE.search(line) and "WebClient.Builder" in text and not has_clone:
                emit("JVM007", "WARN", rel, idx, "Mutating shared `WebClient.Builder` without `.clone()` leaks headers/baseUrl across clients.")
            if BOXED_NUM_LIST.search(line):
                emit("JVM008", "WARN", rel, idx, "Boxed `List<Double>`/`List<Float>` hurts GC and SIMD contiguity on hot numeric paths; prefer primitive arrays.")

    return findings


def main() -> int:
    parser = argparse.ArgumentParser(description="Static scanner for Java 21+ and Kotlin JVM engineering gates.")
    parser.add_argument("target_dir", help="Path to target JVM project directory.")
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
    print(json.dumps({"tool": "audit_jvm_java_kotlin", "target": target.as_posix(), "summary": {"total": len(findings), "errors": errors, "warnings": warns}, "findings": findings}, indent=2))
    return 1 if (findings if args.fail_on == "WARN" else errors > 0) else 0


if __name__ == "__main__":
    raise SystemExit(main())
