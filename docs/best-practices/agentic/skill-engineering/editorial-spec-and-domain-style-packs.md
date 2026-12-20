# Editorial, Specification & Domain Style Packs

- **Domain**: `agentic-skills`
- **Target Scope**: Opt-in editorial, controlled-language, documentation-architecture, requirements, and UI design style packs for multi-stack repositories (`skills/`) and internal docs
- **Side**: Documentation Authoring / Requirements / UI Design Systems / CI Prose Linting
- **Justification Rubric**: [5-Pillar Methodology](../../methodology.md)
- **Primary Evidence**: `INV-010/02`, `INV-010/03`, `INV-010/04`, [`standards-and-multi-style-skill-authoring.md`](standards-and-multi-style-skill-authoring.md)

## 1. Context & When to Apply

Apply these practices when authoring opt-in **editorial, documentation,
requirements-specification, controlled-language, or UI/Blazor design style
packs** alongside multi-stack engineering skills (`.NET`, JVM/Kotlin, Native, Python, and Agentic workflows). Rather than dumping
house-style prose into always-on `AGENTS.md` or mixing contradictory standards
in one prompt, package each style as a focused, mutually exclusive pack backed
by deterministic CI linters (`Vale`, `markdownlint`, `axe-core`) and two-pass
workflows.

> **Paywall & Copyright Hygiene**: Commercial standards (`AP Stylebook`,
> `CMOS`, `ISO 24495-1/-2`, full `ASD-STE100` dictionary) are proprietary.
> Summarize high-level public principles, link to official docs, and use
> open-source linter packages -- never copy copyrighted word lists verbatim.

## 2. Decision & Justification Matrix ([+] vs. [ ] vs. [-])

| ID | Status | Practice / Pattern | Primary Pillars Driving Rating | Evidence |
| --- | --- | --- | --- | --- |
| `BP-01` | `[+]` | Enforce `Diataxis` 4-quadrant documentation separation (Tutorials / How-To / Reference / Explanation) | Maintainability, Correctness, Performance | `INV-010/02` Sec. 4.3 (`diataxis.fr`); `INV-008/04` |
| `BP-02` | `[+]` | Author testable requirements with `EARS` (5 templates) and ADRs with `MADR` + `RFC 2119` (`MUST`/`SHOULD`/`MAY`) | Correctness, Security, Maintainability | `INV-010/02` Sec. 4.3 (`EARS`, `MADR`, `RFC 2119`) |
| `BP-03` | `[+]` | Offload ~50--75% of mechanical editorial & plain-language checks to `Vale` & `markdownlint` CI linters | Correctness, Performance, Ops/Cost | `INV-010/02` Sec. 3, 5 (`vale.sh`) |
| `BP-04` | `[+]` | Govern UI/Blazor surfaces with a root `DESIGN.md` token contract, anti-UI-slop rubrics & `WCAG 2.2 AA` (`axe-core`) | Correctness, Maintainability, Ops/Cost | `INV-010/03` Family D (`DESIGN.md`, `WCAG 2.2`) |
| `CP-01` | `[ ]` | `ASD-STE100` Controlled English (<=20w procedural / <=25w descriptive) for `SKILL.md`, runbooks & safety specs | Correctness, Performance, Ops/Licensing | `INV-010/02` Sec. 4.2 (Issue 9, Jan 2025) |
| `CP-02` | `[ ]` | `ISO 24495-1/-2` plain language & mutually exclusive house guides (`Microsoft` vs. `Google` vs. `AP` vs. `CMOS`) | Maintainability, Ops/Licensing, Correctness | `INV-010/02` Sec. 4.1--4.2 (paywall bounds) |
| `CP-03` | `[ ]` | Two-pass anti-slop voice hygiene (`WP:AISIGNS` / `avoid-ai-writing`) run strictly as Pass 2 after reasoning | Correctness, Performance, Maintainability | `INV-010/02` Sec. 4.4; `INV-010/04` Sec. 3 |
| `AP-01` | `[-]` | Mixing `Diataxis` quadrants (architecture essays in tutorials; recipes in API reference) | Maintainability, Correctness, Performance | `INV-010/02` Sec. 4.3 ("shifting gears") |
| `AP-02` | `[-]` | Writing ambiguous "should support" requirements instead of verifiable `EARS` / `RFC 2119` clauses | Correctness, Security, Ops/Cost | `INV-010/02` Sec. 4.3 |
| `AP-03` | `[-]` | Generating generic AI-slop UIs or omitting `WCAG 2.2` target-size (`24x24px`), focus & contrast checks | Correctness, Ops/Cost, Maintainability | `INV-010/03` Family D (`SC 2.5.8`, `SC 2.4.11`) |
| `AP-04` | `[-]` | Relying on linter-less LLM prompts for exact `ASD-STE100` word-count or dictionary compliance | Correctness, Performance, Ops/Licensing | `INV-010/02` Sec. 4.2; `INV-010/04` (`IFScale`) |

## 3. Recommended Best Practices ([+]) & Conditional Patterns ([ ])

### `[+]` BP-01: Enforce `Diataxis` 4-Quadrant Documentation Separation
- **Why Best Practice**:
  - *Correctness/Concurrency*: Assigns every page a single reader mode along **Action vs. Cognition** x **Learning vs. Working** (`Tutorial`, `How-To`, `Reference`, `Explanation`), removing conflicting goals.
  - *Security*: Keeps operational security runbooks (`How-To`) crisp and executable instead of burying critical steps inside conceptual essays.
  - *Performance/Memory*: Lets coding agents load only the exact quadrant needed (e.g., `Reference` API specs without tutorial hand-holding), reducing token waste.
  - *Maintainability/AOT*: Maps naturally onto Hub-and-Spoke `SKILL.md` directories with cross-links between quadrants instead of sprawling mega-pages.
  - *Ops/Licensing/Cost*: Open framework (`diataxis.fr`); simple frontmatter (`quadrant:`) checks verify classification in CI.
- **Why Not Alternatives**: Monolithic "everything-in-one" READMEs force readers and agents to scan irrelevant narrative to locate one API signature or recovery command.

```yaml
# Frontmatter classification for Diataxis quadrant enforcement
title: "Configure mTLS Certificate Revocation"
quadrant: how-to   # tutorial | how-to | reference | explanation
target_dotnet: "net8.0;net9.0;net10.0"
```

### `[+]` BP-02: Write Testable Requirements with `EARS` & ADRs with `MADR` + `RFC 2119`
- **Why Best Practice**:
  - *Correctness/Concurrency*: `EARS`'s 5 canonical templates (`Ubiquitous`, `WHEN`, `WHILE`, `WHERE`, `IF...THEN`) force one verifiable behavior per sentence; uppercase `RFC 2119` keywords (`MUST`, `MUST NOT`, `SHOULD`, `MAY`) remove normative ambiguity.
  - *Security*: `IF...THEN` unwanted-behavior clauses capture exact failure bounds (e.g., oversized frames, expired JWTs) before code is written.
  - *Performance/Memory*: Short, deterministic clauses compile cleanly into acceptance tests, property tests, or `xUnit` assertions without re-interpreting vague prose.
  - *Maintainability/AOT*: `MADR` captures drivers, considered options, trade-offs, and consequences durably so teams stop re-litigating settled decisions.
  - *Ops/Licensing/Cost*: Open standards (`alistairmavin.com/ears`, `adr.github.io/madr`, `RFC 2119`); ~70--80% structurally verifiable via regex/section checks.
- **Why Not Alternatives**: Free-form "the system should gracefully handle errors and be fast" requirements cannot be tested, audited, or mapped to `HttpClient`/gRPC thresholds.

```markdown
## Requirements (EARS + RFC 2119)

- **REQ-01 (Unwanted Behavior)**: IF an incoming gRPC frame exceeds 4 MB, THEN the server MUST abort the call with `StatusCode.ResourceExhausted`.
- **REQ-02 (Event-Driven)**: WHEN a client presents an expired JWT bearer token, the API MUST return HTTP `401 Unauthorized`.
- **REQ-03 (State-Driven)**: WHILE the outbound circuit breaker is open, the `HttpClient` resilience handler MUST reject requests immediately.
```

### `[+]` BP-03: Offload ~50--75% of Mechanical Editorial Checks to `Vale` & `markdownlint`
- **Why Best Practice**:
  - *Correctness/Concurrency*: Deterministic markup-aware linters (`Vale`, `markdownlint`) enforce casing, terminology, banned buzzwords, sentence length, and formatting identically on every run.
  - *Security*: Eliminates unvetted ad-hoc regex scripts and blocks accidental copy-paste drift from sensitive/paywalled dictionaries.
  - *Performance/Memory*: Moves binary checks to **Layer 1 (0 prompt tokens)**, keeping LLM attention focused on technical accuracy and structure.
  - *Maintainability/AOT*: Produces reproducible CI exit codes and diff-friendly diagnostics across Windows, macOS, and Linux.
  - *Ops/Licensing/Cost*: Open source (`MIT` `Vale`, `npx markdownlint-cli2` -- never `npm`), using official open style packages (`Microsoft`, `write-good`, `proselint`).
- **Why Not Alternatives**: Prompting LLMs to count exact words, enforce Oxford commas, or check passive voice drifts silently on long outputs and wastes inference tokens.

```ini
# .vale.ini (minimal original CI gate -- choose Microsoft OR Google, never both!)
StylesPath = styles
MinAlertLevel = warning
Packages = Microsoft, write-good, proselint

[docs/**/*.md]
BasedOnStyles = Vale, Microsoft, write-good, proselint
```

### `[+]` BP-04: Govern UI/Blazor Surfaces with `DESIGN.md`, Anti-UI-Slop & `WCAG 2.2 AA`
- **Why Best Practice**:
  - *Correctness/Concurrency*: Machine-verifiable `WCAG 2.2 AA` invariants -- `4.5:1` normal text contrast (`3:1` large text/UI), **SC 2.5.8** `>= 24x24 CSS px` target size (`44x44px` touch preferred), and **SC 2.4.11** focus-not-obscured -- catch real usability failures automatically.
  - *Security*: Prevents deceptive/obscured security controls, missing focus indicators, and unreadable warning banners.
  - *Performance/Memory*: Keeping brand tokens (color roles, typography scale, spacing grid, radii) in a root `DESIGN.md` loads strictly during UI/Blazor tasks (`Layer 2`), never polluting backend API turns.
  - *Maintainability/AOT*: Anti-UI-slop tiered gates ban nested card soup, low-contrast muted text, and decorative badges carrying no state, producing cohesive `.NET 8/9/10` Blazor/Razor UIs.
  - *Ops/Licensing/Cost*: Automated `axe-core` / Playwright checks in CI catch regressions far cheaper than manual accessibility audits.
- **Why Not Alternatives**: Vague prompts like *"make the Blazor dashboard look modern and accessible"* produce generic purple-gradient card grids with broken focus traps and undersized tap targets.

```markdown
# DESIGN.md (minimal root UI token contract excerpt)
## Tokens
- Color roles: `--surface: #FFFFFF`, `--text: #111827` (contrast >= 15:1), `--primary: #1D4ED8`
- Spacing grid: 4px base (`8px`, `16px`, `24px`, `32px`); max 1 primary CTA per view
- Accessibility (`WCAG 2.2 AA`): min `24x24px` interactive targets; `scroll-padding-top` >= sticky header height; visible `:focus-visible` ring
```

### `[ ]` CP-01: `ASD-STE100` Controlled English for `SKILL.md`, Runbooks & Safety Specs
- **Apply Only When**: Authoring agentic `SKILL.md` steps, incident runbooks, migration SOPs, or safety-critical instructions where ambiguity causes expensive mistakes (especially ESL/international teams).
- **Do NOT Apply When**: Writing empathetic user onboarding, conceptual `Diataxis` *Explanation* essays, marketing copy, or narrative blog posts -- or without pairing a deterministic sentence-length/vocabulary checker.
- **Why Conditional**:
  - *Correctness/Concurrency*: Issue 9 (Jan 2025) enforces **20-word procedural / 25-word descriptive caps**, active imperative verbs, and one-word-one-meaning precision, maximizing agent instruction compliance per token.
  - *Security*: Removes ambiguous hedging in incident/security procedures.
  - *Performance/Memory*: Tighter prose shrinks `SKILL.md` token footprint noticeably.
  - *Maintainability/AOT*: Can sound mechanical or robotic in discursive docs.
  - *Ops/Licensing/Cost*: The official `ASD-STE100` dictionary requires respecting copyright/registration; summarize principles and enforce custom open linter rules rather than redistributing the dictionary.

### `[ ]` CP-02: `ISO 24495-1/-2` Plain Language & Mutually Exclusive House Guides
- **Apply Only When**: Standardizing audience-facing docs, legal/policy notices (`ISO 24495-2` layering + human legal review), or org copy under **exactly ONE** house guide (`Microsoft` for `.NET` docs, **OR** `Google`, **OR** `AP`, **OR** `CMOS NB`/`AD`).
- **Do NOT Apply When**: Stacking multiple house guides simultaneously (e.g., `AP` no-Oxford-comma vs. `CMOS` mandatory-Oxford-comma; `Microsoft` vs. `Google` terminology), or pasting paywalled stylebooks into prompts.
- **Why Conditional**:
  - *Correctness/Concurrency*: Conflicting punctuation/citation rules cause models to oscillate mid-document.
  - *Security*: Over-simplifying mandatory legal clauses in `ISO 24495-2` summaries can alter legal obligations -- require human legal review.
  - *Performance/Memory*: Load house guides as opt-in **Stage B** packs only when drafting external copy.
  - *Maintainability/AOT*: `ISO 24495-1` optimizes for *reader outcome* (Relevant, Findable, Understandable, Usable) rather than naive word-count gaming.
  - *Ops/Licensing/Cost*: `AP`, `CMOS`, and `ISO 24495-1/-2` are paywalled; cite official sources and rely on open `Vale` packages where available.

### `[ ]` CP-03: Two-Pass Anti-Slop Voice Hygiene (`WP:AISIGNS` / `avoid-ai-writing`)
- **Apply Only When**: Polishing external docs, release notes, PR descriptions, or summaries **strictly in Stage B (Pass 2)** after technical correctness is finalized and deterministic `Vale` blacklists have run.
- **Do NOT Apply When**: Generating complex `.NET` architecture/code in Pass 1 (single-pass stacking degrades reasoning), or enforcing brittle outdated quotas (e.g., banning every single em-dash unconditionally).
- **Why Conditional**:
  - *Correctness/Concurrency*: Separates factual precision (Pass 1) from tone cleanup (Pass 2) per `Self-Refine` (`INV-010/04` `W06`), ensuring stylistic edits never corrupt code identifiers or technical claims.
  - *Security*: Pass 2 diff review verifies no security caveats or disclaimers were accidentally pruned.
  - *Performance/Memory*: Costs a second lightweight pass -- skip on raw internal debug logs or machine-consumed JSON.
  - *Maintainability/AOT*: Cuts synthetic buzzwords (`"delve"`, `"seamless"`, `"pivotal"`), manufactured `"not X, but Y"` parallelisms, and throat-clearing intros cleanly.
  - *Ops/Licensing/Cost*: Open community principles (`WP:AISIGNS`) + `Vale` `proselint`/`write-good` rules add minimal CI overhead.

## 4. Non-Best-Practices & Anti-Patterns ([-])

### `[-]` AP-01: Mixing `Diataxis` Quadrants ("Shifting Gears")
- **What It Looks Like**: Injecting long architectural rationale essays into step-by-step quickstart tutorials, or mixing troubleshooting recipes inside dry API parameter reference tables (`INV-010/02` Sec. 4.3).
- **Why It Is a Bad Practice**: Confuses learners, slows experienced lookup users, inflates agent context with irrelevant sections (Maintainability/Performance), and blurs acceptance checks (Correctness).
- **Replace With**: One quadrant per page with explicit `quadrant:` frontmatter and cross-links between pages (`BP-01`).

### `[-]` AP-02: Ambiguous "Should Support" Requirements
- **What It Looks Like**: *"The service should gracefully support large uploads, handle auth errors appropriately, and respond quickly."*
- **Why It Is a Bad Practice**: Untestable, hides missing security limits (e.g., upload caps, status codes, circuit-breaker behavior -- Correctness/Security), and triggers costly rework during implementation/QA (Ops/Cost).
- **Replace With**: Concrete `EARS` templates + uppercase `RFC 2119` keywords with measurable thresholds (`BP-02`).

### `[-]` AP-03: Generic AI-Slop UIs & Missing `WCAG 2.2 AA` Gates
- **What It Looks Like**: Unspecified Blazor/Razor UI prompts producing nested card grids, low-contrast muted gray text, sticky headers covering focused inputs, and `<24x24px` icon buttons (`INV-010/03` Family D).
- **Why It Is a Bad Practice**: Fails accessibility compliance (`SC 2.5.8`, `SC 2.4.11`, contrast), breaks keyboard/touch usability (Correctness/Ops), and creates inconsistent brand aesthetics (Maintainability).
- **Replace With**: Root `DESIGN.md` token contract + anti-UI-slop review rubric + automated `axe-core` CI checks (`BP-04`).

### `[-]` AP-04: Linter-Less LLM Prompts for Exact Word-Count / Dictionary Compliance
- **What It Looks Like**: Relying solely on a prompt saying *"Follow ASD-STE100 strictly: every procedural sentence must be <=20 words using only approved words"* with zero validator script or `Vale` config (`INV-010/02`, `INV-010/04` `IFScale`).
- **Why It Is a Bad Practice**: LLMs miscount sentence lengths and leak unapproved synonyms under high rule density (Correctness), burn extra tokens self-correcting (Performance), and risk copying copyrighted dictionary text into prompts (Ops/Licensing).
- **Replace With**: Offload length/vocabulary/blacklist checks to `Vale` or a deterministic Python/PowerShell validator script (`BP-03`, `CP-01`).

## 5. Production Hardening & Review Checklist

- [ ] Every documentation page declares a single `Diataxis` quadrant (`tutorial` / `how-to` / `reference` / `explanation`) and cross-links others instead of mixing modes.
- [ ] Functional/security requirements use `EARS` templates + uppercase `RFC 2119` keywords with measurable limits; significant decisions use `MADR`.
- [ ] `.vale.ini` (choosing **one** house style: `Microsoft` **OR** `Google`, never both) and `npx markdownlint-cli2` run in CI for Layer 1 prose checks.
- [ ] UI/Blazor repositories include a root `DESIGN.md` token contract and CI `axe-core` checks verifying contrast, `>=24x24px` targets (`SC 2.5.8`), and focus visibility (`SC 2.4.11`).
- [ ] `ASD-STE100` word caps (`<=20w` procedural / `<=25w` descriptive) are paired with a deterministic script/linter, never prose-only prompts.
- [ ] Anti-slop (`WP:AISIGNS` / `avoid-ai-writing`) runs strictly as **Stage B (Pass 2)** after technical accuracy is confirmed.
- [ ] Zero copyrighted/paywalled word lists (`AP`, `CMOS`, `ISO 24495`, `ASD-STE100` dictionary) are copied verbatim into skills or repos.
- [ ] All `.NET` documentation and skill pack examples target `<= .NET 10` (`.NET 8 / 9 / 10`).

## 6. Source Citations

- Methodology: [`../methodology.md`](../../methodology.md)
- Multi-Style Skill Authoring: [`standards-and-multi-style-skill-authoring.md`](standards-and-multi-style-skill-authoring.md)
- Editorial, Doc & Spec Style Skills: `INV-010/02`
- Engineering, Testing & Design Style Skills: `INV-010/03`
- Multi-Style Authoring, Layering & Selection: `INV-010/04`
