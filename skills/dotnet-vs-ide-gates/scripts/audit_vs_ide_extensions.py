# /// script
# requires-python = ">=3.11"
# dependencies = []
# ///
"""Static gate scanner for Visual Studio IDE (Pro/Community/Enterprise) C# extensions.

Checks VSE001-VSE008 (strictly Visual Studio IDE C# -- zero VS Code):
  VSE001: Post-.NET 10 preview TFM (major >= 11) in .csproj/.props
  VSE002: UI-thread blocking .Result/.Wait()/.GetAwaiter().GetResult() or async void
  VSE003: Synchronous ': Package' or AsyncPackage missing AllowsBackgroundLoading = true
  VSE004: Eager [ProvideAutoLoad(...NoSolution_string...)]
  VSE005: DialogPage or BaseOptionPage<T> subclass missing [ComVisible(true)]
  VSE006: GetServiceAsync() missing null check / Assumes.NotNull
  VSE007: Fire-and-forget RunAsync missing .FileAndForget() or EnvDTE missing SwitchToMainThreadAsync
  VSE008: .csproj missing VSTHRD / VSSDK / CVST analyzer package references

Read-only: never invokes dotnet, MSBuild, or devenv.exe.
Exit codes: 0 = pass, 1 = findings reported, 2 = usage/input error.
"""
from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

SKIP_DIRS = {".git", "bin", "obj", ".vs", "node_modules", ".temp", "__pycache__", ".venv", "venv"}
SCAN_SUFFIXES = {".cs", ".csproj", ".props"}

POST_NET10 = re.compile(r"\bnet(?:1[1-9]|[2-9]\d)\.0\b", re.IGNORECASE)
SYNC_BLOCK = re.compile(r"(?:\.Result\b|\.Wait\s*\(|\.GetAwaiter\s*\(\s*\)\.GetResult\s*\(|\basync\s+void\s+\w+\s*\()")
SYNC_PACKAGE = re.compile(r"\bclass\s+\w+\s*:\s*Package\b")
ASYNC_PACKAGE = re.compile(r"\bclass\s+\w+\s*:\s*AsyncPackage\b")
ALLOWS_BG = re.compile(r"\bAllowsBackgroundLoading\s*=\s*true\b")
EAGER_AUTOLOAD = re.compile(r"ProvideAutoLoad\s*\([^)]*(?:NoSolution_string|NoSolution\b)")
DIALOG_PAGE = re.compile(r"\bclass\s+\w+\s*:\s*(?:DialogPage|BaseOptionPage\s*<[^>]+>)\b")
COM_VISIBLE = re.compile(r"ComVisible\s*\(\s*true\s*\)")
GET_SERVICE_ASYNC = re.compile(r"\bGetServiceAsync\s*(?:<[^>]+>)?\s*\(")
NULL_GUARD = re.compile(r"\b(?:Assumes\.NotNull|is\s+null|==\s*null|!=\s*null|ArgumentNullException\.ThrowIfNull)\b")
RUN_ASYNC = re.compile(r"\b(?:JoinableTaskFactory\.RunAsync|Task\.Run)\s*\(")
FILE_AND_FORGET = re.compile(r"\.FileAndForget\s*\(")
UI_COM_CALL = re.compile(r"\b(?:EnvDTE|DTE2|UpdateStatusBar)\b")
SWITCH_MAIN = re.compile(r"\bSwitchToMainThreadAsync\b")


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

    props_text = ""
    for p in target.rglob("Directory.Build.props"):
        if any(part in SKIP_DIRS for part in p.relative_to(target).parts):
            continue
        try:
            props_text += "\n" + p.read_text(encoding="utf-8-sig", errors="replace")
        except OSError:
            pass

    for path in sorted(target.rglob("*")):
        rel_path = path.relative_to(target)
        if any(part in SKIP_DIRS for part in rel_path.parts) or not path.is_file():
            continue
        suffix = path.suffix.lower()
        if suffix not in SCAN_SUFFIXES:
            continue
        try:
            text = path.read_text(encoding="utf-8-sig", errors="replace")
        except OSError as exc:
            print(f"WARN: failed to read {path}: {exc}", file=sys.stderr)
            continue

        rel = rel_path.as_posix()
        lines = text.splitlines()

        if suffix in (".csproj", ".props"):
            for idx, line in enumerate(lines, start=1):
                if POST_NET10.search(line):
                    emit("VSE001", "ERROR", rel, idx, "Post-.NET 10 preview TFM violates `.NET 8/9/10` policy.")
            if suffix == ".csproj":
                merged = props_text + "\n" + text
                missing: list[str] = []
                if "Microsoft.VisualStudio.Threading.Analyzers" not in merged:
                    missing.append("Threading.Analyzers")
                if "Microsoft.VisualStudio.SDK.Analyzers" not in merged:
                    missing.append("SDK.Analyzers")
                if "Community.VisualStudio.Toolkit.Analyzers" not in merged and "VisualStudio.Extensibility" not in merged:
                    missing.append("CVST.Analyzers")
                if missing:
                    emit("VSE008", "WARN", rel, 1, f"VS IDE extension project missing analyzers: {', '.join(missing)}.")
            continue

        has_switch_main = bool(SWITCH_MAIN.search(text))

        for idx, line in enumerate(lines, start=1):
            if line.lstrip().startswith("//"):
                continue
            if SYNC_BLOCK.search(line):
                emit("VSE002", "ERROR", rel, idx, "UI-thread blocking call (`.Result`/`.Wait()`/`GetAwaiter().GetResult()`/`async void`) risks VS hang or `JTF` deadlock (`VSTHRD002`/`100`).")
            if SYNC_PACKAGE.search(line):
                emit("VSE003", "ERROR", rel, idx, "Synchronous `Package` base class blocks VS UI thread (`VSSDK001`); migrate to `AsyncPackage`.")
            if EAGER_AUTOLOAD.search(line):
                emit("VSE004", "ERROR", rel, idx, "Eager `[ProvideAutoLoad(NoSolution)]` slows VS startup globally (`VSSDK004`/`010`); use narrow `UIContextRules`.")
            if UI_COM_CALL.search(line) and not has_switch_main and "using EnvDTE" not in line:
                emit("VSE007", "WARN", rel, idx, "COM/UI/`EnvDTE` access without `SwitchToMainThreadAsync` risks wrong-thread failures (`VSTHRD010`).")

        for m in ASYNC_PACKAGE.finditer(text):
            head = text[max(0, m.start() - 350) : m.start()]
            if not ALLOWS_BG.search(head):
                emit("VSE003", "ERROR", rel, _line_no(text, m.start()), "`AsyncPackage` omits `AllowsBackgroundLoading = true` (`VSSDK002`/`004`).")

        for m in DIALOG_PAGE.finditer(text):
            head = text[max(0, m.start() - 250) : m.start()]
            if not COM_VISIBLE.search(head):
                emit("VSE005", "ERROR", rel, _line_no(text, m.start()), "`DialogPage`/`BaseOptionPage<T>` subclass omits `[ComVisible(true)]` (`CVST002`).")

        for m in GET_SERVICE_ASYNC.finditer(text):
            window = text[m.start() : m.start() + 300]
            if not NULL_GUARD.search(window):
                emit("VSE006", "WARN", rel, _line_no(text, m.start()), "`GetServiceAsync` result lacks null check / `Assumes.NotNull` (`VSSDK006`).")

        for m in RUN_ASYNC.finditer(text):
            line_start = text.rfind("\n", 0, m.start()) + 1
            prefix = text[line_start : m.start()]
            window = text[m.start() : m.start() + 250]
            if "await " not in prefix and "return " not in prefix and "=" not in prefix and not FILE_AND_FORGET.search(window):
                emit("VSE007", "WARN", rel, _line_no(text, m.start()), "Fire-and-forget `RunAsync`/`Task.Run` lacks `.FileAndForget(...)` telemetry guard (`VSSDK007`).")

    return findings


def main() -> int:
    parser = argparse.ArgumentParser(description="Static scanner for Visual Studio IDE (Pro/Community/Enterprise) C# extensions.")
    parser.add_argument("target_dir", help="Path to target VS IDE extension directory.")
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
    print(json.dumps({"tool": "audit_vs_ide_extensions", "target": target.as_posix(), "summary": {"total": len(findings), "errors": errors, "warnings": warns}, "findings": findings}, indent=2))
    return 1 if (findings if args.fail_on == "WARN" else errors > 0) else 0


if __name__ == "__main__":
    raise SystemExit(main())
