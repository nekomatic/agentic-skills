---
name: editorial-technical-writing
description: >-
  Structure, specify, simplify, and lint technical documentation using four
  complementary foundations: Diataxis four-quadrant architecture, EARS + RFC
  2119 testable requirements, ISO 24495-1/-2 plain-language principles, and the
  mutually exclusive Microsoft vs Google developer house-style selector with
  starter Vale CI config. USE FOR: assigning tutorial/how-to/reference/
  explanation quadrants, converting vague goals into WHEN/WHILE/WHERE/IF-THEN
  requirement clauses, plain-language readability and legal layering, and
  configuring Vale + npx markdownlint-cli2 with exactly one developer style
  guide. DO NOT USE FOR: ASD-STE100 20-word procedural caps, AP vs CMOS
  journalism punctuation, anti-slop prose scanning, WCAG UI styling, ASCII
  box validation, PDF inspection, or diagrams and wireframes.
license: MIT
compatibility: "Framework-agnostic Markdown technical documentation; starter .vale.ini uses Vale CLI; C# examples target .NET 8-10"
metadata:
  style: tech
  domain: editorial-technical-writing
---

# Technical Writing: Diataxis, EARS, Plain Language & House Style

This collective skill consolidates the four core technical-writing frameworks
needed to structure docs without mixing modes, write testable specifications,
keep prose clear for readers and legal summaries safely layered, and enforce
one consistent developer house style in CI.

## Non-Negotiable Boundaries

- **One Diataxis quadrant per page.** Never mix tutorials, how-to recipes,
  reference tables, and architecture essays inside one file; cross-link
  between separate quadrant pages instead.
- **One developer house style per repo.** In `.vale.ini`, enable **`Microsoft`**
  (natural default for `.NET 8--10`) **OR** **`Google`** -- never both on the
  same glob. Likewise, never mix `dotnet/runtime` 4-space Allman C# formatting
  with Google 2-space K&R C# formatting.
- **Human legal review gate (`ISO 24495-2`).** Always layer a plain summary
  above exact binding legal/license text and flag simplified legal prose for
  human legal review before release.
- **Use `npx`, never `npm`.** Run Markdown linting via
  `npx markdownlint-cli2` rather than global `npm` installs.

## How to Use This Skill

1. Decide what kind of artifact you are creating or revising: page structure
   (Diataxis), requirement clause (EARS), readability/policy summary
   (ISO 24495), or CI house-style linting (Microsoft vs. Google).
2. Read the **single matching** reference from the **Capability Index** below.
3. Start new documents from the templates in `assets/` and inspect the worked
   before/after files in [examples/README.md](examples/README.md).
4. Walk the **Pre-Flight Checklist** before publishing or approving docs.

## Mental Model (5 Invariants You Must Hold)

1. **Action vs. Cognition x Learning vs. Working.** Diataxis separates
   **Tutorials** (guided win), **How-To Guides** (task recipe), **Reference**
   (uniform factual lookup), and **Explanation** (concepts and trade-offs).
2. **One testable behavior per EARS clause.** Order complex clauses strictly as
   `WHERE -> WHILE -> WHEN / IF...THEN -> The <system> MUST <measurable
   response>`. Map failure paths to `IF...THEN`.
3. **Reader outcome beats raw grade-level scores.** `ISO 24495-1` checks four
   outcomes: **Relevant**, **Findable**, **Understandable**, and **Usable**.
4. **Offload mechanical checks to CI.** `Vale` + `npx markdownlint-cli2` catch
   ~50--75% of casing, tense, passive-voice, and formatting drift deterministically.
5. **Preserve standalone specialized styles outside this core.** Keep 20-word
   `STE100` procedural caps, `AP` vs. `CMOS`, anti-slop voice checks, and UI
   `WCAG` guidance separate when those specialized modes are explicitly chosen.

## Capability Index

- [01_diataxis_four_quadrants.md](references/01_diataxis_four_quadrants.md):
  Action/Cognition x Learning/Working axes, classification heuristics,
  `quadrant:` frontmatter standard, "shifting gears" split example, and audit
  checklist.
- [02_ears_and_rfc2119_requirements.md](references/02_ears_and_rfc2119_requirements.md):
  5 canonical EARS templates (Ubiquitous, `WHEN`, `WHILE`, `WHERE`,
  `IF...THEN`), ordered complex clauses, uppercase RFC 2119 definitions,
  `.NET 8--10` canonical examples, and mapping clauses 1:1 to tests.
- [03_iso24495_plain_language.md](references/03_iso24495_plain_language.md):
  `ISO 24495-1` 4 reader-outcome pillars, `ISO 24495-2` legal/compliance
  layering with mandatory human legal review, before/after license notice, and
  paywall hygiene rules.
- [04_microsoft_vs_google_and_vale.md](references/04_microsoft_vs_google_and_vale.md):
  Mutually exclusive `Microsoft` vs. `Google` comparison table, C# formatting
  alignment (`Allman` vs. `K&R`), `Vale` + `npx markdownlint-cli2` CI commands,
  and verification checklist.

## Bundled Templates & Worked Examples

- Templates (`assets/`):
  - [assets/tutorial-template.md](assets/tutorial-template.md)
  - [assets/howto-template.md](assets/howto-template.md)
  - [assets/reference-template.md](assets/reference-template.md)
  - [assets/explanation-template.md](assets/explanation-template.md)
  - [assets/ears-template.md](assets/ears-template.md)
  - [assets/.vale.ini](assets/.vale.ini)
- Worked examples: [examples/README.md](examples/README.md)
  - `examples/worked_rewrite/before_after_spec.md`: Complete worked rewrite
    converting a mixed-mode vague requirement page into a clean Diataxis
    `how-to` header, testable `EARS` + `RFC 2119` clauses, and plain-language
    license notice.
  - `examples/worked_rewrite/vale_google_excerpt.ini`: Minimal alternative
    `.vale.ini` snippet showing the `Google` house-style configuration.

## Common Task Workflows

1. **Splitting a bloated "everything about X" guide**: Classify paragraphs
   using `01`, copy the matching template from `assets/`, and cross-link the
   resulting quadrant pages.
2. **Hardening acceptance criteria or ADRs**: Rewrite vague verbs ("gracefully",
   "fast", "should support") into measurable `EARS` + uppercase `RFC 2119`
   clauses from `02` using `assets/ears-template.md`.
3. **Simplifying onboarding or license notices**: Apply the 4 pillars and
   legal-layering checklist from `03`; flag any legal summary for human review.
4. **Setting up doc CI linting**: Copy `assets/.vale.ini`, pick `Microsoft` OR
   `Google` exclusively, and run `vale` + `npx markdownlint-cli2`.

## Pre-Flight Checklist Before Declaring Work Done

- [ ] Every doc declares exactly one `quadrant:` (`tutorial`, `how-to`,
  `reference`, or `explanation`) with zero mixed-mode detours.
- [ ] Every requirement states one verifiable behavior, uppercase `RFC 2119`
  keyword, canonical `EARS` clause order, and concrete numeric units.
- [ ] Prose satisfies `ISO 24495-1` (relevant, findable, understandable,
  usable); unavoidable acronyms defined on first use.
- [ ] Legal/license summaries layer plain text *above* binding text and carry
  a human legal-review flag.
- [ ] `.vale.ini` enables `Microsoft` OR `Google` (never both); headings use
  sentence case; link text describes its destination (no "click here").
- [ ] CI uses `npx markdownlint-cli2` (never `npm`).

## Quick Selector Matrix

| Need | Use Inside This Skill | Keep Separate (Out of Scope) |
| --- | --- | --- |
| Split mixed tutorial/guide/API/essay pages | `01_diataxis_four_quadrants.md` + `assets/*-template.md` | Narrative vs. 20-word procedural `STE100` |
| Convert vague goals to testable specs | `02_ears_and_rfc2119_requirements.md` + `assets/ears-template.md` | Interactive Socratic requirements interviews |
| Improve readability & layer legal notices | `03_iso24495_plain_language.md` | Unreviewed replacement of binding legal text |
| Enforce developer doc style in CI | `04_microsoft_vs_google_and_vale.md` + `assets/.vale.ini` | `AP` vs. `CMOS`, anti-slop prose scanning |

## Complementary Specialized Checks

Keep these concerns deliberately independent when invoked separately:

- **Controlled-language procedures**: `ASD-STE100` 20-word imperative limits.
- **Journalism/academic copy**: `AP` vs. `CMOS` punctuation & citation rules.
- **Post-draft voice polish**: Pass 2 anti-slop cliche and em-dash scanning.
- **Visuals, ASCII & UI**: Diagramming, wireframing, WCAG UI CSS, PDF checks.

## Conventions Used Across This Skill

- **Diataxis**: Four-quadrant documentation taxonomy.
- **EARS**: Easy Approach to Requirements Syntax.
- **RFC 2119**: Normative requirement keywords (`MUST`, `MUST NOT`, `SHOULD`,
  `SHOULD NOT`, `MAY`).
- Copyrighted ISO text is never reproduced; only public high-level principles
  are summarized.
