# /// script
# requires-python = ">=3.11"
# dependencies = []
# ///
"""Deterministic static checker for ASD-STE100 structural heuristics.

Checks Markdown prose (ignoring YAML frontmatter, fenced code blocks, and
inline code) for:
  - STE-LEN: Sentence word count (>20 procedural, >25 descriptive)
  - STE-PASSIVE: Common passive-voice heuristics
  - STE-VAGUE: Vague or wordy words/phrases (public principles only; no
    proprietary ASD-STE100 dictionary content)

Exit codes:
  0 - Pass (no findings)
  1 - Findings detected
  2 - Usage, path, or I/O error
"""

from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path
from typing import Any

PASSIVE_RE = re.compile(
    r"\b(?:is|are|was|were|be|been|being)\s+(?:not\s+)?(?:\w+ly\s+)?(\w+(?:ed|en|wn|tn|ne))\b",
    re.IGNORECASE,
)

# Public plain-English vague/wordy terms (NOT the proprietary STE100 dictionary).
VAGUE_TERMS: dict[str, str] = {
    "utilize": "use",
    "utilizes": "uses",
    "utilizing": "using",
    "leverage": "use",
    "leveraging": "using",
    "commence": "start",
    "initiate": "start",
    "terminate": "stop",
    "subsequently": "then",
    "approximately": "about",
    "properly": "state the exact check",
    "appropriately": "state the exact behavior",
    "gracefully": "state the exact error handling",
    "prior to": "before",
    "in order to": "to",
    "at this point in time": "now",
    "in the event that": "if",
    "due to the fact that": "because",
    "make use of": "use",
}

VAGUE_RE = re.compile(
    r"\b(" + "|".join(re.escape(k) for k in sorted(VAGUE_TERMS, key=len, reverse=True)) + r")\b",
    re.IGNORECASE,
)

# Common false-positive words ending in -ed/-en that are usually adjectives or verbs.
NON_PASSIVE_WORDS = {
    "need",
    "used",
    "enabled",
    "disabled",
    "supported",
    "required",
    "recommended",
    "preferred",
    "allowed",
    "deprecated",
    "expected",
    "configured",
    "installed",
    "available",
    "open",
    "even",
    "between",
    "green",
    "screen",
    "seen",
    "been",
    "one",
    "done",
    "none",
    "gone",
}

INLINE_CODE_RE = re.compile(r"`[^`]+`")
MD_LINK_RE = re.compile(r"\[([^\]]+)\]\([^)]+\)")
WORD_RE = re.compile(r"[A-Za-z0-9][A-Za-z0-9'_-]*")
SENTENCE_SPLIT_RE = re.compile(r"(?<=[.!?])\s+")


def strip_markdown_line(line: str) -> str:
    """Reduce a Markdown line to plain prose tokens for counting."""
    text = MD_LINK_RE.sub(r"\1", line)
    text = INLINE_CODE_RE.sub("CODE", text)
    text = re.sub(r"^\s*(?:[-*+]|\d+\.)\s+", "", text)
    text = re.sub(r"^\s*>\s?", "", text)
    text = re.sub(r"\[\+\]|\[-\]|\[ \]", "", text)
    text = text.replace("**", "").replace("__", "").replace("*", "")
    return text.strip()


def extract_prose_lines(content: str) -> list[tuple[int, str]]:
    """Return (line_number, text) pairs skipping frontmatter, fences, headings, tables."""
    lines = content.splitlines()
    result: list[tuple[int, str]] = []
    in_frontmatter = False
    in_fence = False
    fence_marker = ""

    for idx, raw in enumerate(lines, start=1):
        stripped = raw.strip()
        if idx == 1 and stripped == "---":
            in_frontmatter = True
            continue
        if in_frontmatter:
            if stripped == "---":
                in_frontmatter = False
            continue
        if stripped.startswith(("```", "~~~")):
            marker = stripped[:3]
            if not in_fence:
                in_fence = True
                fence_marker = marker
            elif stripped.startswith(fence_marker):
                in_fence = False
                fence_marker = ""
            continue
        if in_fence:
            continue
        if not stripped or stripped.startswith(("#", "|", "<!--")):
            continue
        plain = strip_markdown_line(raw)
        if plain:
            result.append((idx, plain))
    return result


def check_file(path: Path, max_words: int, check_passive: bool) -> list[dict[str, Any]]:
    """Analyze one Markdown file and return structured finding dicts."""
    text = path.read_text(encoding="utf-8-sig")
    prose_lines = extract_prose_lines(text)
    findings: list[dict[str, Any]] = []

    for line_no, prose in prose_lines:
        # Split line into sentences (handles multiple short sentences per line).
        for sentence in SENTENCE_SPLIT_RE.split(prose):
            s = sentence.strip()
            if not s:
                continue
            words = WORD_RE.findall(s)
            if len(words) > max_words:
                findings.append(
                    {
                        "rule": "STE-LEN",
                        "severity": "warning",
                        "file": str(path).replace("\\", "/"),
                        "line": line_no,
                        "word_count": len(words),
                        "message": f"Sentence has {len(words)} words (max {max_words}).",
                        "excerpt": s[:120],
                    }
                )
            for match in VAGUE_RE.finditer(s):
                term = match.group(1)
                replacement = VAGUE_TERMS[term.lower()]
                findings.append(
                    {
                        "rule": "STE-VAGUE",
                        "severity": "warning",
                        "file": str(path).replace("\\", "/"),
                        "line": line_no,
                        "word_count": len(words),
                        "message": f"Replace vague term '{term}' with '{replacement}'.",
                        "excerpt": s[:120],
                    }
                )
            if check_passive:
                for pmatch in PASSIVE_RE.finditer(s):
                    participle = pmatch.group(1).lower()
                    if participle in NON_PASSIVE_WORDS:
                        continue
                    findings.append(
                        {
                            "rule": "STE-PASSIVE",
                            "severity": "info",
                            "file": str(path).replace("\\", "/"),
                            "line": line_no,
                            "word_count": len(words),
                            "message": f"Possible passive voice '{pmatch.group(0)}'; prefer active imperative.",
                            "excerpt": s[:120],
                        }
                    )
    return findings


def collect_targets(target: Path) -> list[Path]:
    """Return sorted Markdown files under target."""
    if target.is_file():
        return [target]
    return sorted(p for p in target.rglob("*.md") if p.is_file())


def parse_args(argv: list[str]) -> argparse.Namespace:
    parser = argparse.ArgumentParser(
        description="Check Markdown prose against ASD-STE100 structural heuristics."
    )
    parser.add_argument("target", help="Markdown file or directory to inspect.")
    parser.add_argument(
        "--mode",
        choices=("procedural", "descriptive"),
        default="procedural",
        help="Sentence limit mode: procedural (<=20w) or descriptive (<=25w).",
    )
    parser.add_argument(
        "--max-words",
        type=int,
        default=None,
        help="Override max words per sentence.",
    )
    parser.add_argument(
        "--no-passive",
        action="store_true",
        help="Disable passive-voice heuristic findings.",
    )
    return parser.parse_args(argv)


def main(argv: list[str] | None = None) -> int:
    args = parse_args(sys.argv[1:] if argv is None else argv)
    target = Path(args.target)
    if not target.exists():
        print(f"Error: target path does not exist: {target}", file=sys.stderr)
        return 2

    max_words = args.max_words if args.max_words is not None else (
        20 if args.mode == "procedural" else 25
    )
    if max_words < 1:
        print("Error: --max-words must be >= 1", file=sys.stderr)
        return 2

    try:
        files = collect_targets(target)
        if not files:
            print(f"Error: no Markdown files found under: {target}", file=sys.stderr)
            return 2

        all_findings: list[dict[str, Any]] = []
        for path in files:
            all_findings.extend(
                check_file(path, max_words=max_words, check_passive=not args.no_passive)
            )
    except OSError as exc:
        print(f"Error: I/O failure while reading target: {exc}", file=sys.stderr)
        return 2
    except UnicodeDecodeError as exc:
        print(f"Error: UTF-8 decode failure: {exc}", file=sys.stderr)
        return 2

    report = {
        "target": str(target).replace("\\", "/"),
        "mode": args.mode,
        "limits": {"max_words": max_words},
        "files_checked": len(files),
        "finding_count": len(all_findings),
        "findings": all_findings,
    }
    print(json.dumps(report, indent=2))
    return 1 if all_findings else 0


if __name__ == "__main__":
    raise SystemExit(main())
