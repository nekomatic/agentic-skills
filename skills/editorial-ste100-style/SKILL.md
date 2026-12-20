---
name: editorial-ste100-style
description: >-
  Apply ASD-STE100 Simplified Technical English Issue 9 principles to SKILL.md
  instructions, runbooks, and safety procedures, backed by a deterministic Python
  sentence-length and passive-voice checker. USE FOR: Pass 2 tightening of
  procedural steps (up to 20 words) and descriptive sentences (up to 25 words). DO
  NOT USE FOR: narrative Diataxis Explanation essays, marketing copy, or AP/CMOS
  citation rules.
license: MIT
allowed-tools: "Read Glob Grep Bash(uv run scripts/check_ste100.py *)"
compatibility: "Requires uv and Python 3.11+ (stdlib only) to execute scripts/check_ste100.py."
metadata:
  style: style
  domain: controlled-technical-english
  mode: pass-2-script-backed
  version: "1.0.0"
---

# Controlled Technical English Rulebook (`ASD-STE100` Principles)

Apply public **ASD-STE100 Issue 9 (January 2025)** principles to technical
procedures, runbooks, and `SKILL.md` files. Run the deterministic checker
script before manual edits.

> **Copyright Hygiene**: This pack summarizes public structural principles
> only. It does **NOT** include the proprietary `ASD-STE100` dictionary.

## Deterministic Checker (`uv run`)

Run the bundled PEP 723 stdlib script on a target Markdown file or directory:

```text
uv run scripts/check_ste100.py <target_path> --mode procedural
uv run scripts/check_ste100.py <target_path> --mode descriptive
```

- **Stdout**: JSON object with `summary`, `files_checked`, and `findings[]`.
- **Stderr**: Usage, path, or decode diagnostics.
- **Exit codes**: `0` pass, `1` findings detected, `2` usage or I/O error.
- **Safety**: Read-only static check. Never run against untrusted executables.

## Normative Rules (`RFC 2119`)

1. Procedural sentences **MUST** contain **20 words or fewer**.
2. Descriptive sentences **MUST** contain **25 words or fewer**.
3. Procedural steps **MUST** use active voice and start with an imperative verb.
4. Each numbered step **MUST** state **one** action only.
5. Authors **MUST** use one word for one meaning (zero synonym rotation).
6. Authors **SHOULD** replace vague verbs and filler phrases with concrete actions.
7. Noun clusters **SHOULD** stay at 3 words or fewer.
8. Authors **MUST NOT** rely on prompt-only LLM word counting without running
 `scripts/check_ste100.py`.

## Positive Replacement Table

| Use This (Direct Imperative) | Instead Of (Verbose / Vague) |
| --- | --- |
| `Run` / `Execute` | `utilize` / `perform the execution of` |
| `Start` / `Begin` | `commence` / `initiate` |
| `Stop` / `Cancel` | `terminate the operation of` |
| `Check` / `Verify` | `ensure that... has been properly` |
| `Use` | `make use of` / `leverage` |
| `About` / `Because` | `in regard to` / `due to the fact that` |
| `If` | `in the event that` |
| `Now` / `Before` | `at this point in time` / `prior to` |
| `Set` / `Configure` | `effectuate the configuration of` |
| `Delete` / `Remove` | `dispose of` / `eliminate` |

## Scope Boundaries & Out-of-Scope Tasks

- **Mutually exclusive with narrative `Diataxis` *Explanation* prose** and
 marketing copy. Do NOT force 20-word imperative caps onto conceptual essays.
- Do NOT stack with `doc style AP vs CMOS` or `doc style anti slop` in Pass 1.
 Run `doc style STE-100` in **Pass 2** after technical accuracy is confirmed.

## References & Provenance

- Detailed rules and before/after examples: [style-rules.md](references/style-rules.md)
- Deterministic checker script: [check_ste100.py](scripts/check_ste100.py)
- Distilled from cross-source engineering best practices and official documentation.
