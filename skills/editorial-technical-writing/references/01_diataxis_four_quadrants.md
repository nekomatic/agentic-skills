# 01. Diataxis Four-Quadrant Documentation Architecture

## Contents

- [1. The Two Axes & Quadrant Definitions](#1-the-two-axes--quadrant-definitions)
- [2. Classification Heuristics & Frontmatter Standard](#2-classification-heuristics--frontmatter-standard)
- [3. Before / After: Eliminating "Shifting Gears"](#3-before--after-eliminating-shifting-gears)
- [4. Pass 2 Audit Checklist](#4-pass-2-audit-checklist)

## 1. The Two Axes & Quadrant Definitions

| Axis | Learning (Study) | Working (Practice) |
| --- | --- | --- |
| **Action (Steps)** | **Tutorial** -- guided practice, safe reproducible win | **How-To Guide** -- concrete recipe for one task |
| **Cognition (Info)** | **Explanation** -- deep understanding, trade-offs, why | **Reference** -- dry, complete, uniform factual lookup |

- **Tutorials**: No forks, no optional tangents, guaranteed outcome.
- **How-To Guides**: Assume baseline competence; ordered imperative steps +
  verification check.
- **Reference**: Mirror code/API/CLI structure strictly; zero opinions or
  essays.
- **Explanation**: Discuss context, forces, alternatives, and history without
  embedding operational runbooks.

## 2. Classification Heuristics & Frontmatter Standard

- *"Teach me to build my first `.NET 10` Minimal API."* -> `tutorial`
- *"How do I rotate mTLS certificates without downtime?"* -> `how-to`
- *"What fields exist on `ForwardedHeadersOptions`?"* -> `reference`
- *"Why prefer BFF cookies over browser `localStorage` tokens?"* -> `explanation`

```yaml
title: "Configure mTLS Certificate Revocation"
quadrant: how-to   # tutorial | how-to | reference | explanation
target_dotnet: "net8.0;net9.0;net10.0"
```

## 3. Before / After: Eliminating "Shifting Gears"

- `[-]` Mixed page: Step 1 creates project -> 600 words comparing REST vs.
  gRPC -> table of every Kestrel limit -> Step 2 edits `Program.cs`.
- `[+]` Split pages:
  - `tutorials/first-minimal-api.md` (`quadrant: tutorial`) links out to:
  - `explanation/rest-vs-grpc.md` (`quadrant: explanation`)
  - `reference/kestrel-limits.md` (`quadrant: reference`)

## 4. Pass 2 Audit Checklist

- `[ ]` Every doc sets `quadrant:` to one valid value.
- `[ ]` Tutorials contain zero branching choices or reference dumps.
- `[ ]` How-To guides state one clear task and end with a verification step.
- `[ ]` Reference docs contain zero step-by-step recipes or persuasive essays.
- `[ ]` Explanation docs link out to How-To guides for implementation steps.
- `[ ]` Cross-links connect related quadrants cleanly.
