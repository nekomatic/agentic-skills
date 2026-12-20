# /// script
# requires-python = ">=3.11"
# dependencies = []
# ///
"""Static gate scanner for Python 3.12+, Pydantic v2, Ruff CI, and asyncio hygiene.

Checks PYE001-PYE008:
  PYE001: eval(), exec(), pickle.loads(), or subprocess(..., shell=True)
  PYE002: Untrusted model_construct() or permissive BaseModel ConfigDict
  PYE003: Mutable parameter defaults (B006) or mutable class attributes (RUF012)
  PYE004: Decimal(float_literal) (RUF032) or AllowInfNan(True)
  PYE005: Unattended ruff --unsafe-fixes in CI/scripts/configs
  PYE006: Bare asyncio.create_task() (RUF006) or blocking sync calls in async def
  PYE007: Mixed PEP 695 [T] + Generic[T] (RUF053) or exact float equality (RUF069)
  PYE008: Function-local TypeAdapter() or @dataclass missing frozen=True, slots=True

Read-only: uses stdlib ast.parse only; never imports or executes target code.
Exit codes: 0 = pass, 1 = findings reported, 2 = usage/input error.
"""
from __future__ import annotations

import argparse
import ast
import json
import re
import sys
from pathlib import Path

SKIP_DIRS = {".git", ".venv", "venv", "node_modules", ".temp", "__pycache__", ".mypy_cache", ".ruff_cache"}
CI_SUFFIXES = {".yml", ".yaml", ".sh", ".ps1", ".toml"}

UNSAFE_FIXES = re.compile(r"\bruff\b[^\n]*--unsafe-fixes\b")
ALLOW_INF_NAN_TRUE = re.compile(r"\bAllowInfNan\s*\(\s*True\s*\)")
SYNC_BLOCKING_CALLS = {"time.sleep", "subprocess.run", "subprocess.call", "subprocess.check_output"}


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


def _call_name(node: ast.Call) -> str:
    if isinstance(node.func, ast.Name):
        return node.func.id
    if isinstance(node.func, ast.Attribute):
        parts: list[str] = [node.func.attr]
        cur: ast.AST = node.func.value
        while isinstance(cur, ast.Attribute):
            parts.append(cur.attr)
            cur = cur.value
        if isinstance(cur, ast.Name):
            parts.append(cur.id)
        return ".".join(reversed(parts))
    return ""


def _is_mutable_expr(node: ast.AST) -> bool:
    return isinstance(node, (ast.List, ast.Dict, ast.Set))


def _scan_python_ast(rel: str, text: str, emit) -> None:
    try:
        tree = ast.parse(text, filename=rel)
    except SyntaxError:
        return

    # Track BaseModel subclasses to see if any strict parent exists in file
    strict_base_names: set[str] = set()
    for node in ast.walk(tree):
        if isinstance(node, ast.ClassDef):
            for stmt in node.body:
                if isinstance(stmt, ast.Assign) and any(isinstance(t, ast.Name) and t.id == "model_config" for t in stmt.targets):
                    seg = ast.unparse(stmt.value)
                    if all(k in seg for k in ("extra='forbid'", "frozen=True", "strict=True", "hide_input_in_errors=True")):
                        strict_base_names.add(node.name)

    def walk_body(nodes: list[ast.stmt], in_async: bool, in_func: bool) -> None:
        for node in nodes:
            if isinstance(node, ast.ClassDef):
                base_names = {b.id for b in node.bases if isinstance(b, ast.Name)}
                base_names |= {b.value.id for b in node.bases if isinstance(b, ast.Subscript) and isinstance(b.value, ast.Name)}

                # PYE007: RUF053 mixed PEP 695 type_params + Generic[T]
                if getattr(node, "type_params", None) and "Generic" in base_names:
                    emit("PYE007", "WARN", rel, node.lineno, f"Class `{node.name}` mixes PEP 695 type parameters with `Generic[T]` (`RUF053`).")

                # PYE002: BaseModel missing hardened ConfigDict
                if "BaseModel" in base_names and not (base_names & strict_base_names):
                    has_cfg = False
                    cfg_ok = False
                    for stmt in node.body:
                        if isinstance(stmt, ast.Assign) and any(isinstance(t, ast.Name) and t.id == "model_config" for t in stmt.targets):
                            has_cfg = True
                            seg = ast.unparse(stmt.value)
                            cfg_ok = all(k in seg for k in ("extra='forbid'", "frozen=True", "strict=True", "hide_input_in_errors=True"))
                    if not has_cfg or not cfg_ok:
                        emit("PYE002", "ERROR", rel, node.lineno, f"Pydantic model `{node.name}` omits strict `ConfigDict(frozen=True, extra='forbid', strict=True, hide_input_in_errors=True)`.")

                # PYE008: dataclass missing frozen=True, slots=True
                for dec in node.decorator_list:
                    if isinstance(dec, ast.Name) and dec.id == "dataclass":
                        emit("PYE008", "WARN", rel, node.lineno, f"`@dataclass` on `{node.name}` omits `frozen=True, slots=True`.")
                    elif isinstance(dec, ast.Call) and _call_name(dec) == "dataclass":
                        kw = {k.arg: k.value for k in dec.keywords if k.arg}
                        frozen_ok = isinstance(kw.get("frozen"), ast.Constant) and kw["frozen"].value is True
                        slots_ok = isinstance(kw.get("slots"), ast.Constant) and kw["slots"].value is True
                        if not (frozen_ok and slots_ok):
                            emit("PYE008", "WARN", rel, node.lineno, f"`@dataclass` on `{node.name}` should set `frozen=True, slots=True`.")

                # PYE003: RUF012 mutable class attribute without ClassVar/default_factory
                if "BaseModel" not in base_names and not (base_names & strict_base_names):
                    for stmt in node.body:
                        if isinstance(stmt, ast.AnnAssign) and stmt.value is not None and _is_mutable_expr(stmt.value):
                            ann_str = ast.unparse(stmt.annotation)
                            if "ClassVar" not in ann_str:
                                emit("PYE003", "ERROR", rel, stmt.lineno, f"Mutable class attribute on `{node.name}` without `ClassVar` (`RUF012`).")

                walk_body(node.body, in_async=False, in_func=False)
                continue

            if isinstance(node, (ast.FunctionDef, ast.AsyncFunctionDef)):
                # PYE003: B006 mutable parameter defaults
                for default in list(node.args.defaults) + [d for d in node.args.kw_defaults if d is not None]:
                    if _is_mutable_expr(default):
                        emit("PYE003", "ERROR", rel, default.lineno, f"Mutable default argument in `{node.name}` (`B006`); use `None` sentinel.")
                walk_body(node.body, in_async=isinstance(node, ast.AsyncFunctionDef), in_func=True)
                continue

            if isinstance(node, ast.Expr) and isinstance(node.value, ast.Call):
                cname = _call_name(node.value)
                if cname in ("asyncio.create_task", "create_task"):
                    emit("PYE006", "WARN", rel, node.lineno, "Bare `asyncio.create_task()` drops task reference (`RUF006`); use `asyncio.TaskGroup` or store ref.")

            for sub in ast.walk(node):
                if isinstance(sub, ast.Call):
                    cname = _call_name(sub)
                    if cname in ("eval", "exec", "pickle.loads"):
                        emit("PYE001", "ERROR", rel, sub.lineno, f"Dangerous sink `{cname}()` (`S102`/`S301`/`S307`); use safe parsing/schemas.")
                    elif cname.startswith("subprocess.") and any(k.arg == "shell" and isinstance(k.value, ast.Constant) and k.value.value is True for k in sub.keywords):
                        emit("PYE001", "ERROR", rel, sub.lineno, f"`{cname}(..., shell=True)` (`S602`); pass argument list with `shell=False`.")
                    elif cname.endswith(".model_construct"):
                        src_hint = ast.unparse(sub).lower()
                        if any(tok in src_hint for tok in ("request", "payload", "body", "json", "raw", "user")):
                            emit("PYE002", "ERROR", rel, sub.lineno, "`model_construct()` called on external/untrusted input bypasses `extra='forbid'` and validators.")
                    elif cname in ("Decimal", "decimal.Decimal") and sub.args and isinstance(sub.args[0], ast.Constant) and isinstance(sub.args[0].value, float):
                        emit("PYE004", "ERROR", rel, sub.lineno, "`Decimal(<float>)` captures binary rounding error (`RUF032`); pass a `str` literal.")
                    elif cname in ("TypeAdapter", "pydantic.TypeAdapter") and in_func:
                        emit("PYE008", "WARN", rel, sub.lineno, "`TypeAdapter(...)` constructed inside function/loop rebuilds schema repeatedly; hoist to module scope.")
                    elif in_async and (cname in SYNC_BLOCKING_CALLS or cname.startswith("requests.") or cname == "open"):
                        emit("PYE006", "WARN", rel, sub.lineno, f"Blocking synchronous call `{cname}()` inside `async def` stalls event loop (`ASYNC2xx`).")
                elif isinstance(sub, ast.Compare) and len(sub.ops) == 1 and isinstance(sub.ops[0], ast.Eq) and len(sub.comparators) == 1:
                    if (isinstance(sub.left, ast.Constant) and isinstance(sub.left.value, float)) or (
                        isinstance(sub.comparators[0], ast.Constant) and isinstance(sub.comparators[0].value, float)
                    ):
                        emit("PYE007", "WARN", rel, sub.lineno, "Exact float equality `==` (`RUF069`); use `math.isclose()`.")

    walk_body(tree.body, in_async=False, in_func=False)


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

        if suffix not in (".py", ".pyi") and suffix not in CI_SUFFIXES:
            continue
        try:
            text = path.read_text(encoding="utf-8-sig", errors="replace")
        except OSError as exc:
            print(f"WARN: failed to read {path}: {exc}", file=sys.stderr)
            continue

        for idx, line in enumerate(text.splitlines(), start=1):
            if line.lstrip().startswith("#"):
                continue
            if UNSAFE_FIXES.search(line):
                emit("PYE005", "ERROR", rel, idx, "Unattended `ruff --unsafe-fixes` mutates runtime semantics silently; use safe-only `--fix` in CI.")
            if suffix in (".py", ".pyi") and ALLOW_INF_NAN_TRUE.search(line):
                emit("PYE004", "ERROR", rel, idx, "`AllowInfNan(True)` allows non-finite float ingress; enforce `AllowInfNan(False)`.")

        if suffix == ".py":
            _scan_python_ast(rel, text, emit)

    return findings


def main() -> int:
    parser = argparse.ArgumentParser(description="Static scanner for Python 3.12+, Pydantic v2, Ruff, and asyncio gates.")
    parser.add_argument("target_dir", help="Path to target Python project directory.")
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
    print(json.dumps({"tool": "audit_python_engineering", "target": target.as_posix(), "summary": {"total": len(findings), "errors": errors, "warnings": warns}, "findings": findings}, indent=2))
    return 1 if (findings if args.fail_on == "WARN" else errors > 0) else 0


if __name__ == "__main__":
    raise SystemExit(main())
