# /// script
# requires-python = ">=3.11"
# dependencies = []
# ///
"""Static gate scanner for F# 8/9/10 (.NET <= 10) projects, FsToolkit CEs, and Giraffe.

Checks FSH001-FSH008:
  FSH001: Post-.NET 10 preview TFM (major >= 11) or runtime-async preview flag
  FSH002: Unchecked.defaultof<...> outside byref/out interop wrapper
  FSH003: Untimeouted Giraffe routex or Regex(...) without NonBacktracking
  FSH004: Unchecked Nullable range .Value or ShortGuid.toGuid
  FSH005: Missing WarningLevel=5, TreatWarningsAsErrors, FS0052, or Nullable=enable
  FSH006: Non-inline CE Bind/Return combinator missing [<InlineIfLambda>]
  FSH007: O(N^2) list concat (errs @) or EndpointRouting MakeTuple under PublishAot
  FSH008: Option.ofObj on generic boundary, ctx.GetService<>, or raw Accept echo

Read-only: never invokes dotnet, MSBuild, or compiled assemblies.
Exit codes: 0 = pass, 1 = findings reported, 2 = usage/input error.
"""
from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

SKIP_DIRS = {".git", "bin", "obj", "node_modules", ".temp", ".vs", "__pycache__", ".venv", "venv"}
FS_SUFFIXES = {".fs", ".fsi", ".fsx"}
PROJ_SUFFIXES = {".fsproj", ".props", ".targets"}

POST_NET10_TFM = re.compile(r"\bnet(?:1[1-9]|[2-9]\d)\.0\b|\bruntime-async\b", re.IGNORECASE)
UNCHECKED_DEFAULT = re.compile(r"\bUnchecked\.defaultof\s*<")
BYREF_CTX = re.compile(r"\b(?:byref|outref|mutable\s+\w+\s*=\s*Unchecked\.defaultof)\b")
ROUTEX_CALL = re.compile(r"\broutex\s+\"")
REGEX_CTOR = re.compile(r"\bRegex\s*\(")
REGEX_SAFE = re.compile(r"\b(?:NonBacktracking|matchTimeout|TimeSpan\.From)\b")
NULLABLE_VAL = re.compile(r"\b(?:range\.To|range\.From|To|From)\.Value\b")
HAS_VALUE_GUARD = re.compile(r"\bHasValue\b")
SHORT_GUID = re.compile(r"\bShortGuid\.toGuid\b")
TRY_PARSE_GUARD = re.compile(r"\b(?:TryParse|tryToGuid)\b")
CE_MEMBER = re.compile(r"\bmember\s+(?:_\.|this\.|x\.)?(?:Bind|Return)\s*\(")
INLINE_ATTR = re.compile(r"\bmember\s+inline\b|InlineIfLambda")
ERRS_CONCAT = re.compile(r"\b(?:errs|errors)\w*\s*@\s*\w+")
MAKE_TUPLE = re.compile(r"\b(?:MakeTupleType|MakeTuple)\b")
OPTION_OF_OBJ = re.compile(r"\bOption\.ofObj\b")
CTX_GET_SERVICE = re.compile(r"\bctx\.GetService\s*<")
ACCEPT_ECHO = re.compile(r"""(?:406|NotAcceptable)[^\n]*Accept|Accept[^\n]*(?:text|setBodyFromString)""", re.IGNORECASE)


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


def _collect_props_text(target: Path) -> str:
    chunks: list[str] = []
    for name in ("Directory.Build.props", "Directory.Build.targets"):
        for p in target.rglob(name):
            rel = p.relative_to(target)
            if any(part in SKIP_DIRS for part in rel.parts):
                continue
            try:
                chunks.append(p.read_text(encoding="utf-8-sig", errors="replace"))
            except OSError:
                pass
    return "\n".join(chunks)


def scan_dir(target: Path, disabled: set[str]) -> list[dict[str, object]]:
    findings: list[dict[str, object]] = []

    def emit(rule: str, severity: str, rel: str, line: int, message: str) -> None:
        if rule not in disabled:
            findings.append({"rule": rule, "severity": severity, "file": rel, "line": line, "message": message})

    props_text = _collect_props_text(target)
    global_aot = bool(re.search(r"<PublishAot>\s*true\s*</PublishAot>", props_text, re.IGNORECASE))

    for path in sorted(target.rglob("*")):
        rel_path = path.relative_to(target)
        if any(part in SKIP_DIRS for part in rel_path.parts) or not path.is_file():
            continue
        suffix = path.suffix.lower()
        if suffix not in FS_SUFFIXES and suffix not in PROJ_SUFFIXES:
            continue
        try:
            text = path.read_text(encoding="utf-8-sig", errors="replace")
        except OSError as exc:
            print(f"WARN: failed to read {path}: {exc}", file=sys.stderr)
            continue

        rel = rel_path.as_posix()
        lines = text.splitlines()

        if suffix in PROJ_SUFFIXES:
            for idx, line in enumerate(lines, start=1):
                if POST_NET10_TFM.search(line):
                    emit("FSH001", "ERROR", rel, idx, "Post-.NET 10 preview TFM or runtime-async flag violates `.NET 8/9/10` policy.")
            if suffix == ".fsproj":
                merged = props_text + "\n" + text
                missing: list[str] = []
                if not re.search(r"<WarningLevel>\s*5\s*</WarningLevel>", merged):
                    missing.append("WarningLevel=5")
                if not re.search(r"<TreatWarningsAsErrors>\s*true\s*</TreatWarningsAsErrors>", merged, re.IGNORECASE):
                    missing.append("TreatWarningsAsErrors=true")
                if not re.search(r"<WarnOn>[^<]*FS0052[^<]*</WarnOn>", merged):
                    missing.append("WarnOn=FS0052")
                if not re.search(r"<Nullable>\s*enable\s*</Nullable>", merged, re.IGNORECASE):
                    missing.append("Nullable=enable")
                if missing:
                    emit("FSH005", "WARN", rel, 1, f"F# project missing recommended flags: {', '.join(missing)}.")
                if re.search(r"<PublishAot>\s*true\s*</PublishAot>", text, re.IGNORECASE):
                    global_aot = True
            continue

        has_hasvalue = bool(HAS_VALUE_GUARD.search(text))
        has_tryparse = bool(TRY_PARSE_GUARD.search(text))
        is_ce_file = path.stem.lower().endswith(("ce", "builder"))

        for idx, line in enumerate(lines, start=1):
            stripped = line.lstrip()
            if stripped.startswith("//"):
                continue
            if UNCHECKED_DEFAULT.search(line) and not BYREF_CTX.search(line):
                emit("FSH002", "ERROR", rel, idx, "`Unchecked.defaultof<...>` outside `byref`/`out` interop risks leaking `null` into domain types.")
            if ROUTEX_CALL.search(line) and not REGEX_SAFE.search(line):
                emit("FSH003", "ERROR", rel, idx, "Giraffe `routex` regex lacks timeout or `NonBacktracking` protection (ReDoS risk).")
            if REGEX_CTOR.search(line) and not REGEX_SAFE.search(line):
                emit("FSH003", "ERROR", rel, idx, "`Regex(...)` constructed without explicit timeout or `RegexOptions.NonBacktracking`.")
            if NULLABLE_VAL.search(line) and not has_hasvalue:
                emit("FSH004", "ERROR", rel, idx, "Unchecked `Nullable` `.Value` access on range endpoint; pattern-match `HasValue` first.")
            if SHORT_GUID.search(line) and not has_tryparse:
                emit("FSH004", "ERROR", rel, idx, "Unchecked `ShortGuid.toGuid` throws on malformed base64url inputs; use `tryToGuid`/`TryParse`.")
            if is_ce_file and CE_MEMBER.search(line) and not INLINE_ATTR.search(line):
                next_line = lines[idx] if idx < len(lines) else ""
                if "InlineIfLambda" not in next_line:
                    emit("FSH006", "WARN", rel, idx, "Custom CE `Bind`/`Return` should be `member inline` with `[<InlineIfLambda>]` to avoid closure allocations.")
            if ERRS_CONCAT.search(line):
                emit("FSH007", "WARN", rel, idx, "List concatenation (`errs @ ...`) inside validation can degrade to O(N^2); accumulate with `ResizeArray` for large batches.")
            if MAKE_TUPLE.search(line) and global_aot:
                emit("FSH007", "WARN", rel, idx, "`MakeTuple`/`MakeTupleType` reflection breaks Native AOT trimming; use typed Minimal API delegates.")
            if OPTION_OF_OBJ.search(line):
                emit("FSH008", "WARN", rel, idx, "`Option.ofObj` requires `'T : null`; prefer `Option.ofNull` at reflection/JSON/C# boundaries.")
            if CTX_GET_SERVICE.search(line):
                emit("FSH008", "WARN", rel, idx, "`ctx.GetService<T>()` defers DI failures to request time; inject dependencies at startup.")
            if ACCEPT_ECHO.search(line):
                emit("FSH008", "WARN", rel, idx, "Potential raw `Accept` header echo in HTTP error body; emit fixed canonical error messages.")

    return findings


def main() -> int:
    parser = argparse.ArgumentParser(description="Static scanner for F# 8/9/10 (.NET <= 10) engineering gates.")
    parser.add_argument("target_dir", help="Path to target F# repository or source directory.")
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
    print(json.dumps({"tool": "audit_fsharp_dotnet", "target": target.as_posix(), "summary": {"total": len(findings), "errors": errors, "warnings": warns}, "findings": findings}, indent=2))
    return 1 if (findings if args.fail_on == "WARN" else errors > 0) else 0


if __name__ == "__main__":
    raise SystemExit(main())
