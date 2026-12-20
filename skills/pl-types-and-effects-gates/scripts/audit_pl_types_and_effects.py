# /// script
# requires-python = ">=3.11"
# dependencies = []
# ///
"""Static gate scanner for type-system, inference, effect-row, and nominal-numeric hygiene.

Checks PLT001-PLT008:
  PLT001: Panicking borrow_mut() on union-find TypeVar cells
  PLT002: Floating-point math/branching inside replayed durable workflow orchestrators
  PLT003: Bare FP8 byte aliases or implicit E4M3FN <-> E4M3FNUZ mixing
  PLT004: Level-free generalise/generalize without Remy level or top-level guard
  PLT005: unify/link helper missing occurs check or synonym expansion
  PLT006: subsume/skolem check missing escape check
  PLT007: Row-unification forwarding duplicate closure flags (closed2, closed2)
  PLT008: Speculative inference without rollback trail or OP_INHERIT without closed-world guard

Read-only: never compiles or executes inspected code.
Exit codes: 0 = pass, 1 = findings reported, 2 = usage/input error.
"""
from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

SKIP_DIRS = {".git", "bin", "obj", "node_modules", ".temp", ".vs", "__pycache__", ".venv", "venv", "target"}
SOURCE_SUFFIXES = {".rs", ".hs", ".gleam", ".kk", ".ts", ".cs", ".fs", ".py", ".go", ".java", ".kt", ".scala", ".c", ".h", ".cpp", ".hpp"}

TYPEVAR_CTX = re.compile(r"\b(?:TypeVar|TyVar|compress|follow|union_find|unify)\b")
BORROW_MUT = re.compile(r"(?<!try_)\.borrow_mut\s*\(")
WORKFLOW_HINT = re.compile(r"\b(?:Orchestrator|WorkflowContext|WorkflowMethod|DurableTask|EventSourcedWorkflow|DurableWorkflow)\b")
FP_IN_WORKFLOW = re.compile(
    r"(?:\bMath\.(?:Exp|Pow|Log|Sin|Cos|FusedMultiplyAdd)\b|\b(?:fma|ffast-math)\b|if\s*\([^)]*(?:0\.\d+|\d+\.\d+[fFdD]?|score|float|double|f32|f64)[^)]*[<>]=?)",
    re.IGNORECASE,
)
FP8_ALIAS = re.compile(
    r"\b(?:type\s+[A-Za-z0-9_]*fp8[A-Za-z0-9_]*\s*=\s*(?:u8|uint8_t|byte|bytes|i8)|using\s+[A-Za-z0-9_]*fp8[A-Za-z0-9_]*\s*=\s*(?:uint8_t|byte|unsigned\s+char))",
    re.IGNORECASE,
)
FP8_MIX = re.compile(r"\bimpl\s+From\s*<\s*F8E4M3Fn\s*>\s+for\s+F8E4M3Fnuz\b|\bimplicit\s+operator\s+F8E4M3Fnuz\b")
GENERALISE_DEF = re.compile(r"\b(?:fn|def|let|func)\s+(generalise|generalize)\b|\b(generalise|generalize)\s*::")
LEVEL_GUARD = re.compile(r"\b(?:[a-z_]*level[a-z_]*|lvl|remy|top_level|topLevel|is_top_level)\b", re.IGNORECASE)
UNIFY_LINK_DEF = re.compile(r"\b(?:fn|def|func)\s+(?:unify_var|link_var|bind_var)\b|\b(unifyVar|linkVar|bindVar)\b")
OCCURS_GUARD = re.compile(r"\b(?:occurs|occurs_check|occursCheck|expand_syn|expandSyn)\b")
SUBSUME_DEF = re.compile(r"\b(?:fn|def|func)\s+subsume\b|\bsubsume\s*::")
ESCAPE_GUARD = re.compile(r"\b(?:escape|skolem_escape|skolemEscape|free_tv|freeVars|ftv)\b")
DUP_CLOSED_PAIR = re.compile(r"\(\s*(closed[12])\s*,\s*\1\s*\)")
SPECULATIVE_HINT = re.compile(r"\bspeculat(?:ive|e)\b", re.IGNORECASE)
ROLLBACK_HINT = re.compile(r"\b(?:trail|undo|rollback|snapshot_links|restore_links)\b", re.IGNORECASE)
OP_INHERIT = re.compile(r"\bOP_INHERIT\b")
CLOSED_WORLD = re.compile(r"\b(?:closed_world|closedWorld|immutable_class|sealed)\b", re.IGNORECASE)


def _is_comment(line: str, suffix: str) -> bool:
    s = line.lstrip()
    if suffix in (".py", ".gleam"):
        return s.startswith("#") or s.startswith("//")
    if suffix == ".hs":
        return s.startswith("--")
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
        has_typevar = bool(TYPEVAR_CTX.search(text))
        has_workflow = bool(WORKFLOW_HINT.search(text))

        for idx, line in enumerate(lines, start=1):
            if _is_comment(line, suffix):
                continue
            if has_typevar and BORROW_MUT.search(line):
                emit("PLT001", "ERROR", rel, idx, "Unchecked `.borrow_mut()` in TypeVar/union-find code can panic on re-entrant borrows; use `try_borrow_mut()`.")
            if has_workflow and FP_IN_WORKFLOW.search(line):
                emit("PLT002", "ERROR", rel, idx, "Floating-point math or threshold branch inside durable workflow orchestrator risks replay non-determinism; move to Activity or use integer/fixed-point units.")
            if FP8_ALIAS.search(line) or FP8_MIX.search(line):
                emit("PLT003", "ERROR", rel, idx, "Bare FP8 byte alias or implicit E4M3FN/E4M3FNUZ conversion; use distinct nominal wrappers and explicit rounding-named conversion.")
            if DUP_CLOSED_PAIR.search(line) and "row" in text.lower():
                emit("PLT007", "WARN", rel, idx, "Duplicate row-closure flag pair forwarded during effect-row unification; preserve `(closed1, closed2)`.")
            if OP_INHERIT.search(line) and not CLOSED_WORLD.search(text):
                emit("PLT008", "WARN", rel, idx, "`OP_INHERIT` copy-down used without explicit closed-world immutable class guard.")

        for m in GENERALISE_DEF.finditer(text):
            window = text[m.start() : m.start() + 900]
            if not LEVEL_GUARD.search(window):
                emit("PLT004", "WARN", rel, _line_no(text, m.start()), "`generalise` helper lacks Remy level or top-level guard; risk of unsound local quantification.")

        for m in UNIFY_LINK_DEF.finditer(text):
            window = text[m.start() : m.start() + 900]
            if not OCCURS_GUARD.search(window):
                emit("PLT005", "WARN", rel, _line_no(text, m.start()), "Unification variable-binding helper lacks occurs check or synonym expansion.")

        for m in SUBSUME_DEF.finditer(text):
            window = text[m.start() : m.start() + 1200]
            if "skolem" in window.lower() and not ESCAPE_GUARD.search(window):
                emit("PLT006", "WARN", rel, _line_no(text, m.start()), "`subsume` introduces skolem variables without a visible skolem escape check.")

        spec_m = SPECULATIVE_HINT.search(text)
        if spec_m and ("unify" in text.lower() or "diagnos" in text.lower()) and not ROLLBACK_HINT.search(text):
            emit("PLT008", "WARN", rel, _line_no(text, spec_m.start()), "Speculative inference detected without a union-find rollback trail; prefer bidirectional check/synth modes.")

    return findings


def main() -> int:
    parser = argparse.ArgumentParser(description="Static scanner for PL type-system, effect-row, and nominal-numeric gates.")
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
    print(json.dumps({"tool": "audit_pl_types_and_effects", "target": target.as_posix(), "summary": {"total": len(findings), "errors": errors, "warnings": warns}, "findings": findings}, indent=2))
    return 1 if (findings if args.fail_on == "WARN" else errors > 0) else 0


if __name__ == "__main__":
    raise SystemExit(main())
