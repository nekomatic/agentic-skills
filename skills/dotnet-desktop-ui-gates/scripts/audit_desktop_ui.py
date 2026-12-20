# /// script
# requires-python = ">=3.11"
# dependencies = []
# ///
"""Static gate scanner for .NET desktop UI frameworks (<= .NET 10).

Scans .cs, .manifest, and .csproj files for DUI001-DUI008:
  DUI001: async void (non-event-handler) or .Result/.Wait() in UI/ViewModel files
  DUI002: null! / !. / default! null-forgiving abuse
  DUI003: Insecure PhotinoWindow default options enabled
  DUI004: Legacy SHA1 hash/update fallback or SystemAware DPI manifest
  DUI005: StrongReferenceMessenger without teardown or static event += without -=
  DUI006: AddTransientFromNamespace reflection DI or CompilationProvider cache bust
  DUI007: Mutable { get; set; } on *Dto/*Model/*Record/*Snapshot (excl. observable VMs)
  DUI008: Gratuitous public [sealed] class *ViewModel/*Service/*Helper/*Repository

Read-only: never compiles, launches UI, or executes target repository code.
Exit codes: 0 = pass, 1 = findings reported, 2 = usage/input error.
"""
from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

SKIP_DIRS = {".git", "bin", "obj", "node_modules", ".temp", ".vs"}

ASYNC_VOID = re.compile(r"\basync\s+void\s+\w+\s*\(([^)]*)\)")
SYNC_OVER_ASYNC = re.compile(r"\.(?:Result\b|Wait\s*\()")
NULL_FORGIVING = re.compile(r"\b(?:null|default)!|\b[A-Za-z_]\w*!\.")
PHOTINO_INSECURE = re.compile(
    r"\b(?:SetDevToolsEnabled|SetGrantBrowserPermissions|SetFileSystemAccessEnabled|SetJavascriptClipboardAccessEnabled)\s*\(\s*true\s*\)"
    r"|\b(?:DevToolsEnabled|GrantBrowserPermissions|FileSystemAccess|JavascriptClipboardAccess)\s*=\s*true\b"
)
SHA1_FALLBACK = re.compile(r"\b(?:SHA1|CalculateFileSHA1|VerifySHA1)\b")
SYSTEM_AWARE_DPI = re.compile(r"SystemAware|SetProcessDPIAware\s*\(|<dpiAware>\s*true\s*</dpiAware>", re.IGNORECASE)
STRONG_MESSENGER = re.compile(r"\bStrongReferenceMessenger\b")
EVENT_SUBSCRIBE = re.compile(r"\b[A-Z]\w*\.\w+\s*\+=")
REFLECTION_DI = re.compile(r"\bAddTransientFromNamespace\s*\(|\bAddSingletonFromNamespace\s*\(")
COMPILATION_PROVIDER = re.compile(r"\.CompilationProvider\b")
MUTABLE_DTO = re.compile(
    r"\b(?:class|record)\s+\w*(?:Dto|Model|Record|Snapshot)\b[\s\S]{0,400}\{\s*get;\s*set;\s*\}"
)
PUBLIC_INTERNAL_TYPE = re.compile(
    r"\bpublic\s+(?:sealed\s+|partial\s+)*class\s+(\w*(?:ViewModel|Service|Helper|Repository))\b"
)
XAML_PUBLIC_EXEMPT = re.compile(r"(?:Window|UserControl|Page|Application|Converter)$")


def _line_no(text: str, index: int) -> int:
    return text.count("\n", 0, index) + 1


def _load_disabled_rules(config_path: Path | None) -> set[str]:
    if config_path is None:
        return set()
    if not config_path.exists() or not config_path.is_file():
        print(f"ERROR: config file not found: {config_path}", file=sys.stderr)
        raise SystemExit(2)
    try:
        data = json.loads(config_path.read_text(encoding="utf-8-sig"))
    except (OSError, json.JSONDecodeError) as exc:
        print(f"ERROR: failed to parse config {config_path}: {exc}", file=sys.stderr)
        raise SystemExit(2) from exc
    disabled = data.get("disabledRules", []) if isinstance(data, dict) else []
    return {str(r) for r in disabled}


def scan_dir(target: Path, disabled: set[str]) -> list[dict[str, object]]:
    findings: list[dict[str, object]] = []

    def emit(rule: str, severity: str, rel: str, line: int, message: str) -> None:
        if rule in disabled:
            return
        findings.append(
            {
                "rule": rule,
                "severity": severity,
                "file": rel,
                "line": line,
                "message": message,
            }
        )

    for path in sorted(target.rglob("*")):
        rel_path = path.relative_to(target)
        if any(part in SKIP_DIRS for part in rel_path.parts) or not path.is_file():
            continue
        rel = rel_path.as_posix()
        suffix = path.suffix.lower()

        if suffix == ".manifest":
            text = path.read_text(encoding="utf-8-sig", errors="replace")
            for m in SYSTEM_AWARE_DPI.finditer(text):
                emit("DUI004", "ERROR", rel, _line_no(text, m.start()), "Legacy SystemAware DPI manifest blurs on mixed-DPI displays; use PerMonitorV2.")
            continue

        if suffix != ".cs":
            continue

        try:
            text = path.read_text(encoding="utf-8-sig", errors="replace")
        except OSError as exc:
            print(f"WARN: failed to read {path}: {exc}", file=sys.stderr)
            continue

        is_ui_or_vm = any(tok in path.stem for tok in ("ViewModel", "Window", "Page", "Control", "Form", "Dialog", "View"))

        for m in ASYNC_VOID.finditer(text):
            params = m.group(1)
            if "EventArgs" in params:
                continue
            emit("DUI001", "ERROR", rel, _line_no(text, m.start()), "Non-event-handler async void can crash desktop process; return Task or use AsyncRelayCommand.")

        if is_ui_or_vm:
            for m in SYNC_OVER_ASYNC.finditer(text):
                emit("DUI001", "ERROR", rel, _line_no(text, m.start()), "Sync-over-async (.Result/.Wait()) in UI/ViewModel risks dispatcher deadlock.")

        for m in NULL_FORGIVING.finditer(text):
            emit("DUI002", "WARN", rel, _line_no(text, m.start()), "Null-forgiving operator (null!/!./default!) masks nullable defects.")

        for m in PHOTINO_INSECURE.finditer(text):
            emit("DUI003", "ERROR", rel, _line_no(text, m.start()), "Insecure PhotinoWindow permission/DevTools enabled; gate DevTools to DEBUG and apply least privilege.")

        for m in SHA1_FALLBACK.finditer(text):
            emit("DUI004", "ERROR", rel, _line_no(text, m.start()), "Legacy SHA1 hash/update fallback detected; require SHA-256 + HTTPS + code signing.")

        for m in SYSTEM_AWARE_DPI.finditer(text):
            emit("DUI004", "ERROR", rel, _line_no(text, m.start()), "Legacy SystemAware DPI call detected; configure PerMonitorV2.")

        if STRONG_MESSENGER.search(text) and "UnregisterAll" not in text and "Dispose" not in text:
            emit("DUI005", "WARN", rel, 1, "StrongReferenceMessenger used without visible UnregisterAll/Dispose; prefer WeakReferenceMessenger.")

        for m in EVENT_SUBSCRIBE.finditer(text):
            if "-=" not in text:
                emit("DUI005", "WARN", rel, _line_no(text, m.start()), "Static/external event subscription (+=) without visible -= unsubscribe risks ViewModel/window leak.")

        for m in REFLECTION_DI.finditer(text):
            emit("DUI006", "WARN", rel, _line_no(text, m.start()), "Reflection namespace DI scan breaks Native AOT trimming; register explicitly or use Pure.DI.")

        for m in COMPILATION_PROVIDER.finditer(text):
            emit("DUI006", "WARN", rel, _line_no(text, m.start()), "CompilationProvider in incremental generator busts caching; use ForAttributeWithMetadataName.")

        is_observable_vm = "[ObservableProperty]" in text or "[Reactive]" in text
        if not is_observable_vm:
            for m in MUTABLE_DTO.finditer(text):
                emit("DUI007", "WARN", rel, _line_no(text, m.start()), "Mutable { get; set; } on DTO/Model/Record/Snapshot; prefer immutable sealed record with init/required init.")

        for m in PUBLIC_INTERNAL_TYPE.finditer(text):
            type_name = m.group(1)
            if XAML_PUBLIC_EXEMPT.search(type_name):
                continue
            emit("DUI008", "WARN", rel, _line_no(text, m.start()), f"Concrete type `{type_name}` should default to `internal sealed` unless exported as a public/XAML contract.")

    return findings


def main() -> int:
    parser = argparse.ArgumentParser(description="Static .NET desktop UI (<= .NET 10) gate scanner (DUI001-DUI008).")
    parser.add_argument("target_dir", help="Path to target .NET desktop project or solution root.")
    parser.add_argument("--config", type=Path, default=None, help="Optional JSON policy config file.")
    parser.add_argument("--fail-on", choices=("ERROR", "WARN"), default="ERROR")
    args = parser.parse_args()

    target = Path(args.target_dir)
    if not target.exists() or not target.is_dir():
        print(f"ERROR: target directory not found: {target}", file=sys.stderr)
        return 2

    disabled = _load_disabled_rules(args.config)
    findings = scan_dir(target, disabled)
    errors = sum(1 for f in findings if f["severity"] == "ERROR")
    warns = sum(1 for f in findings if f["severity"] == "WARN")
    print(
        json.dumps(
            {
                "tool": "audit_desktop_ui",
                "target": target.as_posix(),
                "summary": {"total": len(findings), "errors": errors, "warnings": warns},
                "findings": findings,
            },
            indent=2,
        )
    )
    return 1 if (findings if args.fail_on == "WARN" else errors > 0) else 0


if __name__ == "__main__":
    raise SystemExit(main())
