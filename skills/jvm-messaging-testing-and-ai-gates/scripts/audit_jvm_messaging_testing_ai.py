# /// script
# requires-python = ">=3.11"
# dependencies = []
# ///
"""Static gate scanner for JVM messaging, resilience, Temporal, Pekko, KSP, testing, OTel & AI.

Checks JMT001-JMT008:
  JMT001: Kafka enable.auto.commit=true
  JMT002: Temporal workflow calling System.currentTimeMillis/UUID.randomUUID/Random/Thread.sleep
  JMT003: Kotlin GlobalScope.launch / GlobalScope.async
  JMT004: KSP Dependencies.ALL_FILES
  JMT005: Testcontainers .withReuse(true)
  JMT006: Kafka consumer missing CooperativeStickyAssignor / DefaultErrorHandler missing DLT
  JMT007: CircuitBreakerConfig missing slowCallRateThreshold / Pekko restartWithBackoff missing withLimit
  JMT008: opentelemetry-sdk in library build, hardcoded Dispatchers.IO/Default, or ChatClient missing ObservationRegistry

Read-only: never builds or executes inspected code.
Exit codes: 0 = pass, 1 = findings reported, 2 = usage/input error.
"""
from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

SKIP_DIRS = {".git", "build", "target", "node_modules", ".temp", ".gradle", "__pycache__", ".venv", "venv"}
SOURCE_SUFFIXES = {".java", ".kt", ".kts", ".scala", ".gradle", ".xml", ".properties", ".yml", ".yaml"}

KAFKA_AUTO_COMMIT = re.compile(r"""enable\.auto\.commit["']?\s*[:=,]\s*["']?true\b|ENABLE_AUTO_COMMIT_CONFIG\s*,\s*(?:true|"true")""", re.IGNORECASE)
TEMPORAL_WF_CTX = re.compile(r"@WorkflowInterface|\bWorkflow\.(?:currentTimeMillis|sleep|randomUUID|newActivityStub)\b|WorkflowImpl")
TEMPORAL_BAD = re.compile(r"\b(?:System\.currentTimeMillis|UUID\.randomUUID|new\s+Random|Thread\.sleep)\s*\(")
GLOBAL_SCOPE = re.compile(r"\bGlobalScope\.(?:launch|async)\b")
KSP_ALL_FILES = re.compile(r"\bDependencies\.ALL_FILES\b")
TC_REUSE = re.compile(r"\.withReuse\s*\(\s*true\s*\)")
KAFKA_CONSUMER = re.compile(r"\bConsumerConfig\b|\bgroup\.id\b")
COOP_STICKY = re.compile(r"\bCooperativeStickyAssignor\b")
DEFAULT_ERR_HANDLER = re.compile(r"\bnew\s+DefaultErrorHandler\s*\(")
DLT_RECOVERER = re.compile(r"\bDeadLetterPublishingRecoverer\b")
CB_CUSTOM = re.compile(r"\bCircuitBreakerConfig\.custom\s*\(")
SLOW_CALL = re.compile(r"\bslowCallRateThreshold\b")
PEKKO_RESTART = re.compile(r"\brestartWithBackoff\s*\(")
WITH_LIMIT = re.compile(r"\.withLimit\s*\(")
OTEL_SDK_DEP = re.compile(r"\bopentelemetry-sdk\b")
HARDCODED_DISP = re.compile(r"\bwithContext\s*\(\s*Dispatchers\.(?:IO|Default)\s*\)")
CHAT_CLIENT_BUILDER = re.compile(r"\bChatClient\.builder\s*\(")
OBS_REGISTRY = re.compile(r"\bobservationRegistry\b|\bObservationRegistry\b")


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
        is_wf = bool(TEMPORAL_WF_CTX.search(text))
        is_build = path.name.lower() in ("build.gradle", "build.gradle.kts", "pom.xml")

        for idx, line in enumerate(lines, start=1):
            s = line.lstrip()
            if s.startswith("//") or (suffix in (".properties", ".yml", ".yaml") and s.startswith("#")):
                continue
            if KAFKA_AUTO_COMMIT.search(line):
                emit("JMT001", "ERROR", rel, idx, "Kafka `enable.auto.commit=true` risks dropping in-flight async records; commit manually.")
            if is_wf and TEMPORAL_BAD.search(line):
                emit("JMT002", "ERROR", rel, idx, "Nondeterministic call inside Temporal workflow breaks replay; use `Workflow.*` or Activities.")
            if GLOBAL_SCOPE.search(line):
                emit("JMT003", "ERROR", rel, idx, "`GlobalScope` leaks coroutines past caller cancellation; use structured `CoroutineScope`.")
            if KSP_ALL_FILES.search(line):
                emit("JMT004", "ERROR", rel, idx, "`Dependencies.ALL_FILES` disables incremental KSP compilation; pass explicit source deps.")
            if TC_REUSE.search(line):
                emit("JMT005", "ERROR", rel, idx, "`withReuse(true)` breaks CI isolation; restrict container reuse to local dev only.")
            if is_build and OTEL_SDK_DEP.search(line) and "lib" in rel.lower():
                emit("JMT008", "WARN", rel, idx, "Library build depends on `opentelemetry-sdk`; depend strictly on `opentelemetry-api`.")
            if suffix == ".kt" and HARDCODED_DISP.search(line):
                emit("JMT008", "WARN", rel, idx, "Hardcoded `Dispatchers.IO`/`Default` hurts testability (`InjectDispatcher`); inject dispatcher.")

        if KAFKA_CONSUMER.search(text) and not COOP_STICKY.search(text):
            emit("JMT006", "WARN", rel, _line_no(text, KAFKA_CONSUMER.search(text).start()), "Kafka consumer omits `CooperativeStickyAssignor` (risks stop-the-world rebalances).")

        if DEFAULT_ERR_HANDLER.search(text) and not DLT_RECOVERER.search(text):
            emit("JMT006", "WARN", rel, _line_no(text, DEFAULT_ERR_HANDLER.search(text).start()), "Spring Kafka `DefaultErrorHandler` omits `DeadLetterPublishingRecoverer` (`-dlt`).")

        for m in CB_CUSTOM.finditer(text):
            if not SLOW_CALL.search(text[m.start() : m.start() + 500]):
                emit("JMT007", "WARN", rel, _line_no(text, m.start()), "`CircuitBreakerConfig` omits `slowCallRateThreshold`; blind to latency brownouts.")

        for m in PEKKO_RESTART.finditer(text):
            if not WITH_LIMIT.search(text[m.start() : m.start() + 300]):
                emit("JMT007", "WARN", rel, _line_no(text, m.start()), "Pekko `restartWithBackoff` omits `.withLimit(...)` crash-loop cap.")

        for m in CHAT_CLIENT_BUILDER.finditer(text):
            if not OBS_REGISTRY.search(text[max(0, m.start() - 200) : m.start() + 300]):
                emit("JMT008", "WARN", rel, _line_no(text, m.start()), "Spring AI `ChatClient.builder` omits `ObservationRegistry` for LLM tracing.")

    return findings


def main() -> int:
    parser = argparse.ArgumentParser(description="Static scanner for JVM messaging, testing, observability, and AI gates.")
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
    print(json.dumps({"tool": "audit_jvm_messaging_testing_ai", "target": target.as_posix(), "summary": {"total": len(findings), "errors": errors, "warnings": warns}, "findings": findings}, indent=2))
    return 1 if (findings if args.fail_on == "WARN" else errors > 0) else 0


if __name__ == "__main__":
    raise SystemExit(main())
