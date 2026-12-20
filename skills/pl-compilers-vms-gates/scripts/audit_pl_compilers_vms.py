# /// script
# requires-python = ">=3.11"
# dependencies = []
# ///
"""Static gate scanner for compute-graph IRs, e-graphs, aegraphs, and bytecode VMs.

Checks PLC001-PLC008:
  PLC001: Unbounded saturate schedule without iteration/node/time budget
  PLC002: Wrapping Cost addition in extractor logic
  PLC003: Uncanonicalized NaN-boxing bit packing from raw float bits
  PLC004: Unmasked register-bank indexing or bytecode loader without verifier
  PLC005: POSIX-only signal.alarm / SIGALRM compile or autotune timeout
  PLC006: Float constant folding missing is_nan guard or default fast-math/reassoc
  PLC007: Untyped Python hash-cons key collapsing True/1/-0.0/NaN
  PLC008: Single-axis purity check lacking speculatability or fixed global CallFrame stack

Read-only: never builds, loads, or executes inspected compilers or bytecode.
Exit codes: 0 = pass, 1 = findings reported, 2 = usage/input error.
"""
from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

SKIP_DIRS = {".git", "bin", "obj", "node_modules", ".temp", ".vs", "__pycache__", ".venv", "venv", "target"}
SOURCE_SUFFIXES = {".rs", ".c", ".h", ".cc", ".cpp", ".hpp", ".py", ".cs", ".mlir", ".isle", ".egg"}

SATURATE_UNBOUNDED = re.compile(r"(?:ResolvedSchedule::Saturate|\(\s*saturate\b)")
SATURATE_BUDGET = re.compile(r"\b(?:iter_limit|node_limit|time_limit|with_iter_limit|with_node_limit|BackoffScheduler|StopReason)\b|\(\s*repeat\s+\d+")
COST_WRAP = re.compile(r"\bCost\b[^\n]*wrapping_add\s*\(|self\.0\s*\+\s*other\.0")
COST_SAT_GUARD = re.compile(r"\b(?:saturating_add|MAX_FINITE)\b")
NAN_BOX_PACK = re.compile(r"\b(?:QNAN|QUIET_NAN)\s*\|\s*(?:TAG_|SIGN_BIT|OBJ_|NIL_|TRUE_|FALSE_|ptr|bits)")
NAN_CANON_GUARD = re.compile(r"\b(?:is_nan|isnan|canonicalize|canonical_nan|CANON_QNAN|Double\.IsNaN)\b", re.IGNORECASE)
REG_INDEX = re.compile(r"\b(?:regs|registers|reg_bank)\s*\[\s*([A-Za-z_][A-Za-z0-9_]*)\s*\]")
MASK_HINT = re.compile(r"&\s*(?:[A-Z0-9_]*MASK|0x[0-9a-fA-F]+)")
BYTECODE_LOAD = re.compile(r"\b(?:fn|def|static|int)\s+(?:load_bytecode|exec_bytecode|vm_load_module)\b")
VERIFIER_HINT = re.compile(r"\b(?:verify|verifier|validate_module|check_bounds)\b", re.IGNORECASE)
SIGALRM_TIMEOUT = re.compile(r"\b(?:signal\.alarm|SIGALRM)\b")
FOLD_FLOAT = re.compile(r"\b(?:try_fold_f(?:32|64)|fold_float|const_fold_fp)\b")
FAST_MATH_FLAG = re.compile(r"(?:-ffast-math|\bfast_math\s*=\s*(?:true|True)\b|\ballow_reassoc\s*=\s*(?:true|True)\b)")
HASHCONS_DICT = re.compile(r"\b(?:_memo|hashcons|intern_table)\s*\[[^\]]*\]\s*=|\bkey\s*=\s*\(\s*op\s*,\s*dtype\s*,\s*srcs?\s*,\s*arg\s*\)")
LITERAL_KEY_GUARD = re.compile(r"\b(?:literal_key|struct\.pack|f64_bits|math\.isnan|isinstance\s*\([^,]+,\s*bool\))")
PURE_SINGLE_AXIS = re.compile(r"\b(?:fn|def|bool)\s+(?:is_pure_for_hoist|can_hoist|is_hoistable)\b")
SPECULAT_GUARD = re.compile(r"\b(?:speculat\w*|may_trap|no_trap|notrap)\b", re.IGNORECASE)
GLOBAL_FRAMES = re.compile(r"\bCallFrame\s+frames\s*\[\s*\w+\s*\]\s*;")


def _is_comment(line: str, suffix: str) -> bool:
    s = line.lstrip()
    if suffix in (".py", ".egg"):
        return s.startswith("#")
    if suffix in (".mlir", ".isle"):
        return s.startswith("//") or s.startswith(";")
    return s.startswith("//") or s.startswith("/*") or s.startswith("*")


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
        has_sat_budget = bool(SATURATE_BUDGET.search(text))
        has_cost_sat = bool(COST_SAT_GUARD.search(text))
        has_nan_canon = bool(NAN_CANON_GUARD.search(text))
        has_literal_guard = bool(LITERAL_KEY_GUARD.search(text))

        for idx, line in enumerate(lines, start=1):
            if _is_comment(line, suffix):
                continue
            if SATURATE_UNBOUNDED.search(line) and not has_sat_budget:
                emit("PLC001", "ERROR", rel, idx, "Unbounded `saturate` schedule without iteration/node/time budget; use `(repeat N ...)` or `Runner` limits.")
            if COST_WRAP.search(line) and not has_cost_sat:
                emit("PLC002", "ERROR", rel, idx, "Wrapping `Cost` arithmetic can invert extraction order; use `saturating_add` clamped below `MAX_FINITE`.")
            if NAN_BOX_PACK.search(line) and not has_nan_canon:
                emit("PLC003", "ERROR", rel, idx, "NaN-boxing tag pack without quiet-NaN canonicalization guard; untrusted NaN payloads can spoof tags/pointers.")
            rm = REG_INDEX.search(line)
            if rm and not MASK_HINT.search(line):
                emit("PLC004", "ERROR", rel, idx, f"Register bank access `{rm.group(0)}` is unmasked; apply `& REG_BANK_MASK` defense-in-depth at dispatch.")
            if SIGALRM_TIMEOUT.search(line):
                emit("PLC005", "ERROR", rel, idx, "POSIX-only `signal.alarm`/`SIGALRM` timeout silently disables compile timeouts on Windows; use portable watchdog timers.")
            if FAST_MATH_FLAG.search(line):
                emit("PLC006", "WARN", rel, idx, "Fast-math/float-reassociation enabled by default; scope strictly to opt-in numeric regions.")
            if HASHCONS_DICT.search(line) and not has_literal_guard and suffix == ".py":
                emit("PLC007", "WARN", rel, idx, "Untyped hash-cons key may alias `True == 1`, `1 == 1.0`, or `-0.0 == +0.0`; include type tag and IEEE bit pattern.")
            if GLOBAL_FRAMES.search(line):
                emit("PLC008", "WARN", rel, idx, "Fixed `CallFrame frames[...]` prevents concurrent coroutines; prefer per-coroutine frame stacks.")

        for m in BYTECODE_LOAD.finditer(text):
            if not VERIFIER_HINT.search(text):
                emit("PLC004", "ERROR", rel, _line_no(text, m.start()), "Bytecode loader/dispatcher lacks a visible load-time verifier.")

        for m in FOLD_FLOAT.finditer(text):
            window = text[m.start() : m.start() + 700]
            if not re.search(r"\b(?:is_nan|isnan|IsNaN)\b", window):
                emit("PLC006", "WARN", rel, _line_no(text, m.start()), "Float constant folding helper lacks `is_nan` guard; host NaN payload may differ from target.")

        for m in PURE_SINGLE_AXIS.finditer(text):
            window = text[m.start() : m.start() + 700]
            if not SPECULAT_GUARD.search(window):
                emit("PLC008", "WARN", rel, _line_no(text, m.start()), "Hoisting purity predicate ignores speculatability/trap axis; separate memory effects from traps.")

    return findings


def main() -> int:
    parser = argparse.ArgumentParser(description="Static scanner for compiler IR, e-graph, and bytecode VM gates.")
    parser.add_argument("target_dir", help="Path to target source directory.")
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
    print(json.dumps({"tool": "audit_pl_compilers_vms", "target": target.as_posix(), "summary": {"total": len(findings), "errors": errors, "warnings": warns}, "findings": findings}, indent=2))
    return 1 if (findings if args.fail_on == "WARN" else errors > 0) else 0


if __name__ == "__main__":
    raise SystemExit(main())
