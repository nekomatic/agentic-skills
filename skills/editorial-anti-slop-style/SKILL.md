---
name: editorial-anti-slop-style
description: >-
  Run a Pass 2 anti-slop prose and documentation hygiene check inspired by
  WP:AISIGNS and avoid-ai-writing, backed by a deterministic Python detector for
  banned cliches, hedging, negative parallelisms, and em-dash density. USE FOR:
  polishing external docs, release notes, and PR summaries after technical accuracy
  is locked. DO NOT USE FOR: Pass 1 code or architecture reasoning, exact ASD-STE100
  step caps, or AP/CMOS citations (use doc style AP vs CMOS).
license: MIT
allowed-tools: "Read Glob Grep Bash(uv run scripts/check_slop.py *)"
compatibility: "Requires uv and Python 3.11+ (stdlib only) to execute scripts/check_slop.py."
metadata:
  style: style
  domain: voice-hygiene-anti-slop
  mode: pass-2-script-backed
  version: "1.0.0"
---

# Anti-Slop Voice Hygiene Rulebook (Pass 2)

Strip recognizable synthetic filler from docs, release notes, and PR
descriptions **strictly in Pass 2** after technical correctness is finalized.

> **Two-Stage Separation Protocol**: NEVER load this rubric during Pass 1
> architecture or coding turns. Draft factual content first; run this script
> and polish voice second.

## Deterministic Checker (`uv run`)

Run the bundled PEP 723 stdlib script on a Markdown file or directory:

```text
uv run scripts/check_slop.py <target_path>
uv run scripts/check_slop.py <target_path> --max-emdash-per-1k 6
```

- **Stdout**: JSON report with `summary`, `em_dash_density`, and `findings[]`.
- **Stderr**: Usage, path, or decode diagnostics.
- **Exit codes**: `0` clean, `1` findings detected, `2` usage or I/O error.
- **Safety**: Read-only static check. Never run against untrusted executables.

## Normative Rules (`RFC 2119`)

1. Authors **MUST** run anti-slop edits **only** as Pass 2 after factual review.
2. Edits **MUST NOT** alter code identifiers, API names, version caps, or
 security disclaimers.
3. Prose **MUST** cut promotional inflation (`delve`, `pivotal`, `tapestry`,
 `seamless`, `game-changing`, `testament to`).
4. Prose **SHOULD** replace manufactured negative parallelisms (`"not merely X,
 but Y"`) with one direct positive statement.
5. Prose **SHOULD** remove throat-clearing openers (`"In today's fast-paced..."`)
 and formulaic wrap-ups (`"In conclusion, this underscores..."`).
6. Prose **SHOULD** trim vague hedging clusters (`"it is important to note"`,
 `"may potentially help"`).
7. Teams **SHOULD NOT** ban every em-dash unconditionally; flag excessive
 density (`> 6` per 1,000 words by default) and prefer varied cadence.

## Positive Replacement Table

| Use This (Concrete Technical Claim) | Instead Of (Synthetic Filler) |
| --- | --- |
| `"DapperAOT generates DbCommand code at compile time."` | `"DapperAOT seamlessly unlocks blazing-fast DB magic."` |
| `"Examine"` / `"Read"` / `"Check"` | `"delve into"` / `"dive deep into"` |
| `"Essential"` / `"Key"` (with reason) | `"pivotal"` / `"game-changing"` / `"groundbreaking"` |
| `"Direct statement of what X does"` | `"It is not merely X, but a transformative Y"` |
| Start with the fact immediately | `"In today's rapidly evolving landscape..."` |
| End when the last concrete point ends | `"In conclusion, this serves as a testament to..."` |

## Scope Boundaries & Out-of-Scope Tasks

- Do NOT run on machine-consumed JSON, stack traces, or raw audit logs.
- Keep `<=20w` imperative step caps out of scope here; follow dedicated domain rules for those areas.
- Defer house-guide punctuation (`Oxford comma`) to `doc style AP vs CMOS` or
 `doc style ms vs google`.

## References & Provenance

- Detailed rules and before/after examples: [style-rules.md](references/style-rules.md)
- Deterministic checker script: [check_slop.py](scripts/check_slop.py)
- Distilled from cross-source engineering best practices and official documentation.
