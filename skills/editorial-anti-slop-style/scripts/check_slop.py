# /// script
# requires-python = ">=3.11"
# dependencies = []
# ///
"""Deterministic static anti-slop prose detector (Pass 2 voice hygiene).

Checks Markdown prose (ignoring YAML frontmatter, fenced code blocks, and
inline code) for:
  - SLOP-CLICHE: Banned synthetic hype terms and cliches
  - SLOP-OPENER: Throat-clearing intros and formulaic conclusions
  - SLOP-PARALLEL: Manufactured negative parallelisms ("not merely X, but Y")
  - SLOP-HEDGE: Redundant hedging stacks
  - SLOP-EMDASH: Em-dash (U+2014 or ' -- ') density above threshold per 1k words

Exit codes:
  0 - Clean (no findings)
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

CLICHE_RE = re.compile(
    r"\b("
    r"delve|delving|tapestry|pivotal|game-changing|game changer|groundbreaking|"
    r"seamless|seamlessly|testament to|ever-evolving|transformative|"
    r"blazing-fast|rock-solid|cutting-edge|unlocks|unlocking|unleash|supercharge|"
    r"in the realm of|underscores the importance|elevate your"
    r")\b",
    re.IGNORECASE,
)

OPENER_RE = re.compile(
    r"("
    r"in today'?s (?:fast-paced|rapidly evolving|ever-changing)|"
    r"it is important to note that|"
    r"it is worth noting that|"
    r"in conclusion,\s+this|"
    r"let'?s dive (?:in|deep)|"
    r"without further ado"
    r")",
    re.IGNORECASE,
)

PARALLEL_RE = re.compile(
    r"("
    r"\bnot\s+(?:merely|just|only)\b[^.!?;\n]{1,60}\bbut\s+(?:also\s+|rather\s+|a\s+)?\w+"
    r"|\bisn'?t\s+just\b[^.!?;\n]{1,60}(?:--|[\u2014]|,)\s*it'?s\b"
    r")",
    re.IGNORECASE,
)

HEDGE_RE = re.compile(
    r"\b("
    r"may potentially|might possibly|could arguably|generally tends to|"
    r"somewhat very|arguably somewhat|potentially might"
    r")\b",
    re.IGNORECASE,
)

INLINE_CODE_RE = re.compile(r"`[^`]+`")
MD_LINK_RE = re.compile(r"\[([^\]]+)\]\([^)]+\)")
WORD_RE = re.compile(r"[A-Za-z0-9][A-Za-z0-9'_-]*")
EM_DASH_RE = re.compile(r"\u2014|(?<=\s)--(?=\s)")


def strip_markdown_line(line: str) -> str:
    text = MD_LINK_RE.sub(r"\1", line)
    text = INLINE_CODE_RE.sub("CODE", text)
    return text.strip()


def extract_prose_lines(content: str) -> list[tuple[int, str]]:
    """Return (line_no, prose) skipping YAML frontmatter, code fences, and tables."""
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
        if not stripped or stripped.startswith(("|", "<!--", "---")):
            continue
        plain = strip_markdown_line(raw)
        if plain:
            result.append((idx, plain))
    return result


def check_file(path: Path) -> tuple[list[dict[str, Any]], int, int]:
    """Return (findings, word_count, em_dash_count) for one Markdown file."""
    text = path.read_text(encoding="utf-8-sig")
    prose_lines = extract_prose_lines(text)
    findings: list[dict[str, Any]] = []
    word_count = 0
    em_dash_count = 0
    rel = str(path).replace("\\", "/")

    for line_no, prose in prose_lines:
        word_count += len(WORD_RE.findall(prose))
        em_dash_count += len(EM_DASH_RE.findall(prose))

        for match in CLICHE_RE.finditer(prose):
            findings.append(
                {
                    "rule": "SLOP-CLICHE",
                    "severity": "warning",
                    "file": rel,
                    "line": line_no,
                    "message": f"Avoid hype/cliche phrase '{match.group(1)}'.",
                    "excerpt": prose[:120],
                }
            )
        for match in OPENER_RE.finditer(prose):
            findings.append(
                {
                    "rule": "SLOP-OPENER",
                    "severity": "warning",
                    "file": rel,
                    "line": line_no,
                    "message": f"Remove throat-clearing/filler phrase '{match.group(1)}'.",
                    "excerpt": prose[:120],
                }
            )
        for match in PARALLEL_RE.finditer(prose):
            findings.append(
                {
                    "rule": "SLOP-PARALLEL",
                    "severity": "warning",
                    "file": rel,
                    "line": line_no,
                    "message": "Avoid manufactured negative parallelism; state the claim directly.",
                    "excerpt": match.group(0)[:120],
                }
            )
        for match in HEDGE_RE.finditer(prose):
            findings.append(
                {
                    "rule": "SLOP-HEDGE",
                    "severity": "warning",
                    "file": rel,
                    "line": line_no,
                    "message": f"Trim hedging stack '{match.group(1)}'.",
                    "excerpt": prose[:120],
                }
            )
    return findings, word_count, em_dash_count


def collect_targets(target: Path) -> list[Path]:
    if target.is_file():
        return [target]
    return sorted(p for p in target.rglob("*.md") if p.is_file())


def parse_args(argv: list[str]) -> argparse.Namespace:
    parser = argparse.ArgumentParser(
        description="Detect AI-slop cliches, hedging, negative parallelisms, and em-dash density."
    )
    parser.add_argument("target", help="Markdown file or directory to inspect.")
    parser.add_argument(
        "--max-emdash-per-1k",
        type=float,
        default=6.0,
        help="Maximum em-dashes per 1,000 prose words (default: 6.0).",
    )
    return parser.parse_args(argv)


def main(argv: list[str] | None = None) -> int:
    args = parse_args(sys.argv[1:] if argv is None else argv)
    target = Path(args.target)
    if not target.exists():
        print(f"Error: target path does not exist: {target}", file=sys.stderr)
        return 2
    if args.max_emdash_per_1k < 0:
        print("Error: --max-emdash-per-1k must be >= 0", file=sys.stderr)
        return 2

    try:
        files = collect_targets(target)
        if not files:
            print(f"Error: no Markdown files found under: {target}", file=sys.stderr)
            return 2

        all_findings: list[dict[str, Any]] = []
        total_words = 0
        total_em_dashes = 0
        for path in files:
            f, wc, ed = check_file(path)
            all_findings.extend(f)
            total_words += wc
            total_em_dashes += ed
    except OSError as exc:
        print(f"Error: I/O failure while reading target: {exc}", file=sys.stderr)
        return 2
    except UnicodeDecodeError as exc:
        print(f"Error: UTF-8 decode failure: {exc}", file=sys.stderr)
        return 2

    density = (total_em_dashes * 1000.0 / total_words) if total_words > 0 else 0.0
    if total_words >= 50 and density > args.max_emdash_per_1k:
        all_findings.append(
            {
                "rule": "SLOP-EMDASH",
                "severity": "info",
                "file": str(target).replace("\\", "/"),
                "line": 1,
                "message": (
                    f"Em-dash density is {density:.2f}/1k words "
                    f"(threshold {args.max_emdash_per_1k:.2f}/1k)."
                ),
                "excerpt": "",
            }
        )

    report = {
        "target": str(target).replace("\\", "/"),
        "files_checked": len(files),
        "finding_count": len(all_findings),
        "metrics": {
            "total_words": total_words,
            "em_dash_count": total_em_dashes,
            "em_dash_per_1k_words": round(density, 2),
            "max_em_dash_per_1k_words": args.max_emdash_per_1k,
        },
        "findings": all_findings,
    }
    print(json.dumps(report, indent=2))
    return 1 if all_findings else 0


if __name__ == "__main__":
    raise SystemExit(main())
