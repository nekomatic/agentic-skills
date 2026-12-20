# Deep Knowledge Skills, Granularity Limits & Discovery Architecture

- **Domain**: `agentic-skills`
- **Target Scope**: Multi-stack deep-knowledge and Collective Technology Skills (`skills/` across all `14` active scopes), discovery layers (`INDEX.md`, `llms.txt`), and CI spec governance
- **Side**: Agentic Knowledge Architecture / Progressive Disclosure / Registry Hygiene
- **Justification Rubric**: [5-Pillar Methodology](../../methodology.md)
- **Primary Evidence**: `INV-011/01`, `INV-011/02`, `INV-011/03`, `INV-011/04`, `INV-008/04`, `INV-010/04`

## 1. Context & When to Apply

Apply these practices when scaling a technical skill library to cover **deep,
edge-case-heavy ecosystems** (across `.NET 8/9/10`, JVM/Kotlin, Native C/C++/Rust, Python, PL/Compilers, and Agentic workflows) without triggering
the empirical **~20--30+ flat sibling routing cliff**. This document defines
the canonical **`F7` Deep-Knowledge Hub** flavor extending `F1`--`F6`
([`standards-and-multi-style-skill-authoring.md`](standards-and-multi-style-skill-authoring.md)).

- **Baseline & Portability Cap**: Every deliverable skill follows its stack baseline in [`methodology.md`](../../methodology.md) (for `.NET` / `F#`, target `.NET 8 / 9 / 10` GA TFMs exclusively and exclude `.NET 11` previews; differentiate `netstandard2.0` vs. `netstandard2.1` explicitly).
- **License & Provenance Hygiene**: `mdddj/idea-plugin-dev-skills` ships **no
  root `LICENSE` file** and `JetBrains/skills` carries mixed per-skill licenses
 (`49/130` files, no root `LICENSE`). Distill structural metrics and idioms
  only; write minimal **original** illustrative snippets.

## 2. Decision & Justification Matrix ([+] vs. [ ] vs. [-])

| ID | Status | Practice / Pattern | Primary Pillars Driving Rating | Evidence |
| --- | --- | --- | --- | --- |
| `BP-01` | `[+]` | Pack deep domain knowledge into 1 Hub + `5--10` numbered `references/01-*.md` playbooks (`<=15--20` ceiling, flat 1-hop, `## Contents` ToC `>150L`) | Performance, Correctness, Maintainability | `INV-011/01` (`java-to-kotlin` 14 refs), `03` (`Sokolinski`), `04` (Sec. 2--3) |
| `BP-02` | `[+]` | Equip root `SKILL.md` (`90--180L`, zero shell tools) with progressive-loading directive, ASCII decision tree & exhaustive `BP`/`CP`/`AP` quick-index | Correctness, Performance, Security | `INV-011/01` (`dottrace` routing), `02` (`poly-symbols`), `04` (Sec. 4.2) |
| `BP-03` | `[+]` | Ship collection-level `INDEX.md` + `llms.txt` (`llmstxt.org`) discovery layer auto-generated from one single source of truth | Maintainability, Performance, Ops/Cost | `INV-011/02` (`render-guides.mjs` `INDEX.md`), `04` (`llmstxt.org` `W01`) |
| `BP-04` | `[+]` | Enforce CI spec, link, SHA-256 snapshot-hash & security-scanner gates (`skills-ref`, `check_skill_metadata.py`, Cisco `skill-scanner` SARIF) | Security, Correctness, Maintainability | `INV-011/01` (`rider-skills` 0 defects vs. `JetBrains/skills` drift) |
| `BP-05` | `[+]` | Pack high snippet density, real runtime traps, bad-to-good diffs & source-first lookup rules inside spokes | Correctness, Security, Maintainability | `INV-011/03` (`kilocode` `LinkageError`/`PlainLabel`/`$INTELLIJ_REPO`), `01` (`postgres`) |
| `BP-06` | `[+]` | Pair deep-knowledge hubs with trigger/quality eval suites, `ASD-STE100` prose caps & explicit `USE FOR:`/`DO NOT USE FOR:` descriptions | Correctness, Performance, Ops/Cost | `INV-011/02` (`jewel` 45 evals, `AGENTS.md` `ASD-STE100`), `INV-010/04` |
| `CP-01` | `[ ]` | Two-tier `GUIDE.md` mega-hubs (`14--22L` root -> sub-skill guides) for huge `30--40+` reference libraries | Performance, Maintainability, Correctness | `INV-011/02` (`jewel` 30 refs/5,438L; `compose-ui` 41 refs/4,572L) |
| `CP-02` | `[ ]` | Sparse-mount external registries & Writerside `llms.txt` / `.html.md` fallback for fast-moving SDKs | Ops/Cost, Maintainability, Performance | `INV-011/02` (IDEA `2026.2+` registries, `llms.txt`), `04` (`T5`) |
| `CP-03` | `[ ]` | Curated `4--6` skill profile subsets selected from large multi-packs when teams cannot merge hubs | Performance, Correctness, Ops/Cost | `INV-011/03` (`mdddj`), `04` (`RAG-MCP` `W02`, `W04`/`W05`) |
| `AP-01` | `[-]` | Shipping `28--31` unrouted, overlapping flat top-level skills (`>=40%` pairwise keyword collisions, conflicting UI doctrines) | Correctness, Performance, Maintainability | `INV-011/03` (`mdddj`: **7 pairs `>=40%`**, max `47%`), `04` (20-skill cliff) |
| `AP-02` | `[-]` | Monolithic hubs (`>300--500L`), multi-hop link chains (`depth > 2`), or unlinked reference dumps | Performance, Correctness, Maintainability | `INV-011/01` (`turborepo` 917L, `dottrace` 497L, `tsdown` depth 6, `cloudflare` 307 unlinked) |
| `AP-03` | `[-]` | Unindexed long reference files (`>150L`) missing `## Contents` ToC headers | Performance, Correctness, Maintainability | `INV-011/01` (`39` `JetBrains/skills`, `3` `rider-skills`), `03` (`13/16` in `mdddj`) |
| `AP-04` | `[-]` | Snapshot/catalog drift, `name != dir` mismatches, duplicate names & unattributed missing licenses | Correctness, Security, Ops/Licensing | `INV-011/01` (`dataverse` omitted, `debugging-code` drift, `16` `name!=dir`, dup name), `03` |
| `AP-05` | `[-]` | Non-portable `!cat ${SKILL_DIR}` shell expansions, `../` escapes & prose-only zero-snippet advisors | Portability, Security, Correctness | `INV-011/01` (`dottrace` `!cat`, `25` Kotlin prose-only skills), `02` (`19/41` `../`) |

## 3. Recommended Best Practices ([+]) & Conditional Patterns ([ ])

### `[+]` BP-01: Consolidate Deep Knowledge into 1 Hub + `5--10` Numbered Playbooks (`<=15--20` Ceiling)
- **Why Best Practice**:
  - *Performance/Memory*: One `F7` hub replaces `5--15` sibling skill triggers, costing **~80--100 idle Tier 1 tokens** instead of ~800--1,500+ (`INV-011/04` Sec. 2).
  - *Correctness/Concurrency*: Keeps every playbook strictly **1 hop** away (`references/01-*.md`..`0N-*.md`), preventing dropped context and sibling shadowing.
  - *Maintainability/AOT*: Numbered sequence (`01-core` -> `0N-antipatterns-and-diffs`) creates predictable structure; mandatory `## Contents` ToCs whenever a spoke exceeds **150 lines** enable direct section jumps.
  - *Security*: Concentrating security/hardening into a dedicated numbered spoke (`06-security-and-limits.md`) ensures it is never buried.
  - *Ops/Licensing/Cost*: Single hub owner simplifies `.NET 8/9/10` updates and keeps all Stage 4 collections safely below the 20-skill routing cliff (e.g., `12` hubs / `69` playbooks).
- **Why Not Alternatives**: Flat 25--31 sibling packs inflate Tier 1 overhead and produce keyword collisions (`AP-01`), whereas stuffing everything into one 900L file wastes active context on irrelevant topics (`AP-02`).

```text
skills/dotnet-<domain>-knowledge/
|-- SKILL.md                          # 90-180L hub (soft 300L, hard 500L)
`-- references/                       # 5-10 spokes sweet spot (<=15-20 ceiling)
    |-- 01-<core-workflow>.md         # 80-200L (## Contents ToC required >150L)
    |-- 02-<options-and-tradeoffs>.md
    |-- 03-<security-and-limits>.md
    `-- 04-antipatterns-and-diffs.md
```

### `[+]` BP-02: Equip Root `SKILL.md` with Decision Tree, Progressive-Loading Directive & Quick-Index
- **Why Best Practice**:
  - *Correctness/Concurrency*: Mutually exclusive ASCII decision-tree branches route symptoms deterministically to the single most specific playbook (`INV-011/01` `dottrace-analyze`, `INV-011/02` `poly-symbols`).
  - *Performance/Memory*: Explicit progressive-loading directive prevents agents from eagerly reading all 5--15 spokes on every prompt.
  - *Security*: Passive `F7` hubs declare **zero shell/edit `allowed-tools`**, honoring least privilege (`INV-011/04` Sec. 4.2).
  - *Maintainability/AOT*: Exhaustive `BP`/`CP`/`AP` quick-index table guarantees 100% Stage 3 traceability without duplicating long explanations in the hub.
  - *Ops/Licensing/Cost*: Works across any `agentskills.io`-compatible host without vendor-specific macros or hooks.
- **Why Not Alternatives**: Prose-only "consult references as needed" intros cause agents either to load zero references or to dump every file into context.

```markdown
## Progressive-Loading Directive
Start with the **single most specific** numbered reference below. Load a second
companion reference ONLY when the task genuinely crosses concerns.

## Decision Tree
Start: What .NET 8-10 caching/proxy issue are you solving?
|-- Forwarded headers / proxy trust  --> references/04-yarp-and-forwarded-headers.md
|-- Stampede / HybridCache sizing    --> references/05-dataprotection-redis-and-hybridcache.md
`-- Anti-patterns / production traps --> references/07-antipatterns-and-diffs.md
```

### `[+]` BP-03: Maintain an Auto-Generated Collection `INDEX.md` + `llms.txt` Discovery Layer
- **Why Best Practice**:
  - *Maintainability/AOT*: Generating `INDEX.md` and `llms.txt` from skill frontmatter/metadata mirrors `JetBrains/intellij-community`'s `render-guides.mjs` pattern (`INV-011/02` Sec. 2), eliminating manual catalog drift.
  - *Performance/Memory*: Gives agents a compact `20--80` link `llmstxt.org`-valid sitemap (`~200L` ceiling) for cross-hub discovery at ~0 idle cost until read.
  - *Correctness/Concurrency*: Maps concrete APIs, error codes, and symptoms across hubs so users do not need 20+ redundant top-level triggers.
  - *Security*: Allows explicit opt-in path discovery without installing untrusted external bundles.
  - *Ops/Licensing/Cost*: Standard Markdown/UTF-8 index works in GitHub, IDEs, CLI agents, and RAG pipelines with zero custom runtime.
- **Why Not Alternatives**: Hand-maintained `README.md` catalogs drift silently (e.g., `JetBrains/skills` omitted `dataverse` on disk).

```markdown
# dotnet-skills Deep Knowledge Catalog (.NET 8-10)

> Self-contained 1-hop deep-knowledge skills (12 hubs, 69 playbooks).

## Cross-Domain Router
- `skills/dotnet-cli-and-nuget/SKILL.md`: Symptom router, .NET 8/9/10 AOT matrix, security baseline, docs fallback.

## Domain Hubs
- `skills/dotnet-security/SKILL.md`: OIDC/BFF, JWT, mTLS, DPoP, secrets, PII redaction, web hardening.
```

### `[+]` BP-04: Automate Spec, Link, SHA-256 Snapshot & Security-Scanner CI Gates
- **Why Best Practice**:
  - *Security*: Supply-chain scanning (e.g., Cisco `skill-scanner` with SARIF output in `JetBrains/skills`, `INV-011/01` Sec. 6) flags embedded prompt-injection or suspicious shell patterns before merge.
  - *Correctness/Concurrency*: `JetBrains/rider-skills` CI (`skills-ref` + `check_skill_metadata.py` + `check_links.py`) achieved **0 frontmatter, link, `../` escape, or `name!=dir` defects** across 78 files (`INV-011/01` Sec. 3).
  - *Maintainability/AOT*: Content-hash (`metadata.json` SHA-256) + semver enforcement immediately flags stale mirrored snapshots.
  - *Performance/Memory*: Runs deterministically in CI at **0 prompt tokens**.
  - *Ops/Licensing/Cost*: Automated license-file checks catch unattributed upstream skill copies prior to redistribution.
- **Why Not Alternatives**: Manual PR reviews missed 16 `name!=dir` mismatches, a duplicate skill name, and contradictory snapshot advice inside `JetBrains/skills`.

```python
# Conceptual CI gate steps (run via uv run in CI; zero prompt tokens)
# 1. Validate canonical 6-key frontmatter, name == dir, desc <= 1024, zero <...>
# 2. Check all relative Markdown links resolve, depth == 1, zero ../ escapes
# 3. Verify SHA-256 metadata.json hash & semver bump against canonical source
# 4. Run static skill-scanner (SARIF) and require LICENSE attribution per skill
```

### `[+]` BP-05: Pack High Snippet Density, Real Runtime Traps & Source-First Lookup Rules
- **Why Best Practice**:
  - *Correctness/Concurrency*: Real production failure modes (like `kilocode`'s split-mode `LinkageError` classloader trap and `PlainLabel` HTML re-parse trap, `INV-011/03` Sec. 3) prevent bugs that unit tests and generic prose miss.
  - *Security*: Explicit bad-to-good diffs (e.g., loopback binding, SHA-256 pinning, bounded decompression) anchor safe defaults visually.
  - *Maintainability/AOT*: Minimal original `.NET 8/9/10` snippets (`<=40L`) paired with a **source-first lookup rule** (analogous to `$INTELLIJ_REPO` lookup in `kilocode`) tell agents how to verify real repository APIs before inventing signatures.
  - *Performance/Memory*: Copy-ready snippets reduce hallucinated retry loops and wasted context turns.
  - *Ops/Licensing/Cost*: Original distilled examples respect third-party licenses cleanly.
- **Why Not Alternatives**: Thin prose-only checklists (`25` Kotlin backend skills in `JetBrains/skills` with `0` snippets and `0` refs) yield generic advice that fails under real runtime constraints.

```csharp
// Bad -> Good trap example (original illustrative .NET 8-10 snippet)
// [-] Bad: unbound header trust behind reverse proxy (IP spoofing risk)
// app.UseForwardedHeaders(new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.All });

// [+] Good: explicit forwarded headers + known proxy/network allowlist
var opts = new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
};
opts.KnownIPNetworks.Add(new System.Net.IPNetwork(System.Net.IPAddress.Parse("10.0.0.0"), 8));
app.UseForwardedHeaders(opts);
```

### `[+]` BP-06: Pair Deep Hubs with Eval Suites, `ASD-STE100` Prose & Mirrored Descriptions
- **Why Best Practice**:
  - *Correctness/Concurrency*: `jewel` pairs its 30 references with **45 eval files** (`INV-011/02` Sec. 5), catching regression in both routing accuracy and answer quality when spokes evolve.
  - *Performance/Memory*: `ASD-STE100` rules (`<=20--25` words, active voice, one term per concept, keep articles, no dash asides -- enforced in `intellij-community/AGENTS.md` L17--L23) cut token bloat and instruction ambiguity.
  - *Maintainability/AOT*: Canonical `description` (`250--600c`, `<=1,024c`) containing both `USE FOR:` and `DO NOT USE FOR:` ensures standalone portability even without an external `INDEX.md`.
  - *Security*: Dormancy evals (`expect_activation: "false"`) confirm specialized hubs stay quiet on unrelated tasks.
  - *Ops/Licensing/Cost*: Evals live outside `skills/` (e.g., `tests/`), keeping runtime packages lean.
- **Why Not Alternatives**: One-line descriptions (`"UI: build, audit"`) depend on a monorepo `INDEX.md` and collide once copied into another workspace.

### `[ ]` CP-01: Two-Tier `GUIDE.md` Mega-Hubs for `30--40+` Reference Libraries
- **Apply Only When**: A single cohesive library genuinely exceeds `20` reference files across `2--4` distinct workflows (like `jewel`: `22L` root -> `4` `GUIDE.md`, `30` refs / `5,438L`, `45` evals; or `compose-ui`: `14L` root -> `2` `GUIDE.md`, `41` refs / `4,572L`, max `242L`, `INV-011/02`).
- **Do NOT Apply When**: A standard `.NET` domain fits cleanly in `4--10` numbered spokes (prefer flat 1-hop `F7` hubs instead of adding an extra navigation hop).
- **Why Conditional**: Trades **1 extra navigation hop** (`SKILL.md -> GUIDE.md -> reference`) to preserve ultra-low Tier 1 trigger footprint (`14--22L` hub, `1` top-level menu entry). Spoke sizing must stay disciplined (`<=250L`, avoiding `poly-symbols`'s `569L` drift).

### `[ ]` CP-02: Sparse-Mount External Registries & `llms.txt` Fallback for Fast-Moving SDKs
- **Apply Only When**: Researching or grounding long-tail APIs in fast-moving official SDKs (e.g., IntelliJ IDEA `2026.2+` External Registries pointing to public GitHub repos, Writerside `llms.txt` + `.html.md` mirrors, or blobless sparse clones like `JetBrains/intellij-community` and `Kilo-Org/kilocode`).
- **Do NOT Apply When**: Offline/air-gapped CI builds require pinned self-contained guidance, or upstream registries carry mixed/missing licenses or unreviewed scripts.
- **Why Conditional**: Avoids full-cloning gigabyte monorepos and stays current with upstream APIs, but introduces external network dependency, drift risk (`AP-04`), and requires strict supply-chain pinning + static-only reading.

### `[ ]` CP-03: Curated `4--6` Skill Profile Subsets from Large Multi-Packs
- **Apply Only When**: Teams consume an external modular multi-pack containing `20--30+` flat skills (such as `mdddj`-style catalogs) and cannot refactor them into `F7` hubs.
- **Do NOT Apply When**: You author the collection directly (build cohesive `F7` hubs instead) or no retrieval dispatcher/atlas exists to shortlist candidates (`RAG-MCP`, `INV-011/04` `W02`).
- **Why Conditional**: Installing only the `4--6` task-relevant skills stays inside the `8--15` active-skill safe zone and avoids the 20-skill routing cliff, at the cost of manual per-project profile selection.

## 4. Non-Best-Practices & Anti-Patterns ([-])

### `[-]` AP-01: Unrouted Overlapping Flat Multi-Packs (`28--31` Top-Level Skills)
- **What It Looks Like**: Exposing 25--31+ sibling micro-skills with overlapping keywords and no central router or doctrine boundary.
- **Why It Is a Bad Practice**: `mdddj/idea-plugin-dev-skills` (31 `SKILL.md`) measured **7 sibling pairs with `>=40%` keyword overlap** (max **`47%`** `intellij-icons <-> intellij-tool-windows`) plus a cross-doctrine conflict (`intellij-plugin-ui-components` defaults to Kotlin UI DSL + JCEF, both forbidden in `kilocode`). Empirical studies (`INV-011/04` `W02`, `W04`, `W05`) show sharp routing decay past `20--30+` active options.
- **Replace With**: `1` `F7` hub + `5--10` numbered playbooks (`BP-01`), or a curated `4--6` skill subset (`CP-03`) backed by `INDEX.md`.

### `[-]` AP-02: Monolithic Hubs (`>300--500L`), Multi-Hop Chains (`depth > 2`), or Unlinked Dumps
- **What It Looks Like**: Packing full playbooks inline inside `SKILL.md`, chaining `ref-a -> ref-b -> ref-c`, or dropping 100+ reference files with zero Markdown links from `SKILL.md`.
- **Why It Is a Bad Practice**: `INV-011/01` found `10` `JetBrains/skills` hubs `>300L` (`turborepo` `917L`), `dottrace-analyze` at `497L`, `tsdown` reaching **`depth=6`**, `render-deploy` at `depth=3`, and unlinked dumps in `cloudflare-deploy` (`307` refs) and `modern-web-guidance` (`137` guides). Wastes context turns and breaks link-graph navigation.
- **Replace With**: `90--180L` root hub (`BP-02`) with flat `1`-hop relative Markdown links pointing to `references/0N-*.md` (`BP-01`).

### `[-]` AP-03: Unindexed Long Reference Files (`>150L`) Missing `## Contents` ToCs
- **What It Looks Like**: Reference playbooks of `151--569+` lines lacking a top-level Table of Contents.
- **Why It Is a Bad Practice**: Found in **`39` skills** in `JetBrains/skills` (`cloudflare-deploy`: `159` long refs without ToC), **`3` skills** in `JetBrains/rider-skills` (up to `439L`), and **`13/16` (`81%`)** `>150L` refs in `mdddj` (`INV-011/01`, `INV-011/03`). Forces agents to scan entire files linearly to find one section.
- **Replace With**: Mandate a `## Contents` ToC on every `references/*.md` exceeding `150` lines and cap spokes at `~350--400L` (`BP-01`).

### `[-]` AP-04: Snapshot/Catalog Drift, `name != dir` Mismatches & Missing Licenses
- **What It Looks Like**: Mirroring upstream skills without content hashes, updating folders without regenerating `README.md`/`INDEX.md`, allowing mismatched `name` / duplicate names, or omitting `LICENSE` attribution.
- **Why It Is a Bad Practice**: `JetBrains/skills` omits `dataverse` from `README.md`, contains **`16` `name!=dir` mismatches**, **1 duplicate skill name** (`web-design-guidelines`), **no root `LICENSE`** (`81/130` dirs lack local license), and stale Rider copies giving **contradictory `--preview` guidance** vs. `rider-skills` (`INV-011/01` Sec. 7). `mdddj` also lacks a root `LICENSE` (`INV-011/03`).
- **Replace With**: Auto-generated `INDEX.md` (`BP-03`), SHA-256 `metadata.json` + `skills-ref` + license checks in CI (`BP-04`).

### `[-]` AP-05: Non-Portable `!cat ${SKILL_DIR}` Expansions, `../` Escapes & Zero-Snippet Advisors
- **What It Looks Like**: Embedding host-specific preprocessor commands (`!cat ${SKILL_DIR}/references/...`), relative `../` links outside the skill directory, or `100L` prose-only advice with zero code examples.
- **Why It Is a Bad Practice**: `dottrace-analyze`'s `!cat` syntax is invisible to Markdown link checkers (`linked=0`) and non-portable (`INV-011/01`); `19/41` `intellij-community` skills and `12/130` `JetBrains/skills` entries escape their folder via `../` (`INV-011/01`, `02`); all `25` Kotlin backend skills in `JetBrains/skills` carry `0` refs and `0` snippets (`INV-011/01`).
- **Replace With**: Standard relative Markdown links inside self-contained skill folders plus concrete `.NET 8/9/10` snippets and bad-to-good diffs (`BP-05`).

## 5. Production Hardening & Review Checklist

- [ ] Active profile stays within **8--15 skills** (`<=20` ceiling without a retrieval router).
- [ ] Every `F7` hub `SKILL.md` is **`90--180L`** (soft `300L`, hard `500L`), uses strictly the 6 canonical `agentskills.io` frontmatter keys, has zero `<...>` XML tags, and declares **zero shell/edit tools**.
- [ ] Every `F7` hub includes `USE FOR:` + `DO NOT USE FOR:`, progressive-loading directive, ASCII decision tree, and exhaustive `BP`/`CP`/`AP` quick-index table.
- [ ] Every `F7` hub uses **`references/`** (plural) with `4--10` numbered `01-*.md` playbooks (`<=15--20` ceiling), strictly **1-hop** flat links, and zero `../` escapes.
- [ ] Every `references/*.md` **`>150` lines** includes a `## Contents` Table of Contents, copy-ready `.NET 8/9/10` snippets (`<=40L`), and at least one bad-to-good diff.
- [ ] Collection ships auto-generated `INDEX.md` + `llmstxt.org`-valid `llms.txt` (`20--80` links) and passes CI spec, link, SHA-256 hash, license, and security-scanner checks.
- [ ] Trigger + dormancy eval suites exist outside `skills/` (`tests/`) and verify `<50%` cross-skill keyword overlap.

## 6. Source Citations

- Rubric: [`../methodology.md`](../../methodology.md)
- `INV-011`:
  - `INV-011` (`README.md`)
  - `INV-011/01` (`01-jetbrains-official-and-rider-skills.md`)
  - `INV-011/02` (`02-intellij-community-and-sdk-llms-txt.md`)
  - `INV-011/03` (`03-community-deep-knowledge-skill-architectures.md`)
  - `INV-011/04` (`04-knowledge-skill-granularity-limits-and-f7-spec.md`)
- Prior Foundations:
  - `INV-008/04` (`04-supporting-document-hierarchies-and-progressive-disclosure.md`)
  - `INV-010/04` (`04-multi-style-authoring-layering-and-selection.md`)
- Upstream provenance: 88 tracked repos; flags `JetBrains/skills` mixed licenses & `mdddj` missing root `LICENSE`
