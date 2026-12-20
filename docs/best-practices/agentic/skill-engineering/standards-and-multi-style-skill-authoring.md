# Style Standards, Layering & Multi-Style Skill Authoring

- **Domain**: `agentic-skills`
- **Target Scope**: Multi-style deliverable skills (`skills/` across all `14` active scopes), opt-in editorial/testing/design style packs, and internal workspace meta-skills
- **Side**: Agentic Instruction Architecture / Style Governance / Evaluation
- **Justification Rubric**: [5-Pillar Methodology](../../methodology.md)
- **Primary Evidence**: `INV-010/01`, `INV-010/02`, `INV-010/03`, `INV-010/04`, `INV-008`, `INV-013/01`, `INV-013/04`

## 1. Context & When to Apply

Apply these practices when scaling a skill library beyond a handful of reference
routers into **multiple style flavors** -- combining structural patterns (Router,
Two-Pass Critic, Script-Backed, Inversion/Socratic, Gated Pipeline), editorial/spec
standards (`ASD-STE100`, `Diataxis`, `EARS`, `MADR`/`RFC 2119`, `Microsoft`/`Google`,
`AP`/`CMOS`, anti-slop), and engineering/testing/UI philosophies (`Chicago` vs.
`London` TDD, `TigerStyle`, Functional Core, `DESIGN.md`, `WCAG 2.2`). Every language ecosystem
follows its pinned GA baseline in [`methodology.md`](../../methodology.md) (for `.NET`,
target `.NET 8 / 9 / 10` only).

## 2. Decision & Justification Matrix ([+] vs. [ ] vs. [-])

| ID | Status | Practice / Pattern | Primary Pillars Driving Rating | Evidence |
| --- | --- | --- | --- | --- |
| `BP-01` | `[+]` | Partition rules across the 4-layer Verifiability vs. Nuance split (Machine -> Path-Scoped -> On-Demand -> Lean `AGENTS.md`) | Performance, Correctness, Maintainability | `INV-010/04` Sec. 2 (ETH `+20%` bloat, `W01`--`W03`, `W10`--`W12`) |
| `BP-02` | `[+]` | Decouple generation/reasoning from style enforcement via the Two-Stage Separation Protocol / Two-Pass Critic | Correctness, Performance, Maintainability | `INV-010/01` Sec. 4.2; `INV-010/02` Sec. 3; `INV-010/04` (`ManyIFEval`, `Self-Refine`) |
| `BP-03` | `[+]` | Pair verifiable style & safety rules with deterministic linters/analyzers (`Vale`, Roslyn, `BannedSymbols.txt`, `ArchUnitNET`, `axe-core`) | Correctness, Security, Ops/Cost | `INV-010/01` Sec. 4.3; `INV-010/02` (Vale ~50--75%); `INV-010/03` Sec. 3 |
| `BP-04` | `[+]` | Use Inversion (Socratic Intake) & Gated Pipelines for ambiguous or high-stakes design/migration tasks | Correctness, Security, Ops/Cost | `INV-010/01` Sec. 4.4--4.5 (`superpowers`, ADK Inversion/Pipeline) |
| `BP-05` | `[+]` | Author multi-style skill flavors (`F1`--`F6`) from one canonical knowledge base with mutual `DO NOT USE FOR:` contracts | Maintainability, Correctness, Performance | `INV-010/04` Sec. 6 (`find-overlaps`, trigger evals, `F1`--`F6`) |
| `BP-06` | `[+]` | Write `SKILL.md` prose with controlled-language caps (`ASD-STE100` <=20w imperatives), `RFC 2119` keywords & positive replacements | Correctness, Performance, Maintainability | `INV-010/02` Sec. 4.2--4.3; `INV-010/04` (`IFScale`, Pink Elephant) |
| `BP-07` | `[+]` | Embed judgment-first STRIDE/Red-Flags tables, silent-failure checklists & cross-harness explicit `SKILL.md` read notices | Security, Correctness, Maintainability | `INV-013/01`, `04` (`secure-dotnet-skills`, `SSW.VSA`, `dotnet-advisor`) |
| `CP-01` | `[ ]` | Single-pass Pure Directive for short (`<1,500`-word) prose, templates, or low-risk style guides | Performance, Ops/Cost, Correctness | `INV-010/01` Sec. 4.1; `INV-010/02` Sec. 3 |
| `CP-02` | `[ ]` | Mutually exclusive testing-school or editorial style packs installed strictly one-at-a-time per repo/profile | Correctness, Maintainability, Ops/Cost | `INV-010/02` (`AP` vs. `CMOS`); `INV-010/03` (`Chicago` vs. `London`); `INV-010/04` |
| `CP-03` | `[ ]` | Adversarial multi-persona panels & cyclic Red-Green-Refactor loops (capped cycles) for high-risk PRs/core code | Security, Correctness, Ops/Cost | `INV-010/01` Sec. 4.2; `INV-010/03` (`obra/superpowers` TDD, `Stryker.NET`) |
| `AP-01` | `[-]` | Loading heavy negative-constraint style rules during deep debugging or architecture reasoning | Correctness, Performance | `INV-010/04` (`ManyIFEval` `(acc)^n`, `Lost in the Middle`, Pink Elephant) |
| `AP-02` | `[-]` | Installing overlapping or contradictory style skills with broad triggers | Correctness, Maintainability, Ops/Cost | `INV-010/02`; `INV-010/03`; `INV-010/04` smells `S01`--`S12`; `INV-008/02` P01/P08 |
| `AP-03` | `[-]` | Putting subjective "vibe" prose in linter-less skills or dumping verifiable rules into always-on `AGENTS.md` | Performance, Correctness, Ops/Cost | `INV-010/02` Sec. 3; `INV-010/04` Sec. 2 (ETH `AGENTS.md` bloat) |
| `AP-04` | `[-]` | Duplicating canonical domain knowledge across style variants instead of referencing one source of truth | Maintainability, Correctness, Ops/Cost | `INV-010/04` Sec. 6D; `INV-008/04` P04 (SSoT) |
| `AP-05` | `[-]` | Conflating ADK knowledge "Tool Wrappers" with executable CLI wrappers, or copying paywalled specs verbatim | Security, Ops/Licensing, Maintainability | `INV-010/01` Sec. 5 (naming collision); `INV-010/02` Sec. 1 (paywall note) |
| `AP-06` | `[-]` | Conflating C# code `slopwatch` gates with prose `anti-slop`, or shipping unfiltered flat catalogs (`50` pairs `>=40%`) | Security, Correctness, Performance | `INV-013/01` (`managedcode/catalog/`); `INV-013/04` (`slopwatch`) |

## 3. Recommended Best Practices ([+]) & Conditional Patterns ([ ])

### `[+]` BP-01: Partition Rules Across the 4-Layer Verifiability vs. Nuance Split
- **Why Best Practice**:
  - *Correctness/Concurrency*: Assigns each rule to the most deterministic mechanism capable of enforcing it (compilers/linters cannot drift or forget).
  - *Security*: Guarantees banned APIs (`FromSqlRaw`, `BinaryFormatter`), secret leaks, and architecture boundaries fail the build rather than relying on probabilistic prompting.
  - *Performance/Memory*: Layer 1 rules cost **0 prompt tokens**; Layer 2 loads only on matching paths; Layer 3 loads on task match; Layer 4 (`AGENTS.md`) stays ruthlessly lean (~60--150 lines), avoiding ETH Zurich's observed `+20%` inference overhead (`INV-010/04` `W03`).
  - *Maintainability/AOT*: Keeps repo invariants, UI tokens (`DESIGN.md`), and task playbooks cleanly separated with zero contradiction.
  - *Ops/Licensing/Cost*: Lowers per-turn token spend while raising CI gate determinism.
- **Why Not Alternatives**: Monolithic `AGENTS.md` files suffer U-shaped "Lost in the Middle" decay (`INV-010/04` `W02`) and inject irrelevant conventions into unrelated tasks.

```text
Layer 1 (0 prompt tokens): .editorconfig, Directory.Build.props, Roslyn, BannedSymbols.txt, Vale, scripts/*.py
Layer 2 (path-scoped):     .github/instructions/*.instructions.md (narrow globs), DESIGN.md
Layer 3 (on-demand):       skills/<name>/SKILL.md (Tier 1 ~50-100t; Tier 2 <=300L) + 1-hop references/
Layer 4 (always-on):       AGENTS.md (~60-150L: build/test commands, security boundaries, repo layout)
```

### `[+]` BP-02: Decouple Reasoning from Style Enforcement (Two-Stage Separation Protocol)
- **Why Best Practice**:
  - *Correctness/Concurrency*: Multi-constraint compliance compounds multiplicatively as `(acc)^n` (`ManyIFEval`, `INV-010/04` `W05`); separating generation from critique (`Self-Refine`, `W06`) yielded ~20% average quality gains.
  - *Security*: Dedicated read-only Pass 2 auditors catch OWASP/concurrency issues without rubber-stamping code they just wrote.
  - *Performance/Memory*: Keeps Pass 1 attention focused on architecture, algorithms, and edge cases; Pass 2 loads only the targeted rubric/style pack.
  - *Maintainability/AOT*: The same generator skill works cleanly with swappable Pass 2 rubrics (security, AOT, `ASD-STE100`, anti-slop).
  - *Ops/Licensing/Cost*: Avoids expensive rework loops caused by style-distracted logic bugs.
- **Why Not Alternatives**: Single-pass "design the distributed system AND obey 40 prose/formatting rules AND check OWASP" degrades both technical correctness and rule fidelity simultaneously.

```markdown
## Two-Stage Protocol

- **Stage A (Reason & Draft)**: Produce the technical solution or code using ONLY functional, API, and safety invariants. Do not load editorial/anti-slop rubrics yet.
- **Stage B (Verify & Restyle)**: Run deterministic linters (`dotnet build`, `vale`, validator scripts), then apply the targeted critic/style pass reporting `BLOCK` / `CONCERNS` / `CLEAN` and minimal diffs.
```

### `[+]` BP-03: Pair Verifiable Style Rules with Deterministic Linters & Analyzers
- **Why Best Practice**:
  - *Correctness/Concurrency*: ~50--75% of editorial house rules (`Vale`, `markdownlint`) and syntactic/API/layer rules (`.editorconfig`, `BannedApiAnalyzers`, `VSTHRD*`, `Meziantou.Analyzer`, `ArchUnitNET`, `axe-core`) are binary and machine-checkable (`INV-010/02`, `INV-010/03`).
  - *Security*: Catches ReDoS (`MA0009`), SQLi (`FromSqlRaw`), weak contrast (`WCAG 2.2`), and unannotated AOT reflection (`IL2026`/`IL3050`) reliably.
  - *Performance/Memory*: Eliminates fragile LLM token counting (e.g., exact 20-word `ASD-STE100` sentence limits) and keeps scripts outside context.
  - *Maintainability/AOT*: Produces reproducible CI exit codes instead of subjective prose debates.
  - *Ops/Licensing/Cost*: Free/OSS CLI tools (`MIT` / `Apache-2.0`) run locally and in CI with predictable cost; still vet untrusted analyzer/script packages before build execution.
- **Why Not Alternatives**: Pure-prose prompts instructing an LLM to count words, verify Oxford commas, or enforce namespace dependency graphs silently drift on long outputs.

### `[+]` BP-04: Use Inversion (Socratic Intake) & Gated Pipelines for Ambiguous or High-Stakes Tasks
- **Why Best Practice**:
  - *Correctness/Concurrency*: ADK's **Inversion** pattern stops the agent from inventing requirements before key constraints (`.NET <= 10`, AOT, license, throughput, consistency) are confirmed (`INV-010/01` Sec. 4.4).
  - *Security*: Hard Stop-Gates require explicit human approval before destructive migrations, schema changes, or external side effects (`INV-010/01` Sec. 4.5).
  - *Performance/Memory*: Prevents wasting thousands of tokens generating the wrong architecture twice.
  - *Maintainability/AOT*: Captures confirmed decisions durably in `MADR` ADRs or `EARS` specs before coding begins.
  - *Ops/Licensing/Cost*: Cuts rework sharply on greenfield designs and multi-service migrations.
- **Why Not Alternatives**: Blind immediate code generation silently locks in wrong assumptions (e.g., EF Core on Native AOT, wrong broker, or wrong testing school).

```markdown
## Intake Gate (DO NOT Write Code Until Answered)

1. Target runtime & AOT requirement (`.NET 8 / 9 / 10`; JIT vs. `PublishAot`)?
2. Consistency & durability window (in-process ms vs. saga vs. multi-year workflow)?
3. Trust boundary (internal mTLS vs. public edge) and throughput/payload bounds?
Output a 1-page `MADR` summary and wait for confirmation before scaffolding.
```

### `[+]` BP-05: Author Multi-Style Flavors from One Canonical Source with Mutual Exclusions
- **Why Best Practice**:
  - *Correctness/Concurrency*: Projecting `docs/best-practices/` into separate, non-overlapping flavors (`F1` Reference Router, `F2` Two-Pass Critic, `F3` Script/Analyzer-Backed, `F4` Socratic Architect, `F5` Opt-In TDD Pipelines, `F6` Spec/Doc-Style Packs) keeps each flavor coherent and collision-free (`INV-010/04` Sec. 6).
  - *Security*: Isolates read-only auditors (`F2`) from mutating generators (`F1`) and privileged CLI/script wrappers (`F3`).
  - *Performance/Memory*: Loads only the flavor needed for the current phase rather than bundling all modes into a `>500L` mega-skill.
  - *Maintainability/AOT*: Preserves a single source of truth; updating a `BP`/`CP`/`AP` doc identifies every derived flavor requiring re-review.
  - *Ops/Licensing/Cost*: Verified statically via `<50%` keyword overlap checks and `>=20`-prompt trigger/dormancy suites (`INV-010/04` `W13`, `W14`).
- **Why Not Alternatives**: Cramming reference docs, critic rubrics, TDD rituals, and house-style rules into one skill creates hybrid sprawl, contradictions, and constant false activations.

```yaml
# F1 (Implementation) vs. F2 (Read-Only Critic) mutual exclusion (<=1,024 chars, zero XML tags)
name: dotnet-security-review
description: >-
  Run a read-only, two-pass security audit of existing ASP.NET Core (.NET 8 to
  .NET 10) code and report prioritized findings. USE FOR: PR reviews, OWASP,
  auth/TLS/secret/parser DoS audits without modifying files. DO NOT USE FOR:
  implementing new auth features (use dotnet-auth-and-security).
license: MIT
```

### `[+]` BP-06: Apply Controlled-Language & Positive-Framing Prose Discipline in `SKILL.md`
- **Why Best Practice**:
  - *Correctness/Concurrency*: `ASD-STE100` principles (<=20-word procedural imperatives, 1-word-1-meaning, active voice) plus uppercase `RFC 2119` keywords (`MUST`, `SHOULD`, `MAY`) remove ambiguity per line (`INV-010/02` Sec. 4.2--4.3).
  - *Security*: Positive replacement framing (`"Use X instead of Y"`) avoids Pink Elephant negative-constraint echo (`INV-010/04` `W09`) where repeating forbidden idioms primes the model to emit them.
  - *Performance/Memory*: Maximizes instruction density per Tier 2 token, staying well below `IFScale` omission-decay thresholds (`W04`).
  - *Maintainability/AOT*: Explicitly distinguishes **Reference/Router** (ADK's knowledge "Tool Wrapper") from **Tool/CLI Wrapper** (`INV-010/01` Sec. 5), preventing conflated trust models.
  - *Ops/Licensing/Cost*: Summarizes public principles rather than copying paywalled standards (`AP`, `CMOS`, `ISO 24495`, `ASD-STE100` dictionary).
- **Why Not Alternatives**: Flowery, hedging narrative prose ("you should generally try to avoid perhaps using...") wastes context tokens and blurs mandatory vs. optional rules.

### `[+]` BP-07: Judgment-First STRIDE / Red-Flags, Silent-Failure Checklists & Cross-Harness Read Notices
- **Why Best Practice**:
  - *Security*: Ordered STRIDE walkthroughs and `Signal | Why It Matters` red-flag tables (validated in `tunahanaliozturk/secure-dotnet-skills`, `0` overlap, `57--90L`, `INV-013/01`, `04`) train reviewers to spot subtle auth/cloud flaws faster than prose walls.
  - *Correctness/Concurrency*: Compact *"Compiles cleanly, tests still pass, fails silently"* checklists (validated in `SSW.VerticalSliceArchitecture/add-slice`) catch missing route groups, dropped `return` statements, and unregistered converters missed by green builds.
  - *Performance/Memory*: High signal-to-line ratio keeps review skills under `100` lines without bloated filler.
  - *Maintainability/AOT*: Explicit cross-harness read notices (`dotnet-advisor` pattern in `novotnyllc/dotnet-artisan`) remind agents that naming a sibling skill in prose does **not** auto-load it across Codex/Claude harnesses -- agents must explicitly read the target `SKILL.md`.
  - *Ops/Licensing/Cost*: Improves defect detection per turn with zero extra runtime dependencies.
- **Why Not Alternatives**: Generic "check security" prompts miss real failure signatures, and implicit cross-skill references silently drop instructions on harnesses without auto-chaining.

### `[ ]` CP-01: Single-Pass Pure Directive for Short (`<1,500`-Word) Low-Risk Outputs
- **Apply Only When**: Generating short, low-stakes, templated artifacts (release notes, internal memos, brief PR summaries) with no conflicting constraints.
- **Do NOT Apply When**: Producing high-stakes specs, security-sensitive `.NET` code, long-form docs (`>1,500` words), or outputs governed by strict word/dictionary standards.
- **Why Conditional**:
  - *Performance/Ops*: Saves 1--2 turns and critic overhead when single-pass fidelity is already adequate.
  - *Correctness*: Still suffers mild drift on long outputs; escalate to `BP-02` / `BP-03` whenever defect cost matters.

### `[ ]` CP-02: Mutually Exclusive Testing-School or Editorial Style Packs (One-at-a-Time)
- **Apply Only When**: A repository commits to a single opinionated philosophy (e.g., `Chicago` OR `London` TDD; `AP` OR `CMOS` `NB`/`AD`; `Microsoft` OR `Google` house style; `Vertical Slice` OR `Clean` `ArchUnitNET` rules) via an opt-in plugin/profile.
- **Do NOT Apply When**: Bundling opposing philosophies into the same default auto-trigger plugin pack.
- **Why Conditional**:
  - *Correctness/Maintainability*: Each pack is coherent on its own (`INV-010/02`, `INV-010/03`), yet directly contradicts its sibling (Oxford comma, brace style, mocking boundaries).
  - *Ops/Cost*: Profile-level opt-in prevents silent oscillation without deleting legitimate team preferences.

### `[ ]` CP-03: Adversarial Multi-Persona Panels & Cyclic Red-Green-Refactor Loops
- **Apply Only When**: Auditing high-risk PRs/architectures (multi-persona: *Saboteur*, *Security Auditor*, *New Hire*, *Architect*) or implementing core domain logic with explicit test gates (`obra/superpowers` TDD, optional `Stryker.NET` mutation ratchet).
- **Do NOT Apply When**: Editing trivial config/typos, or running without explicit cycle caps (cap review panels at 2 passes; cap TDD/fix retries explicitly).
- **Why Conditional**:
  - *Security/Correctness*: Independent lenses surface blind spots missed by single-pass reviews (`INV-010/01` Sec. 4.2).
  - *Ops/Cost*: Multiplies turn count, latency, and token spend (`3x--6x`) -- reserve for changes whose blast radius justifies it.

## 4. Non-Best-Practices & Anti-Patterns ([-])

### `[-]` AP-01: Loading Heavy Negative-Constraint Style Rules During Deep Reasoning
- **What It Looks Like**: Injecting 40+ anti-slop bans, em-dash quotas, and formatting prohibitions directly into the primary coding/architecture prompt.
- **Why It Is a Bad Practice**: Triggers the Curse of Instructions (`(acc)^n` decay, `ManyIFEval`) and Pink Elephant echo (`INV-010/04` `W05`, `W09`), simultaneously degrading technical correctness and causing forbidden phrases/patterns to leak into drafts.
- **Replace With**: Two-Stage Separation Protocol (`BP-02`) with positive replacement tables (`BP-06`).

### `[-]` AP-02: Installing Overlapping or Contradictory Style Skills with Broad Triggers
- **What It Looks Like**: Co-installing `AP` + `CMOS`, `Chicago` + `London` TDD, Google C# (2-space K&R) + `dotnet/runtime` (4-space Allman), or two vague `.NET` style skills without mutual exclusions (`INV-010/02`, `INV-010/03`, `INV-010/04` smells `S01`--`S12`; `INV-008/02` P01/P08).
- **Why It Is a Bad Practice**: Causes nondeterministic hijacking, flipping conventions mid-PR, and contradictory review feedback (Correctness, Maintainability, Ops/Cost).
- **Replace With**: Opt-in mutually exclusive style packs (`CP-02`) with mirrored `DO NOT USE FOR:` contracts (`BP-05`) and automated overlap/trigger checks.

### `[-]` AP-03: Putting Subjective "Vibe" Prose in Linter-less Skills or Verifiable Rules in `AGENTS.md`
- **What It Looks Like**: Writing `"make it sound punchy and natural"` with zero examples/rubric, or stuffing indentation, banned API lists, and word-count caps into always-on `AGENTS.md`.
- **Why It Is a Bad Practice**: Unverifiable vibe prose produces inconsistent outputs; always-on verifiable rules waste tokens on every turn (`+20%` cost per ETH Zurich `W03`) and still underperform deterministic CI tools (Performance, Correctness, Ops/Cost).
- **Replace With**: Layer 1 linters/analyzers (`BP-03`) for verifiable checks, few-shot concrete before/after rubrics in Layer 3, and a lean `AGENTS.md` (`BP-01`).

### `[-]` AP-04: Duplicating Canonical Domain Knowledge Across Style Variants
- **What It Looks Like**: Copy-pasting the same `.NET <= 10` security or EF Core facts across a router skill, a critic skill, a Socratic skill, and a TDD skill.
- **Why It Is a Bad Practice**: Fixes land in one copy while others drift stale and emit conflicting guidance (Maintainability, Correctness, Ops/Cost; violates `INV-008/04` P04 SSoT).
- **Replace With**: Keep one canonical `docs/best-practices/` source of truth and regenerate/re-verify all derived flavors (`F1`--`F6`) together (`BP-05`).

### `[-]` AP-05: Conflating ADK Knowledge "Tool Wrappers" with CLI Wrappers or Reproducing Paywalled Specs
- **What It Looks Like**: Granting `allowed-tools` shell permissions to passive documentation cheat-sheets, or pasting copyrighted `AP Stylebook` / `CMOS` / `ISO 24495` / `ASD-STE100` word lists verbatim into `references/`.
- **Why It Is a Bad Practice**: Inflates attack surface unnecessarily (Security), creates ecosystem terminology confusion (`INV-010/01` Sec. 5), and violates copyright/redistribution terms (Ops/Licensing, `INV-010/02` Sec. 1).
- **Replace With**: Label passive knowledge skills as **Reference/Router** (`0` execution tools), isolate executable skills as **Tool/CLI Wrappers**, and summarize public principles or point to licensed/OSS `Vale` packages.

### `[-]` AP-06: Conflating C# Code `slopwatch` With Prose `anti-slop` or Shipping Unfiltered Flat Catalogs
- **What It Looks Like**: Treating editorial prose hygiene (`doc-style-anti-slop`) as a substitute for C# code-level anti-reward-hacking gates (`slopwatch`: `[Fact(Skip=...)]`, `#pragma warning disable`, empty `catch {}`, `Task.Delay` flakiness, global `<NoWarn>`, inline CPM `Version=`), OR installing an unfiltered 200-skill catalog wholesale.
- **Why It Is a Bad Practice**: Editorial linters miss suppressed tests/warnings completely (Security/Correctness), and `INV-013/01` measured **`50` sibling pairs `>=40%` Jaccard overlap** (`max=0.556` `archunitnet <-> netarchtest`) even *after* deduplicating `managedcode/catalog/` (`204` unique skills, explaining why it relies on `--auto --prune` CLI selection).
- **Replace With**: Separate prose `anti-slop` (`F6`) from deterministic C# code `slopwatch` checks (`F3`/`F2`/`F5`), and cherry-pick `8--15` matching skills per `.csproj` (or use `F7`/`F8` hubs + `INDEX.md`/`llms.txt`).

## 5. Production Hardening & Review Checklist

- [ ] Every verifiable rule (formatting, encoding, banned APIs, word caps, layer boundaries) lives in Layer 1 (`.editorconfig`, Roslyn, `Vale`, scripts), not `AGENTS.md`.
- [ ] `AGENTS.md` stays lean (~60--150 lines) with irreducible global commands, layout, and security rules only.
- [ ] High-precision tasks separate Stage A (reasoning/generation) from Stage B (deterministic linters + targeted critic/style pass).
- [ ] Ambiguous or destructive tasks start with an Inversion intake gate or hard HITL stop-gate before writing code/files.
- [ ] Mutually exclusive philosophies (`Chicago` vs. `London` TDD, `AP` vs. `CMOS`, `Microsoft` vs. `Google`, `Vertical Slice` vs. `Clean`) are never bundled in one default auto-trigger plugin.
- [ ] Derived skill flavors (`F1`--`F6`) reference one canonical `docs/best-practices/` source and carry mirrored `DO NOT USE FOR:` exclusions (`<=1,024` chars, zero XML `<T>` tags).
- [ ] `SKILL.md` instructions use `ASD-STE100`-style concise imperatives, `RFC 2119` keywords, positive replacements, and explicit **Reference/Router** vs. **Tool/CLI Wrapper** labeling.
- [ ] Paywalled standards are summarized conceptually (no verbatim copyrighted dictionaries); all `.NET` skills remain strictly capped at `<= .NET 10`.
- [ ] Cross-skill keyword overlap (`<50%`) and `>=20`-prompt trigger/dormancy eval suites pass before shipping Stage 4 packs.
- [ ] Review/domain skills include compact STRIDE Red-Flags or *"compiles, fails silently"* checklists plus explicit cross-harness skill-read notices (`BP-07`).
- [ ] Separate prose `anti-slop` (`F6`) from C# code `slopwatch` gates (`Skip`, `#pragma`, empty `catch`, `<NoWarn>`, inline CPM `Version=`), and never bulk-install unfiltered `20+` flat catalogs (`AP-06`).

## 6. Source Citations

- Methodology: [`../methodology.md`](../../methodology.md)
- INV-010 Synthesis: `INV-010`: INV-010/README.md
- Structural Patterns & Variants: `INV-010/01`
- Editorial, Doc & Spec Styles: `INV-010/02`
- Engineering, Testing & Design Styles: `INV-010/03`
- Multi-Style Authoring & Layering: `INV-010/04`
- Companion Stage 3 Agentic-Skill Docs: [`skill-styles-behavioral-design-and-evals.md`](skill-styles-behavioral-design-and-evals.md), [`supporting-document-hierarchies-and-progressive-disclosure.md`](supporting-document-hierarchies-and-progressive-disclosure.md)
- Community .NET Skill Analysis: `INV-013/01` & `INV-013/04`
