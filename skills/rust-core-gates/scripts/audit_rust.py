# /// script
# requires-python = ">=3.11"
# dependencies = []
# ///
"""Static gate scanner for Rust, Tokio async runtimes, and Clippy lint governance.

Checks RST001-RST008:
  RST001: std::sync::Mutex/RwLock or RefCell guard held across .await
  RST002: Global #![deny(clippy::restriction)] / #![warn(clippy::restriction)]
  RST003: Tokio mpsc::unbounded_channel() missing backpressure
  RST004: Detached tokio::spawn() without JoinSet ownership
  RST005: unsafe { block missing adjacent // SAFETY: comment
  RST006: tokio::select! missing cancellation-safety note
  RST007: .unwrap() / .expect() in non-test production code
  RST008: Unchecked `as` cast / exact float == / Cargo.toml missing [lints.clippy]

Read-only: never invokes cargo, rustc, or executes binaries.
Exit codes: 0 = pass, 1 = findings reported, 2 = usage/input error.
"""
from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

SKIP_DIRS = {".git", "target", "node_modules", ".temp", "__pycache__", ".venv", "venv"}

STD_LOCK = re.compile(
    r"\b(?:std::sync::Mutex|std::sync::RwLock|RefCell)\b|\blet\s+(?:mut\s+)?\w*guard\w*\s*=\s*\w+\.(?:lock|borrow_mut|borrow)\s*\("
)
AWAIT_TOKEN = re.compile(r"\.await\b")
CLIPPY_RESTRICTION_GLOBAL = re.compile(r"#!\[\s*(?:deny|warn)\s*\(\s*clippy::restriction\s*\)\s*\]")
TOKIO_UNBOUNDED = re.compile(r"\bunbounded_channel(?:\s*::\s*<[^>]+>)?\s*\(")
TOKIO_SPAWN = re.compile(r"\btokio::spawn\s*\(")
UNSAFE_BLOCK = re.compile(r"\bunsafe\s*\{")
TOKIO_SELECT = re.compile(r"\btokio::select!\s*\{")
UNWRAP_CALL = re.compile(r"\.(?:unwrap|expect)\s*\(")
AS_CAST = re.compile(r"\bas\s+(?:u8|u16|u32|i8|i16|i32|usize|isize)\b")
FLOAT_EQ = re.compile(r"(?:\b\d+\.\d+\s*==|==\s*\d+\.\d+)")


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

        if path.name == "Cargo.toml":
            try:
                ctext = path.read_text(encoding="utf-8-sig", errors="replace")
            except OSError:
                continue
            if "[package]" in ctext and "[lints.clippy]" not in ctext and "lints.workspace" not in ctext:
                emit("RST008", "WARN", rel, 1, "`Cargo.toml` omits tiered `[lints.clippy]` configuration (`correctness = \"deny\"`).")
            continue

        if path.suffix.lower() != ".rs":
            continue
        try:
            text = path.read_text(encoding="utf-8-sig", errors="replace")
        except OSError as exc:
            print(f"WARN: failed to read {path}: {exc}", file=sys.stderr)
            continue

        lines = text.splitlines()
        in_test_mod = False
        has_joinset = "JoinSet" in text

        for idx, line in enumerate(lines, start=1):
            stripped = line.lstrip()
            if "#[cfg(test)]" in stripped:
                in_test_mod = True
            if stripped.startswith("//"):
                continue
            if CLIPPY_RESTRICTION_GLOBAL.search(line):
                emit("RST002", "ERROR", rel, idx, "Global `clippy::restriction` group creates noisy conflicts; cherry-pick targeted lints.")
            if STD_LOCK.search(line):
                next_window = "\n".join(lines[idx : idx + 8])
                if AWAIT_TOKEN.search(next_window) and "drop(" not in next_window and "tokio::sync::" not in line:
                    emit("RST001", "ERROR", rel, idx, "Synchronous lock/`RefCell` guard held across `.await`; drop before awaiting or use `tokio::sync::Mutex`.")
            if TOKIO_UNBOUNDED.search(line):
                emit("RST003", "ERROR", rel, idx, "`mpsc::unbounded_channel()` lacks backpressure; use bounded `mpsc::channel(capacity)`.")
            if TOKIO_SPAWN.search(line) and not has_joinset:
                emit("RST004", "ERROR", rel, idx, "Detached `tokio::spawn` without `JoinSet` risks orphaned tasks across shutdown.")
            if UNSAFE_BLOCK.search(line):
                prev = "\n".join(lines[max(0, idx - 4) : idx])
                if "SAFETY:" not in prev:
                    emit("RST005", "ERROR", rel, idx, "`unsafe` block lacks an adjacent `// SAFETY:` invariant comment.")
            if TOKIO_SELECT.search(line):
                prev = "\n".join(lines[max(0, idx - 4) : idx])
                if "cancel" not in prev.lower():
                    emit("RST006", "WARN", rel, idx, "`tokio::select!` lacks a cancellation-safety note; losing branches drop mid-poll.")
            if not in_test_mod and UNWRAP_CALL.search(line):
                emit("RST007", "WARN", rel, idx, "`.unwrap()`/`.expect()` in production code risks panics; propagate errors with `?`.")
            if AS_CAST.search(line) or FLOAT_EQ.search(line):
                emit("RST008", "WARN", rel, idx, "Unchecked `as` cast or exact float `==`; prefer `TryFrom` or epsilon comparison.")

    return findings


def main() -> int:
    parser = argparse.ArgumentParser(description="Static scanner for Rust, Tokio, and Clippy engineering gates.")
    parser.add_argument("target_dir", help="Path to target Rust directory.")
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
    print(json.dumps({"tool": "audit_rust", "target": target.as_posix(), "summary": {"total": len(findings), "errors": errors, "warnings": warns}, "findings": findings}, indent=2))
    return 1 if (findings if args.fail_on == "WARN" else errors > 0) else 0


if __name__ == "__main__":
    raise SystemExit(main())
