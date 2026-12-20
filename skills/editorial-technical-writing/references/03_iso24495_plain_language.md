# 03. Plain Language (`ISO 24495-1` & `-2` Public Principles)

## Contents

- [1. `ISO 24495-1`: Four Reader-Outcome Pillars](#1-iso-24495-1-four-reader-outcome-pillars)
- [2. `ISO 24495-2`: Legal & Compliance Layering](#2-iso-24495-2-legal--compliance-layering)
- [3. Before / After & Replacement Table](#3-before--after--replacement-table)
- [4. Pass 2 Verification Checklist](#4-pass-2-verification-checklist)

## 1. `ISO 24495-1`: Four Reader-Outcome Pillars

Unlike mechanical word-count formulas, `ISO 24495-1` evaluates whether the
intended audience can act safely on first reading (aligned with public-domain
U.S. Federal Plain Language Guidelines at `https://digital.gov`):

1. **Relevant**: Match content to reader tasks, context, and skill level; cut
   internal jargon and historical digressions.
2. **Findable**: Use inverted-pyramid ordering (answer first), descriptive
   headings, numbered steps, and summary tables.
3. **Understandable**: Prefer active verbs, concrete nouns, positive framing,
   and one term per concept; define required acronyms inline once.
4. **Usable**: State prerequisites, links, deadlines, owners, and exact next
   actions clearly so readers never guess.

## 2. `ISO 24495-2`: Legal & Compliance Layering

`ISO 24495-1` and `-2` are copyrighted standards; summarize public high-level
principles only (zero paywalled verbatim text). For licenses, SLAs, privacy
notices, or security disclosures:

- **Layering**: Place a concise "Key Points" summary table *above* the full
  binding text; never replace binding clauses silently.
- **Tables over walls of text**: Present obligations, deadlines, and exceptions
  side by side instead of 120-word sentences.
- **Mandatory Human Gate**: Flag every simplified legal summary for **human
  legal review** before publication.

## 3. Before / After & Replacement Table

- `[-]` Before: *"It should be noted that the utilization of certain optional
  authentication packages may engender commercial licensing obligations prior
  to deployment into non-development production environments."*
- `[+]` After: *"Before deploying to production, verify commercial license
  terms for optional packages such as Duende runtime libraries. Flag for legal
  review if unsure."*

| Pillar | Use This (Reader Outcome) | Instead Of (Author-Centric Prose) |
| --- | --- | --- |
| Relevant | State reader's goal in sentence 1 | Opening with org history |
| Findable | Descriptive `## Rotate Expired Tokens` | Vague `## Miscellaneous Details` |
| Understandable | Active voice + define jargon once | Double negatives & undefined acronyms |
| Usable | Exact next command, link, or deadline | "Please reach out accordingly" |
| Legal (`-2`) | Plain summary table + binding text | Unlayered wall of legalese |

## 4. Pass 2 Verification Checklist

- `[ ]` First sentence names who the doc is for and what it helps them do.
- `[ ]` Headings answer reader questions directly.
- `[ ]` Every unavoidable acronym/term is defined on first use.
- `[ ]` Legal/policy summaries use layering and note human legal review.
- `[ ]` Zero verbatim paywalled ISO standard text included.
