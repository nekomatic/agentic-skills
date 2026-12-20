---
name: editorial-ap-vs-cmos-style
description: >-
  Opt-in editorial house-style selector that explicitly separates AP Style from
  Chicago Manual of Style (CMOS Notes-and-Bibliography or Author-Date) to prevent
  conflicting punctuation, number, and citation rules. USE FOR: Pass 2 editing of
  press, blog, scholarly, or long-form copy after choosing ONE profile. DO NOT USE
  FOR: developer API/CLI docs or STE100 technical procedures.
license: MIT
allowed-tools: "Read Glob Grep"
compatibility: "Editorial prose selector; summarizes public high-level differences only."
metadata:
  style: style
  domain: editorial-house-style
  mode: opt-in-mutually-exclusive-selector
  version: "1.0.0"
---

# `AP` vs. `CMOS` (`NB` / `AD`) Profile Selector

Select **EXACTLY ONE** editorial profile before editing. Never mix `AP Style`
and `CMOS` in the same document.

> **Paywall & Copyright Notice**: Both `AP Stylebook` and `The Chicago Manual
> of Style` are subscription/paywalled publications. This pack summarizes
> public high-level distinctions only and reproduces zero copyrighted rules.

## Mutually Exclusive Conflict Group (`RFC 2119`)

1. Authors **MUST** declare exactly one active profile: `AP`, `CMOS-NB`, or
 `CMOS-AD`.
2. Authors **MUST NOT** combine `AP` and `CMOS` rules in one pass.
3. Authors **MUST NOT** combine `CMOS-NB` (humanities notes) and `CMOS-AD`
 (science parenthetical citations) in the same work.
4. If the user has not chosen a profile, **STOP and ask** before restyling.

## Side-by-Side Comparison (Public Principles Only)

| Feature | `AP Style` (News / PR) | `CMOS` `NB` (Humanities) | `CMOS` `AD` (Sciences) |
| --- | --- | --- | --- |
| Primary use | Press releases, news, briefs | Books, history, humanities | Technical papers, social sciences |
| Oxford comma | Omit in simple series | **Required** | **Required** |
| Numbers spelled | One through nine (`10+` digits) | Zero through ninety-nine | Zero through ninety-nine |
| Book/journal titles | Quotation marks (no italics) | *Italics* | *Italics* |
| Citations | Inline attribution (no bib.) | Superscript footnotes + Bibliography | `(Author Year)` + Reference List |

## Positive Replacement Table

| Profile | Use This | Instead Of (Cross-Profile Leak) |
| --- | --- | --- |
| `AP` | `"alpha, beta and gamma"` | `"alpha, beta, and gamma"` (CMOS) |
| `CMOS-NB` / `AD` | `"alpha, beta, and gamma"` | `"alpha, beta and gamma"` (AP) |
| `AP` | `"five services"` / `"12 pods"` | `"twelve pods"` (CMOS) |
| `CMOS` | `"twelve pods"` / `"105 pods"` | `"12 pods"` (AP) |

## Scope Boundaries & Out-of-Scope Tasks

- **Mutually exclusive with `doc style ms vs google`** for software/API docs.
 Developer documentation SHOULD use `Microsoft` **OR** `Google` instead.
- Keep anti-slop cleanup out of scope here; follow dedicated domain rules for those areas.

## References & Provenance

- Detailed profile rules and examples: [style-rules.md](references/style-rules.md)
- Distilled from cross-source engineering best practices and official documentation.
