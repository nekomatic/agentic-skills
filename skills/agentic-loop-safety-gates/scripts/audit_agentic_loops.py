# /// script
# requires-python = ">=3.11"
# dependencies = []
# ///
"""Static safety gate scanner for autonomous agent loops, CI runners & eval configs.

Checks AGL001-AGL008:
  AGL001: CB_AUTO_RESET=true circuit-breaker bypass
  AGL002: YOLO / auto-approve flags without sandbox declaration
  AGL003: Headless agent CLI / loop missing max-turns, budget, or timeout cap
  AGL004: docker/podman exec missing timeout or container stop/kill/restart reap
  AGL005: Credential/secret file placed or bind-mounted inside /workspace
  AGL006: requires_approval driven by model/tool/response output
  AGL007: Eval config missing pass^k/repeat, transcript output, or read-only agent-rubric
  AGL008: Unbounded .jsonl append or streaming parse without size/rotation cap

Read-only: never launches containers, loops, CLIs, or eval graders.
Exit codes: 0 = pass, 1 = findings reported, 2 = usage/input error.
"""
from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

SKIP_DIRS = {".git", "bin", "obj", "node_modules", ".temp", ".vs", "__pycache__", ".venv", "venv"}
SCAN_SUFFIXES = {".sh", ".bash", ".zsh", ".ps1", ".py", ".yaml", ".yml", ".json", ".jsonc", ".toml", ".env", ".js", ".ts", ".cs"}

CB_AUTO_RESET = re.compile(r"""\bCB_AUTO_RESET\b\s*[:=]\s*["']?(?:true|1|yes)["']?\b""", re.IGNORECASE)
YOLO_FLAG = re.compile(
    r"""(?:--dangerously-skip-permissions|--yolo\b|approval[-_]mode["']?\s*[:=\s]\s*["']?yolo["']?\b|["']?auto[_-]?approve["']?\s*[:=]\s*["']?true["']?\b|ask[_-]?for[_-]?approval["']?\s*[:=]\s*["']?never["']?\b)""",
    re.IGNORECASE,
)
SANDBOX_HINT = re.compile(
    r"""(?:--sandbox\b|sandbox[_-]?mode|["']?sandbox["']?\s*:|\bdocker\s+run\b|\bpodman\s+run\b|\bcontainer\s*:|\bbubblewrap\b|\bseatbelt\b|\bgvisor\b)""",
    re.IGNORECASE,
)
HEADLESS_AGENT = re.compile(r"""\b(?:claude\s+(?:-[a-zA-Z]*p\b|--print\b)|codex\s+exec\b|gemini\s+(?:-[a-zA-Z]*p\b|--prompt\b))""", re.IGNORECASE)
BOUND_CAP_HINT = re.compile(
    r"""(?:--max-turns|--max-budget-usd|max[_-]?iterations|max[_-]?loops|timeout-minutes|\btimeout\s+\d|\btimeout[_-]?sec\b|\bWait-Job\b[^\n]*-Timeout)""",
    re.IGNORECASE,
)
CONTAINER_EXEC = re.compile(r"""\b(?:docker|podman)\s+exec\b""", re.IGNORECASE)
EXEC_TIMEOUT_HINT = re.compile(r"""(?:\btimeout\b|timeout[_-]?sec|timeout-minutes|TimeoutExpired|TimeoutError)""", re.IGNORECASE)
EXEC_REAP_HINT = re.compile(
    r"""(?:\b(?:docker|podman)\s+(?:stop|kill|restart|rm)\b|restart[_-]?or[_-]?kill|reap[_-]?container)""",
    re.IGNORECASE,
)
WORKSPACE_SECRET = re.compile(
    r"""(?:/workspace/(?:\.env|\.ssh|\.aws|credentials|secrets?|id_rsa|\.npmrc|token)(?:\b|[/"'\s])|-v\s+[^\s]*(?:\.env|\.ssh|\.aws|credentials|secrets?|id_rsa)[^\s]*:/workspace)""",
    re.IGNORECASE,
)
MODEL_REQUIRES_APPROVAL = re.compile(
    r"""["']?requires[_-]?approval["']?\s*[:=]\s*["']?(?:\$\{?)?(?:response|output|model|llm|tool[_-]?call|args|decision|payload|parsed|result|assistant)[A-Za-z0-9_]*""",
    re.IGNORECASE,
)
JSONL_APPEND = re.compile(
    r"""(?:>>\s*[^\n]*\.jsonl\b|open\s*\([^\n]*\.jsonl[^\n]*["']a["']|Add-Content[^\n]*\.jsonl\b|AppendAllText[^\n]*\.jsonl\b|StreamWriter[^\n]*\.jsonl\b|\bjq\b[^\n]*\.jsonl\b)""",
    re.IGNORECASE,
)
JSONL_CAP_HINT = re.compile(
    r"""(?:max[_-]?bytes|1048576|1_048_576|1\s*MiB|1\s*MB|getsize|wc\s+-c|max[_-]?size|rotat|truncat|StreamParseCap|file_size)""",
    re.IGNORECASE,
)
PASS_POW_K_HINT = re.compile(r"""(?:pass\^k|pass[_-]?pow[_-]?k|\brepeat\s*:|\btrials\s*:)""", re.IGNORECASE)
TRANSCRIPT_HINT = re.compile(r"""(?:transcript|outputPath|writeLatestResults)""", re.IGNORECASE)
AGENT_RUBRIC_HINT = re.compile(r"""\bagent-rubric\b""", re.IGNORECASE)
READONLY_HINT = re.compile(r"""(?:read-only|readOnly|read_only)""", re.IGNORECASE)


def _line_no(text: str, index: int) -> int:
    return text.count("\n", 0, index) + 1


def _is_comment_line(line: str, suffix: str) -> bool:
    stripped = line.lstrip()
    if suffix in (".sh", ".bash", ".zsh", ".ps1", ".py", ".yaml", ".yml", ".toml", ".env"):
        return stripped.startswith("#")
    if suffix in (".js", ".ts", ".cs", ".jsonc"):
        return stripped.startswith("//")
    return False


def _load_config(config_path: Path | None) -> set[str]:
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
    return {str(r) for r in data.get("disabledRules", [])} if isinstance(data, dict) else set()


def _is_eval_file(name_lower: str, suffix: str, text: str) -> bool:
    if suffix not in (".yaml", ".yml", ".json"):
        return False
    if "promptfoo" in name_lower or "eval" in name_lower:
        return True
    return ("llm-rubric" in text or "agent-rubric" in text) and ("tests" in text or "prompts" in text)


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

        if suffix not in SCAN_SUFFIXES and not name_lower.startswith(".env"):
            continue

        try:
            text = path.read_text(encoding="utf-8-sig", errors="replace")
        except OSError as exc:
            print(f"WARN: failed to read {path}: {exc}", file=sys.stderr)
            continue

        lines = text.splitlines()
        is_shell = suffix in (".sh", ".bash", ".zsh", ".ps1")
        has_sandbox_file = bool(SANDBOX_HINT.search(text))
        has_bound_cap = bool(BOUND_CAP_HINT.search(text))
        has_jsonl_cap = bool(JSONL_CAP_HINT.search(text))
        has_agent_cli = bool(HEADLESS_AGENT.search(text))

        for idx, line in enumerate(lines, start=1):
            if _is_comment_line(line, suffix):
                continue

            if CB_AUTO_RESET.search(line):
                emit("AGL001", "ERROR", rel, idx, "`CB_AUTO_RESET` enabled; defeats circuit-breaker cooldown and risks runaway spend.")

            if YOLO_FLAG.search(line):
                local_window = "\n".join(lines[max(0, idx - 4) : min(len(lines), idx + 3)])
                sandboxed = bool(SANDBOX_HINT.search(local_window)) if is_shell else has_sandbox_file
                if not sandboxed:
                    emit("AGL002", "ERROR", rel, idx, "Auto-approve/YOLO flag found without sandbox declaration.")

            if WORKSPACE_SECRET.search(line):
                emit("AGL005", "ERROR", rel, idx, "Credential/secret path placed or mounted inside `/workspace`; move to external `0600` env-file.")

            if MODEL_REQUIRES_APPROVAL.search(line):
                emit("AGL006", "ERROR", rel, idx, "`requires_approval` appears driven by model/tool output; enforce approvals externally.")

            if JSONL_APPEND.search(line) and not has_jsonl_cap:
                emit("AGL008", "WARN", rel, idx, "JSONL append or `jq` stream parse lacks size/rotation cap (recommend `1 MiB` / `1048576` bytes).")

        if suffix in (".sh", ".bash", ".zsh", ".ps1", ".py", ".yaml", ".yml"):
            if has_agent_cli and not has_bound_cap:
                m = HEADLESS_AGENT.search(text)
                assert m is not None
                emit("AGL003", "WARN", rel, _line_no(text, m.start()), "Headless agent invocation lacks `--max-turns`, `--max-budget-usd`, `max_iterations`, or `timeout-minutes` cap.")

            exec_m = CONTAINER_EXEC.search(text)
            if exec_m and (not EXEC_TIMEOUT_HINT.search(text) or not EXEC_REAP_HINT.search(text)):
                missing = []
                if not EXEC_TIMEOUT_HINT.search(text):
                    missing.append("timeout")
                if not EXEC_REAP_HINT.search(text):
                    missing.append("container stop/kill/restart reap")
                emit("AGL004", "ERROR", rel, _line_no(text, exec_m.start()), f"Container exec missing {' and '.join(missing)}; host timeout alone leaves orphan writers.")

        if _is_eval_file(name_lower, suffix, text):
            if not PASS_POW_K_HINT.search(text):
                emit("AGL007", "WARN", rel, 1, "Eval config lacks `pass^k`/`repeat` consistency metric; add multi-trial reliability measurement.")
            if not TRANSCRIPT_HINT.search(text):
                emit("AGL007", "WARN", rel, 1, "Eval config lacks transcript/output capture (`outputPath`, `writeLatestResults`, or `transcript`).")
            am = AGENT_RUBRIC_HINT.search(text)
            if am and not READONLY_HINT.search(text):
                emit("AGL007", "WARN", rel, _line_no(text, am.start()), "`agent-rubric` grader missing `read-only` sandbox restriction.")

    return findings


def main() -> int:
    parser = argparse.ArgumentParser(description="Static safety scanner for stack-agnostic AI agent loops and evals.")
    parser.add_argument("target_dir", help="Path to target repository or automation directory.")
    parser.add_argument("--config", type=Path, default=None, help="Optional JSON policy config file.")
    parser.add_argument("--fail-on", choices=("ERROR", "WARN"), default="ERROR")
    args = parser.parse_args()

    target = Path(args.target_dir)
    if not target.exists() or not target.is_dir():
        print(f"ERROR: target directory not found: {target}", file=sys.stderr)
        return 2

    disabled = _load_config(args.config)
    findings = scan_dir(target, disabled)
    errors = sum(1 for f in findings if f["severity"] == "ERROR")
    warns = sum(1 for f in findings if f["severity"] == "WARN")
    print(json.dumps({"tool": "audit_agentic_loops", "target": target.as_posix(), "summary": {"total": len(findings), "errors": errors, "warnings": warns}, "findings": findings}, indent=2))
    return 1 if (findings if args.fail_on == "WARN" else errors > 0) else 0


if __name__ == "__main__":
    raise SystemExit(main())
