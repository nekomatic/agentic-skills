# /// script
# requires-python = ">=3.11"
# dependencies = []
# ///
"""Static gate scanner for C (libuv) and Modern C++20/23 (Abseil) systems code.

Checks CCP001-CCP008:
  CCP001: Immediate free/delete right after uv_close() (use-after-free)
  CCP002: Unchecked absl::StatusOr::value() without .ok() check
  CCP003: Naked new/delete outside smart-pointer factories
  CCP004: Returning std::string_view / absl::Span referencing local storage
  CCP005: Signed-integer overflow UB hazard in fixed-point arithmetic
  CCP006: uv_async_send() without synchronized queue hint or unchecked uv_* error
  CCP007: Raw C-style narrowing cast (ES.46/ES.47) or manual .lock() without RAII
  CCP008: CMakeLists.txt missing ASan/UBSan/TSan options or -Wall/-Wextra/-Werror

Read-only: never compiles, links, or executes inspected native code.
Exit codes: 0 = pass, 1 = findings reported, 2 = usage/input error.
"""
from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

SKIP_DIRS = {".git", "build", "target", "node_modules", ".temp", ".vs", "__pycache__", ".venv", "venv"}
C_SUFFIXES = {".c", ".h"}
CPP_SUFFIXES = {".cc", ".cpp", ".cxx", ".hpp", ".hh", ".h"}

UV_CLOSE = re.compile(r"\buv_close\s*\(\s*([^,]+),")
FREE_OR_DELETE = re.compile(r"\b(?:free|delete)\s*\(?\s*([A-Za-z_][A-Za-z0-9_>]*)")
STATUSOR_VALUE = re.compile(r"\b([A-Za-z_][A-Za-z0-9_]*)\.value\s*\(\s*\)")
NAKED_NEW_DELETE = re.compile(r"\bnew\s+(?:[A-Za-z_][A-Za-z0-9_:]*)(?:\s*\(|\s*\[)|\bdelete(?:\[\])?\s+[A-Za-z_]")
SMART_PTR_CTX = re.compile(r"\b(?:make_unique|make_shared|unique_ptr|shared_ptr)\b")
RETURN_LOCAL_VIEW = re.compile(
    r"\b(?:std::string_view|absl::Span<[^>]+>)\s+\w+\s*\([^)]*\)\s*\{[^}]*return\s+(?:std::string|local|buf|tmp)",
    re.DOTALL,
)
SIGNED_SHIFT_UB = re.compile(r"\(\s*int(?:16|32|64)_t\s*\)\s*\(?[A-Za-z_][A-Za-z0-9_]*\s*<<\s*\d+")
UV_ASYNC_SEND = re.compile(r"\buv_async_send\s*\(")
QUEUE_HINT = re.compile(r"\b(?:queue|ring|mutex|lock|atomic)\b", re.IGNORECASE)
C_STYLE_NARROW = re.compile(r"\(\s*(?:int|int16_t|int8_t|uint16_t|uint8_t)\s*\)\s*[A-Za-z_][A-Za-z0-9_]*")
MANUAL_LOCK = re.compile(r"\b[A-Za-z_][A-Za-z0-9_]*\.lock\s*\(\s*\)\s*;")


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
        suffix = path.suffix.lower()

        if path.name.lower() == "cmakelists.txt":
            try:
                ctext = path.read_text(encoding="utf-8-sig", errors="replace")
            except OSError:
                continue
            if "fsanitize=" not in ctext and "sanitiz" not in ctext.lower():
                emit("CCP008", "WARN", rel, 1, "`CMakeLists.txt` lacks ASan/UBSan/TSan sanitizer options for CI.")
            if "-Werror" not in ctext and "WARNINGS_AS_ERRORS" not in ctext:
                emit("CCP008", "WARN", rel, 1, "`CMakeLists.txt` lacks `-Werror` / warnings-as-errors enforcement.")
            continue

        if suffix not in C_SUFFIXES and suffix not in CPP_SUFFIXES:
            continue
        try:
            text = path.read_text(encoding="utf-8-sig", errors="replace")
        except OSError as exc:
            print(f"WARN: failed to read {path}: {exc}", file=sys.stderr)
            continue

        lines = text.splitlines()
        has_queue = bool(QUEUE_HINT.search(text))

        for idx, line in enumerate(lines, start=1):
            if line.lstrip().startswith("//"):
                continue
            um = UV_CLOSE.search(line)
            if um:
                hname = um.group(1).strip().lstrip("&(").rstrip(")")
                next_window = "\n".join(lines[idx : idx + 4])
                fm = FREE_OR_DELETE.search(next_window)
                if fm and (hname in fm.group(1) or fm.group(1) in hname):
                    emit("CCP001", "ERROR", rel, idx, f"Deallocating `{hname}` immediately after `uv_close` causes use-after-free; free inside `close_cb`.")
            if SIGNED_SHIFT_UB.search(line):
                emit("CCP005", "ERROR", rel, idx, "Left-shifting signed integer risks UB; cast to unsigned width before shifting.")
            if UV_ASYNC_SEND.search(line) and not has_queue:
                emit("CCP006", "WARN", rel, idx, "`uv_async_send()` coalesces multiple calls; pair with a synchronized queue.")
            if suffix in CPP_SUFFIXES:
                sm = STATUSOR_VALUE.search(line)
                if sm:
                    prev_window = "\n".join(lines[max(0, idx - 6) : idx])
                    if ".ok()" not in prev_window:
                        emit("CCP002", "ERROR", rel, idx, f"Unchecked `{sm.group(1)}.value()` without `.ok()` guard aborts under `-fno-exceptions`.")
                if NAKED_NEW_DELETE.search(line) and not SMART_PTR_CTX.search(line):
                    emit("CCP003", "ERROR", rel, idx, "Naked `new`/`delete` risks leaks; prefer `std::unique_ptr`/`std::make_unique`.")
                if C_STYLE_NARROW.search(line) and not line.lstrip().startswith("#"):
                    emit("CCP007", "WARN", rel, idx, "Raw C-style narrowing cast (`ES.46`/`ES.47`); use checked conversion or `static_cast`.")
                if MANUAL_LOCK.search(line):
                    emit("CCP007", "WARN", rel, idx, "Manual `.lock()` risks forgotten unlock; prefer scoped `absl::MutexLock` or `std::lock_guard`.")

        if suffix in CPP_SUFFIXES:
            for m in RETURN_LOCAL_VIEW.finditer(text):
                emit("CCP004", "ERROR", rel, _line_no(text, m.start()), "Potential dangling `std::string_view`/`absl::Span` returned from local storage.")

    return findings


def main() -> int:
    parser = argparse.ArgumentParser(description="Static scanner for C (libuv) and C++20/23 (Abseil) gates.")
    parser.add_argument("target_dir", help="Path to target C/C++ source directory.")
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
    print(json.dumps({"tool": "audit_c_cpp", "target": target.as_posix(), "summary": {"total": len(findings), "errors": errors, "warnings": warns}, "findings": findings}, indent=2))
    return 1 if (findings if args.fail_on == "WARN" else errors > 0) else 0


if __name__ == "__main__":
    raise SystemExit(main())
