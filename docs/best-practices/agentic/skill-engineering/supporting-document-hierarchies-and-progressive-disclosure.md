# Supporting Document Hierarchies & Progressive Disclosure

- **Domain**: `agentic-skills`
- **Target Scope**: Deliverable multi-stack skills (`skills/` across all `14` active scopes) & internal workspace meta-skills
- **Side**: Skill Repository Architecture / Context-Budget Engineering / Portability
- **Justification Rubric**: [5-Pillar Methodology](../../methodology.md)
- **Primary Evidence**: `INV-008/04`, `INV-008/01`, `INV-008/03`, `INV-010/01`, `INV-010/04`, [`standards-and-multi-style-skill-authoring.md`](standards-and-multi-style-skill-authoring.md)

## 1. Context & When to Apply

Apply these structural rules whenever designing directory layouts, splitting
oversized `SKILL.md` files, bundling scripts or templates, or packaging
multi-skill plugins. Across 874 `SKILL.md` files and 2,659 reference Markdown
files audited in `INV-008/04`, disciplined 3-tier progressive disclosure keeps
token overhead low, prevents instruction dilution, and ensures skills remain
portable across Windows, macOS, and Linux agent runtimes.

## 2. Decision & Justification Matrix ([+] vs. [ ] vs. [-])

| ID | Status | Practice / Pattern | Primary Pillars Driving Rating | Evidence |
| --- | --- | --- | --- | --- |
| `BP-01` | `[+]` | Enforce 3-tier progressive disclosure (`SKILL.md <=300L`, hard cap `500L`) with a Topic/Symptom Router Table | Performance, Maintainability, Correctness | `INV-008/04` P02 (`dotnet/msbuild`, `openai/aspnet-core`) |
| `BP-02` | `[+]` | Keep all file pointers strictly one level deep from `SKILL.md` using forward slashes (`/`) and zero `../` escapes | Maintainability, Portability, Performance | `INV-008/04` P01, P08 (`agentskills.io` spec) |
| `BP-03` | `[+]` | Keep `references/*.md <=150L` or require a top-of-file section-jump Table of Contents | Performance, Maintainability | `INV-008/04` P03 (`openai/aspnet-core` 40L--103L) |
| `BP-04` | `[+]` | Separate `assets/` (copied outputs), `examples/` (worked samples), and external `tests/<skill>/eval.yaml` | Performance, Security, Maintainability | `INV-008/04` P07, P09 (`dotnet/skills`, `openai/skills`) |
| `BP-05` | `[+]` | Ship non-interactive `scripts/` with structured JSON stdout, stderr diagnostics, semantic exit codes, and `uv run`/`npx` | Security, Correctness, Portability | `INV-008/04` P05 (`Compute-CrapScores.ps1`, `using-scripts.mdx`) |
| `BP-06` | `[+]` | Enforce single source of truth, canonical lowercase plural dirs, and strict separation between deliverable skills (`skills/`) and internal automation skills | Maintainability, Correctness, Security | `INV-008/04` P04, P06, P08 |
| `BP-07` | `[+]` | Isolate independent skill flavors (`F1`--`F6`) & companion root contracts (`DESIGN.md`, `.editorconfig`, `BannedSymbols.txt`, `.vale.ini`) without knowledge duplication | Maintainability, Performance, Correctness | `INV-010/04` Sec. 2 & Sec. 6 (`S08`, `F1`--`F6`) |
| `CP-01` | `[ ]` | Multi-client plugin manifests (`plugin.json`, `.claude-plugin/`, `.codex-plugin/`) | Maintainability, Portability, Ops | `INV-008/04` P10 (`dotnet/skills`, `microsoft/skills`) |
| `CP-02` | `[ ]` | Atomic single-file `SKILL.md`-only layout (`H1`, 70--250L) | Maintainability, Performance | `INV-008/04` H1 (`frontend-design`, `step-execution-policy`) |
| `CP-03` | `[ ]` | Multi-flavor profile plugin bundles (`H8`) for opt-in team styles (`F2`, `F4`, `F5a`/`F5b`, `F6`) | Correctness, Maintainability, Ops/Cost | `INV-010/04` Sec. 5C & Sec. 6A--6B |
| `AP-01` | `[-]` | Bloated `SKILL.md` files exceeding 500 lines (`microsoft/skills` 1,313L `skill-creator`, `awesome-copilot` 2,738L max) | Performance, Correctness, Maintainability | `INV-008/03` Scope; `INV-008/04` Metrics |
| `AP-02` | `[-]` | Multi-hop nested reference chains with `../` escapes (`dotnet/skills` `msbuild-antipatterns.md` -> `additional-antipatterns.md`) | Maintainability, Portability, Performance | `INV-008/04` P01 |
| `AP-03` | `[-]` | Long reference docs (`>150L`) without Table of Contents (`pdf/REFERENCE.md` 613L, `sql-resources.md` 373L) | Performance, Maintainability | `INV-008/04` P03 |
| `AP-04` | `[-]` | Root-scattered docs (`pdf/`), mixed `reference/` + `references/` (`anti-ui-slop`), or duplicated hub/spoke prose | Maintainability, Correctness | `INV-008/04` P04, P06 |

## 3. Recommended Best Practices ([+]) & Conditional Patterns ([ ])

### `[+]` BP-01: Enforce 3-Tier Progressive Disclosure with a Symptom Router Table
- **Why Best Practice**:
  - *Correctness/Concurrency*: Agents read only the 1--2 spokes matching the active task, avoiding contradictory rules from unrelated variants.
  - *Security*: Keeps rarely used high-privilege tool docs out of context until explicitly needed.
  - *Performance/Memory*: Tier 1 costs ~50--100 tokens; Tier 2 stays `<=300L` (~1,500--2,500 tokens ideal, 500L hard cap); Tier 3 costs 0 tokens until opened.
  - *Maintainability/AOT*: Mirrors proven `openai/aspnet-core` (61L hub) and `dotnet/msbuild` (59L hub) topologies.
  - *Ops/Licensing/Cost*: Dramatically cuts input token spend per turn across multi-skill sessions.
- **Why Not Alternatives**: Generic "see `references/` for details" prose forces agents to guess filenames or eagerly load every file into context.

```markdown
## Symptom -> Reference

Load ONLY the matching reference file(s); do not read unrelated files by default.

| Symptom / Intent | Read |
| --- | --- |
| Minimal API endpoints, validation, or OpenAPI | `references/minimal-apis.md` |
| Custom middleware ordering or Native AOT | `references/middleware-aot.md` |
```

### `[+]` BP-02: Enforce One-Level-Deep Forward-Slash Pointers
- **Why Best Practice**:
  - *Correctness/Concurrency*: Every Tier 3 file is reachable in exactly one tool call from `SKILL.md` with predictable path resolution.
  - *Security*: Zero `../../` traversal outside the skill directory prevents unintended workspace file reads.
  - *Performance/Memory*: Eliminates multi-turn pointer-chasing hops.
  - *Maintainability/AOT*: Forward slashes (`/`) work identically on Windows, macOS, and Linux agents.
  - *Ops/Licensing/Cost*: Flat links make automated broken-link CI checks trivial.
- **Why Not Alternatives**: Nested sub-directories inside `references/` invite brittle `../sibling.md` links that break when skills are relocated or copied.

### `[+]` BP-03: Cap Reference Files at `<=150L` (or Add a Section-Jump ToC)
- **Why Best Practice**:
  - *Correctness/Concurrency*: Lets agents jump straight to the exact section via targeted line reads instead of truncating mid-file.
  - *Security*: Security checklists stay visible near the top rather than buried at line 500.
  - *Performance/Memory*: Cuts wasted tokens; `openai/skills/aspnet-core` proves 13 focused refs of 40L--103L cover all of ASP.NET Core cleanly.
  - *Maintainability/AOT*: Forces modular splitting at `>400L` before files become unmaintainable walls of text.
  - *Ops/Licensing/Cost*: Reduces truncation retries on harness tool-output caps.
- **Why Not Alternatives**: Long unindexed reference manuals (`373L`--`613L`) waste context and cause agents to miss critical warnings at the bottom.

```markdown
## Contents

- [Core Contract](#core-contract)
- [Hardening Limits](#hardening-limits)
- [Common Pitfalls](#common-pitfalls)
```

### `[+]` BP-04: Separate `assets/`, `examples/`, and External `tests/`
- **Why Best Practice**:
  - *Correctness/Concurrency*: Separates static files meant to be copied (`assets/`) from worked illustrations read for pattern matching (`examples/`).
  - *Security*: Keeps eval prompts, fixtures, and expected answers outside the runtime skill directory so agents never leak or cheat from test specs.
  - *Performance/Memory*: Large boilerplate templates stay at 0 context tokens when copied directly to outputs.
  - *Maintainability/AOT*: Mirrors `dotnet/skills` (`tests/<plugin>/<skill>/eval.yaml`) and `openai/skills` (`assets/` vs. `examples/`).
  - *Ops/Licensing/Cost*: Shrinks distributed runtime skill bundles.
- **Why Not Alternatives**: Dumping starter `.csproj` files, sample transcripts, and eval JSON into `references/` bloats discovery and risks accidental runtime loading.

### `[+]` BP-05: Follow the Non-Interactive Agentic Script Contract
- **Why Best Practice**:
  - *Correctness/Concurrency*: Structured JSON/CSV on stdout + diagnostics on stderr eliminates brittle regex scraping of human-formatted tables.
  - *Security*: Zero interactive TTY prompts prevent infinite hangs; explicit flags and bounded output prevent harness truncation.
  - *Performance/Memory*: Script source never enters LLM context; deterministic checks run in milliseconds.
  - *Maintainability/AOT*: Distinct documented exit codes (`0` OK, `2` invalid input, `3` incomplete evidence) guide agent retry logic accurately.
  - *Ops/Licensing/Cost*: Inline PEP 723 metadata (`uv run`) or `npx pkg@version` avoids global installs (never `npm` or global pip).
- **Why Not Alternatives**: Interactive CLI prompts hang headless agents permanently; unstructured prose stdout invites misparsing.

```python
# /// script
# requires-python = ">=3.11"
# dependencies = []
# ///
import json, sys

def main() -> int:
    if len(sys.argv) != 2:
        print("Usage: check.py <path>", file=sys.stderr)
        return 2
    print(json.dumps({"status": "ok", "target": sys.argv[1]}))
    return 0

if __name__ == "__main__":
    raise SystemExit(main())
```

### `[+]` BP-06: Maintain Single Source of Truth, Canonical Folders & Workspace Separation
- **Why Best Practice**:
  - *Correctness/Concurrency*: Core invariants live in `SKILL.md` only; deep catalogs live in `references/` only -- zero duplicate rules to drift out of sync.
  - *Security*: Keeps deliverable external skills (`skills/`) strictly separated from internal repo-automation meta-skills.
  - *Performance/Memory*: Avoids paying twice in tokens for repeated guidance across hub and spoke.
  - *Maintainability/AOT*: Restricts directories to canonical lowercase plurals (`references/`, `scripts/`, `assets/`, `examples/`) with no stray root clutter (`README.md`, `INSTALL.md`).
  - *Ops/Licensing/Cost*: Printable ASCII + **UTF-8 without BOM on `SKILL.md` and `llms.txt`** (`---` at byte `0` for JetBrains IDE & `agentskills.io` parsers) and UTF-8 with BOM on other Markdown docs ensures clean parsing and git diffs across IDEs and OSes. Name nested starter fixtures `SKILL.md.tmpl` rather than literal `SKILL.md`.
- **Why Not Alternatives**: Duplicating rules in both `SKILL.md` and `references/` guarantees contradiction drift on the very next edit.

### `[+]` BP-07: Isolate Independent Skill Flavors (`F1`--`F6`) & Companion Root Contracts
- **Why Best Practice**:
  - *Correctness/Concurrency*: Separates machine-checked Layer 1 contracts (`.editorconfig`, `BannedSymbols.txt`, `.vale.ini`) and path-scoped Layer 2 tokens (`DESIGN.md`) from Layer 3 task flavors (`F1` Reference Router, `F2` Two-Pass Critic, `F3` Script/Analyzer, `F4` Socratic Architect, `F5` TDD Pipeline, `F6` Doc/Spec Style), preventing rule conflicts (`S03`, `S08`).
  - *Security*: Keeps read-only critics (`F2`) and passive routers (`F1`) isolated from script-executing flavors (`F3`), limiting blast radius per installed skill.
  - *Performance/Memory*: Layer 1 contracts cost 0 prompt tokens; opt-in flavors never crowd default Tier 1 menus.
  - *Maintainability/AOT*: Projects all flavors from **one canonical `docs/best-practices/` `.NET <= 10` corpus** instead of duplicating facts across variants (re-generating/reviewing flavors whenever a `BP`/`CP`/`AP` updates).
  - *Ops/Licensing/Cost*: Teams adopt only the companion root contracts and flavors their repo actually enforces.
- **Why Not Alternatives**: Copy-pasting canonical rules into multiple style skills guarantees contradiction drift (`S08`); dumping `.editorconfig`/Vale/token specs inside every `SKILL.md` inflates token spend on every turn (`W03`).

```text
repo-root/
|-- .editorconfig / Directory.Build.props / BannedSymbols.txt / .vale.ini  # Layer 1 (0 tokens)
|-- DESIGN.md / .github/instructions/*.instructions.md                     # Layer 2 (scoped)
|-- docs/best-practices/                 # Canonical SSoT (.NET <= 10; BP/CP/AP)
|-- plugins/                             # H8 Multi-Flavor Profile Pack (opt-in bundles)
|   |-- dotnet-core/skills/              # F1: default Reference/Router hubs
|   |-- dotnet-reviewers/skills/         # F2: opt-in read-only Two-Pass Critics
|   |-- dotnet-analyzers/skills/         # F3: script/Roslyn-backed CI gates
|   |-- dotnet-architect/skills/         # F4: Socratic intake -> ADR
|   |-- dotnet-tdd-chicago/skills/       # F5a: mutually exclusive w/ F5b
|   |-- dotnet-tdd-london/skills/        # F5b: mutually exclusive w/ F5a
|   `-- doc-style-ste100/skills/         # F6: opt-in Stage B doc/spec style
`-- tests/trigger-overlap-suite.yaml     # >=20-prompt cross-flavor collision gate
```

### `[ ]` CP-01: Multi-Client Plugin Manifest Bundling (`H7`)
- **Apply Only When**: Distributing a cohesive suite of related skills across multiple agent hosts (Antigravity, Claude Code, Codex, Cursor).
- **Do NOT Apply When**: Authoring a single standalone skill or internal workspace utility.
- **Why Conditional**:
  - *Maintainability/Portability*: Thin manifests (`plugin.json`, `.claude-plugin/plugin.json`, `.codex-plugin/plugin.json`) expose one `./skills/` tree to multiple hosts cleanly (`dotnet/skills`, `microsoft/skills`).
  - *Ops/Cost*: Multi-host manifests require automated version-sync validation to prevent drift across JSON files.

```json
{
  "name": "dotnet-aspnetcore",
  "version": "1.0.0",
  "description": "ASP.NET Core <= .NET 10 best-practice skills.",
  "skills": ["./skills/"]
}
```

### `[ ]` CP-02: Atomic Single-File `SKILL.md`-Only Layout (`H1`)
- **Apply Only When**: The complete skill is cohesive, single-variant, has zero scripts/templates, and fits comfortably under 250 lines.
- **Do NOT Apply When**: Covering multiple frameworks, adding long reference tables, or pushing past 300 lines.
- **Why Conditional**:
  - *Maintainability/Performance*: Zero indirection overhead for simple, linear playbooks (e.g., `frontend-design` 71L, local `step-execution-policy` 145L).
  - *Risk*: Unchecked edits push atomic files past the 500-line ceiling unless CI enforces splitting.

### `[ ]` CP-03: Multi-Flavor Profile Plugin Bundles (`H8`) for Opt-In Team Styles
- **Apply Only When**: Shipping mutually exclusive or specialized style flavors (`F2` critics, `F4` Socratic architects, `F5a` `Chicago` vs. `F5b` `London` TDD, `F6` `STE100`/`Diataxis`/`EARS`/`ISO-24495` doc packs) alongside a default `F1` core router pack.
- **Do NOT Apply When**: Maintaining a small single-style team repo where 1--3 standalone skills suffice without profile switching, or installing conflicting profiles (`F5a` + `F5b`) into the same active workspace.
- **Why Conditional**:
  - *Correctness*: Physical bundle separation enforces mutual exclusion at install time so opposing schools (`Chicago` vs. `London` TDD; `AP` vs. `CMOS`) cannot auto-activate together (`INV-010/04` Sec. 5C).
  - *Maintainability/Ops/Cost*: Adds per-bundle versioning and cross-bundle overlap testing (`>=20` prompts), justified once catalogs ship distinct opt-in flavors.

```json
{
  "name": "dotnet-tdd-chicago",
  "version": "1.0.0",
  "description": "Opt-in Classical (Chicago) TDD profile for .NET 8-10. Mutually exclusive with dotnet-tdd-london.",
  "skills": ["./skills/"]
}
```

## 4. Non-Best-Practices & Anti-Patterns ([-])

### `[-]` AP-01: Oversized `SKILL.md` Files Exceeding 500 Lines
- **What It Looks Like**: `microsoft/skills`'s own `skill-creator/SKILL.md` (1,313 lines) or `github/awesome-copilot` outliers (26 skills `>500L`, max 2,738L) (`INV-008/03`, `INV-008/04`).
- **Why It Is a Bad Practice**: Floods context on every activation, dilutes high-priority invariants, and wastes token budgets on unused branches (Performance/Correctness).
- **Replace With**: Split into an `H2` Router Hub (`<=120L`) with focused `references/*.md` spokes (`BP-01`).

### `[-]` AP-02: Multi-Hop Nested Reference Chains & `../` Escapes
- **What It Looks Like**: `dotnet/skills` `msbuild/SKILL.md` L54 -> `references/msbuild-antipatterns.md` L12 -> `antipatterns/additional-antipatterns.md` L76/L99 linking upward via `../build-perf-baseline.md` and `../eval-performance.md` (`INV-008/04` P01).
- **Why It Is a Bad Practice**: Adds extra tool round-trips, breaks flat link-linting assumptions, and risks relative-path breakage during relocation (Maintainability/Portability/Performance).
- **Replace With**: Flatten all supporting docs directly under `references/` and link every file from `SKILL.md` (`BP-02`).

### `[-]` AP-03: Missing Table of Contents on `>150L` Reference Files
- **What It Looks Like**: `anthropics/skills` `pdf/REFERENCE.md` (613L), `microsoft/skills` `azure-resource-manager-cosmosdb-dotnet/references/sql-resources.md` (373L -- 8/8 sampled `>150L` refs lacked ToCs), and local `doc-governance/references/folder-conventions.md` (239L) (`INV-008/04` P03).
- **Why It Is a Bad Practice**: Violates `skill-creator`'s own guidance and forces blind linear reads across hundreds of lines (Performance/Maintainability).
- **Replace With**: Keep spokes `<=150L` or insert a top-of-file section-jump Table of Contents (`BP-03`).

### `[-]` AP-04: Root-Scattered Docs, Mixed `reference/` + `references/` & Hub/Spoke Duplication
- **What It Looks Like**: `anthropics/skills` `pdf/` placing `FORMS.md` (294L) and `REFERENCE.md` (613L) at the skill root; `github/awesome-copilot` `anti-ui-slop/` mixing both `reference/` (6 files) and `references/` (1 file) (`INV-008/04` P06).
- **Why It Is a Bad Practice**: Forces inconsistent path conventions, breaks automated allowlist validators, and confuses agents scanning for supporting docs (Maintainability/Correctness).
- **Replace With**: Enforce canonical lowercase plural directories (`references/`, `scripts/`, `assets/`, `examples/`) and a single source of truth (`BP-06`).

## 5. Production Hardening & Review Checklist

- [ ] `SKILL.md` is `<=300` lines (hard ceiling `500L`) and uses a Symptom/Intent Router Table when supporting multiple topics.
- [ ] All links are one level deep from `SKILL.md`, use forward slashes (`/`), and contain zero `../` escapes.
- [ ] Directory uses only canonical lowercase plural folders (`references/`, `scripts/`, `assets/`, `examples/`) plus optional `LICENSE.txt`.
- [ ] Zero duplicate guidance appears in both `SKILL.md` and `references/`.
- [ ] Every `references/*.md` exceeding `150` lines starts with a section-jump Table of Contents.
- [ ] Bundled scripts are non-interactive, emit JSON stdout + stderr diagnostics, define semantic exit codes, and use `uv run` (PEP 723) or `npx`.
- [ ] Eval harnesses and fixtures reside outside `skills/` (under `tests/<skill-name>/`).
- [ ] External deliverable `.NET <= 10` skills live in `skills/`; internal automation meta-skills remain separate from deliverable skills.
- [ ] Multi-style flavors (`F1`--`F6`) derive from one canonical `docs/best-practices/` source and leave verifiable rules in companion root contracts (`DESIGN.md`, `.editorconfig`, `BannedSymbols.txt`, `.vale.ini`) (`BP-07`).
- [ ] Mutually exclusive opt-in styles (`Chicago` vs. `London` TDD; `AP` vs. `CMOS`) ship in separate `H8` profile bundles (`CP-03`).
- [ ] All Markdown files are printable ASCII only (`NonASCII=0`, `BadCtrl=0`): **`SKILL.md` and `llms.txt` are UTF-8 without BOM** (`---` at byte `0`), and other Markdown docs are UTF-8 with BOM; nested templates use `SKILL.md.tmpl`.

## 6. Source Citations

- Methodology: [`../methodology.md`](../../methodology.md)
- Supporting Document Hierarchies: `INV-008/04`
- Agentic Skill Taxonomy & Styles: `INV-008/01`
- Design Best Practices per Style: `INV-008/03`
- Structural Skill Patterns & Variants: `INV-010/01`
- Multi-Style Authoring, Layering & Selection: `INV-010/04`
- Style Standards & Multi-Style Skill Authoring: [`standards-and-multi-style-skill-authoring.md`](standards-and-multi-style-skill-authoring.md)
