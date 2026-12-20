# Architecture Documentation, Diagrams-as-Code & Modernization

- **Domain**: `solution-and-backend-architecture` (Subject G -- Solution & Backend Architecture, K8s, SDLC & Modernization; Stage 3, Doc 3/3)
- **Stage 4 Skills**: **Deferred** (knowledge + examples only)
- **Target Scope**: Architecture-as-Code (C4/`Structurizr`, `Mermaid`), ADR lifecycle (`MADR`), brownfield cartography, incremental modernization, and doc-sync context budgets
- **Side**: Architecture / Documentation / CI-CD / Shared
- **Justification Rubric**: [`../methodology.md`](../../methodology.md)
- **Primary Evidence**: `INV-024/03` (`P01`--`P14`; `structurizr/cli @ 64464b1`, `adr/madr @ 0aeec91`, `mermaid-js/mermaid @ 13d747f`)
- **Cross-Subject Links**:
  - `INV-016`: [`context-engineering-knowledge-and-memory.md`](../../agentic/context-and-memory/context-engineering-knowledge-and-memory.md)
  - Subject F: [`iac-state-secrets-and-zero-trust.md`](../../cloud-iac/providers-iac-emulators/iac-state-secrets-and-zero-trust.md), [`multi-cloud-niche-providers-and-ha.md`](../../cloud-iac/providers-iac-emulators/multi-cloud-niche-providers-and-ha.md)

## 1. Context & When to Apply

Software architecture degrades silently when diagrams live in detached GUI tools, accepted decisions are overwritten or forgotten, and legacy rewrites attempt big-bang cutovers without parity verification. Treating architecture documentation as versioned, linted, CI-validated code keeps humans and AI coding agents aligned on current system reality.

### Licensing & Provenance Hygiene

- **`structurizr/cli @ 64464b1`**: **Apache-2.0**.
- **`adr/madr @ 0aeec91`**: **MIT OR CC0-1.0**.
- **`mermaid-js/mermaid @ 13d747f`**: **MIT** *(note: sparse docs paths were empty on disk in `INV-024/03`; security/config guidance is synthesized conceptually)*.
- **Quarantined Sources**: `arc42/arc42-template` (`CC-BY-SA-4.0`) and `isaqb-org/*` (proprietary) are referenced **conceptually only** -- zero verbatim copy.
- **`.NET <= 10` Cap**: Any `.NET` architecture-testing references (such as `ArchUnitNET`) target `.NET 8/9/10` only.

## 2. Decision & Justification Matrix ([+] vs. [ ] vs. [-])

| ID | Status | Title | Evidence | 5-Pillar Rationale Summary |
|---|---|---|---|---|
| `BP-01` | `[+]` | Structurizr CI `ValidateCommand` & `InspectCommand` | `P01` | Catches broken model links, syntax defects, and missing element descriptions before publishing diagrams. |
| `BP-02` | `[+]` | Modular Workspace Composition (`MergeCommand`, `Lock`/`Unlock`) | `P02` | Federates team-owned architecture fragments safely and prevents concurrent CI publish races. |
| `BP-03` | `[+]` | Structured ADR Lifecycle Frontmatter (`status`/`superseded by`) | `P03` | Preserves immutable decision history, RACI ownership, and explicit supersession chains in Git. |
| `BP-04` | `[+]` | Right-Sized ADR Templates, `.markdownlint.yml` & `ADR-0000` | `P04` | Lowers authoring friction with minimal templates while keeping formatting consistent in CI. |
| `BP-05` | `[+]` | Mermaid Security Hygiene (`strict`/`sandbox` + `maxTextSize`) | `P05` | Prevents DOM XSS and browser DoS from untrusted or oversized diagrams. |
| `BP-06` | `[+]` | Read-Only Brownfield Cartography Before Refactoring | `P07` | Grounds target designs in real traffic, FK dependencies, and coupling hotspots instead of stale slides. |
| `BP-07` | `[+]` | Incremental Modernization (Strangler Fig/ACL, Expand-Contract, Branch by Abstraction) | `P08`, `P09`, `P10` | Delivers zero-downtime migration with instant rollback and shadow-traffic parity checks. |
| `BP-08` | `[+]` | Automated Doc-Sync & Progressive Context Budgeting (`<= 24 KB`) | `P11` | Keeps root entry points lean and CI-verified for both human engineers and AI coding agents. |
| `CP-01` | `[ ]` | Conceptual `arc42` Tailoring & Last Responsible Moment | `P06` | Valid when selecting only sections answering active stakeholder questions; never fill all 12 blindly. |
| `CP-02` | `[ ]` | Automated CI Architecture Fitness Functions | `P12` | Enforces measurable invariants (layer boundaries, zero cycles, latency caps) alongside human ADR reviews. |
| `AP-01` | `[-]` | Big-Bang Rewrite Without Parity Harness | `P13` | Combines multi-quarter delivery drought, shifting scope, and unverified edge-case regressions. |
| `AP-02` | `[-]` | Stale GUI Diagrams & Mutating/Deleting Accepted ADRs | `P14` | Destroys institutional memory and guarantees drift between deployed systems and documentation. |
| `AP-03` | `[-]` | Rendering Untrusted Mermaid with `securityLevel: loose` | `P05`, `P14` | Opens raw HTML/script execution (DOM XSS) vectors inside docs portals and PR viewers. |

## 3. Recommended Best Practices ([+]) & Conditional Patterns ([ ])

### `BP-01` `[+]`: CI Model Validation & Inspection (`ValidateCommand`, `InspectCommand`)

- **Why Best Practice**: Running `structurizr-cli` `ValidateCommand` and `InspectCommand` (`structurizr/cli @ 64464b1`) in CI verifies DSL syntax, relationship integrity, and quality heuristics before diagrams are published. Across the 5 pillars: enforces correctness (no broken edges), security (surfaces undocumented external boundaries), perf (fails fast on PRs), maintainability (single model -> multiple C4 views), and ops hygiene (prevents publishing broken docs).
- **Why Not Alternatives**: Exporting PNG/SVG images manually from GUI tools bypasses automated review and silently drifts after the first refactor.

### `BP-02` `[+]`: Modular Workspace Composition (`MergeCommand`, `Lock`/`Unlock`)

- **Why Best Practice**: Federating team-owned architecture fragments via `MergeCommand` and serializing CI updates with `LockCommand`/`UnlockCommand` avoids merge bottlenecks on a single monolithic workspace file while eliminating concurrent publish races (`INV-024/03` `P02`).
- **Why Not Alternatives**: A single unpartitioned workspace edited concurrently by many teams creates constant conflicts and stale overwrites.

### `BP-03` `[+]`: Structured ADR Lifecycle Frontmatter (`status` + `superseded by`)

- **Why Best Practice**: Capturing `status` (`proposed`, `rejected`, `accepted`, `deprecated`, `superseded by ADR-XXXX`), `date`, `decision-makers`, `consulted`/`informed` (RACI), and decision drivers in YAML frontmatter (`adr/madr @ 0aeec91`, `template/adr-template.md`) makes architectural trade-offs searchable, auditable, and immutable.
- **Why Not Alternatives**: Overwriting accepted ADRs or hiding decisions in chat threads erases the rationale behind production constraints.

```yaml
---
status: "accepted"
date: 2026-12-19
decision-makers: ["platform-arch"]
consulted: ["security-team", "sre-team"]
informed: ["app-engineering"]
---
# Use Expand-Contract Migrations for Breaking Schema Changes

## Context and Problem Statement
Rolling deploys run old and new application binaries concurrently against one database.

## Decision Outcome
Chosen option: 4-phase Expand-Contract migrations (`superseded by` none).
```

### `BP-04` `[+]`: Right-Sized ADR Templates, `.markdownlint.yml` & `ADR-0000`

- **Why Best Practice**: Pairing minimal Markdown templates (`adr-template-bare-minimal.md`) with `.markdownlint.yml` CI formatting checks and an `ADR-0000` explaining repository conventions keeps friction low so engineers actually write ADRs, while ensuring consistent structure and easy machine indexing.
- **Why Not Alternatives**: Heavyweight multi-page mandatory templates deter adoption and encourage vague boilerplate instead of concrete trade-offs.

### `BP-05` `[+]`: Mermaid Security Hygiene (`strict`/`sandbox` + `maxTextSize`)

- **Why Best Practice**: Configuring Mermaid renderers with `securityLevel: "strict"` or `"sandbox"` and bounded `maxTextSize` / edge caps prevents untrusted or user-editable diagrams from injecting raw HTML/scripts (DOM XSS) or freezing browsers (client-side DoS).
- **Why Not Alternatives**: Using `securityLevel: "loose"` with unbounded graph sizes exposes documentation portals and PR viewers to XSS and rendering stalls.

```json
{
  "securityLevel": "strict",
  "startOnLoad": false,
  "maxTextSize": 50000,
  "maxEdges": 250,
  "flowchart": { "htmlLabels": false }
}
```

### `BP-06` `[+]`: Read-Only Brownfield Cartography Before Refactoring

- **Why Best Practice**: Before proposing any target architecture, perform read-only discovery against actual runtime telemetry, foreign-key constraints, bounded contexts, and coupling hotspots (`INV-024/03` `P07`). Accurate baseline maps prevent costly redesigns built on outdated slide decks.
- **Why Not Alternatives**: Designing a greenfield target solely from stakeholder memory routinely overlooks hidden synchronous dependencies and shared database tables.

### `BP-07` `[+]`: Incremental Modernization (Strangler Fig/ACL, Expand-Contract, Branch by Abstraction)

- **Why Best Practice**: Replace legacy systems incrementally with safe rollback at every step:
  - **Strangler Fig + ACL**: Route migrated endpoints incrementally through an edge gateway (see Subject F [`multi-cloud-niche-providers-and-ha.md`](../../cloud-iac/providers-iac-emulators/multi-cloud-niche-providers-and-ha.md)) while translating legacy schemas through an explicit Anti-Corruption Layer.
  - **Expand-Contract DB Migrations**: Execute zero-downtime schema changes across 4 phases (expand nullable column + dual-write -> backfill & verify -> switch reads -> contract old column after rollback window).
  - **Branch by Abstraction + Shadow Traffic**: Introduce an internal seam interface, deploy the replacement dark behind read-only shadow comparison, verify response/latency parity quantitatively, then ramp traffic progressively.
- **Why Not Alternatives**: Big-bang cutovers remove incremental rollback and defer parity discovery until a high-stakes launch window.

```sql
-- Original illustrative 4-phase Expand-Contract outline (PostgreSQL-style)
-- Phase 1 (Expand):   ALTER TABLE orders ADD COLUMN total_cents BIGINT;
-- Phase 2 (Backfill): UPDATE orders SET total_cents = ROUND(total * 100) WHERE total_cents IS NULL;
-- Phase 3 (Switch):   Deploy app reading total_cents; keep dual-write during rollback window.
-- Phase 4 (Contract): ALTER TABLE orders DROP COLUMN total;
```

### `BP-08` `[+]`: Automated Doc-Sync & Progressive Context Budgeting (`<= 24 KB`)

- **Why Best Practice**: Treating architecture docs as living index layers (`<= 24 KB` root entry points, progressive `INDEX.md` hubs, and CI link/freshness checks) aligns with `INV-016` [`context-engineering-knowledge-and-memory.md`](../../agentic/context-and-memory/context-engineering-knowledge-and-memory.md). Both humans and AI coding agents retrieve accurate context without hitting token bloat or stale-doc hallucinations.
- **Why Not Alternatives**: Monolithic unindexed wikis exceed context budgets and decay quickly without automated broken-link or freshness checks.

### `CP-01` `[ ]`: Conceptual `arc42` Tailoring & Last Responsible Moment

- **Apply Only When**: Documenting enterprise or regulated systems where stakeholders benefit from a consistent high-level section taxonomy (context, constraints, runtime, cross-cutting concerns, risks) while deferring irreversible vendor choices until evidence requires commitment.
- **Do NOT Apply When**: Filling all 12 sections blindly for small microservices, or copying copyrighted `CC-BY-SA-4.0`/`isaqb-org` template prose verbatim.
- **Why Conditional**: High signal when tailored leanly; creates maintenance drag and empty-section noise when treated as a bureaucratic checklist.

### `CP-02` `[ ]`: Automated CI Architecture Fitness Functions

- **Apply Only When**: Critical invariants can be expressed deterministically (layering boundaries via `ArchUnit`, zero circular dependencies, `maxTextSize`, zero prod-secret literals as in Subject F [`iac-state-secrets-and-zero-trust.md`](../../cloud-iac/providers-iac-emulators/iac-state-secrets-and-zero-trust.md)).
- **Do NOT Apply When**: Attempting to encode subjective business-strategy alignment purely as brittle static rules.
- **Why Conditional**: Prevents structural drift automatically on every PR, but still requires human ADR reviews for strategic trade-offs.

## 4. Non-Best-Practices & Anti-Patterns ([-])

### `AP-01` `[-]`: Big-Bang Rewrite Without Parity Harness or Feature Freeze

- **What It Looks Like**: Freezing feature delivery for multiple quarters to rewrite a legacy system from scratch, with cutover scheduled before quantitative parity tests exist.
- **Why It Is a Bad Practice**: `INV-024/03` (Section 3, `P13`) marks Big-Bang rewrites as very high risk with low rollback safety due to shifting requirements and unverified edge-case regressions.
- **Replace With**: Incremental Strangler Fig + ACL, Expand-Contract DB migrations, and Branch by Abstraction + shadow traffic (`BP-07`).

### `AP-02` `[-]`: Stale GUI Diagrams & Deleted/Mutated Accepted ADRs

- **What It Looks Like**: Storing architecture exclusively as manually exported PNGs/PPTX slides, or editing/deleting accepted ADRs in place when direction changes.
- **Why It Is a Bad Practice**: `INV-024/03` (`P14`) shows manual exports drift immediately and mutating accepted ADRs destroys institutional memory of why constraints existed.
- **Replace With**: CI-validated Diagrams-as-Code (`BP-01`, `BP-02`) and immutable ADR `superseded by` chains (`BP-03`, `BP-04`).

### `AP-03` `[-]`: Rendering Untrusted Mermaid with `securityLevel: loose`

- **What It Looks Like**: Enabling `securityLevel: "loose"` and `htmlLabels: true` with no `maxTextSize` cap on user-editable or repository-contributed Mermaid blocks.
- **Why It Is a Bad Practice**: `INV-024/03` (`P05`, `P14`) warns that `loose` mode opens raw HTML/DOM XSS vectors and unbounded graphs cause client-side DoS.
- **Replace With**: `securityLevel: "strict"` or `"sandbox"`, `htmlLabels: false`, and explicit `maxTextSize`/`maxEdges` bounds (`BP-05`).

## 5. Production Hardening & Review Checklist

- [ ] CI runs `ValidateCommand` / `InspectCommand` on Structurizr DSL workspaces before publishing (`BP-01`).
- [ ] Multi-team architecture models use `MergeCommand` with `Lock`/`Unlock` publish guards (`BP-02`).
- [ ] Every accepted ADR carries `status`, `date`, RACI fields, and immutable `superseded by` links (`BP-03`).
- [ ] Repo includes `ADR-0000`, minimal ADR template, and `.markdownlint.yml` CI check (`BP-04`).
- [ ] Mermaid rendering enforces `securityLevel: "strict"` (or `"sandbox"`), `htmlLabels: false`, and `maxTextSize` (`BP-05`).
- [ ] Read-only brownfield cartography (telemetry, FKs, coupling) precedes modernization proposals (`BP-06`).
- [ ] Migrations use Strangler Fig + ACL, 4-phase Expand-Contract DB changes, or Branch by Abstraction + shadow traffic (`BP-07`).
- [ ] Root entry-point docs stay `<= 24 KB` with CI link/freshness checks (`BP-08`).
- [ ] No verbatim copy from quarantined `arc42-template` (`CC-BY-SA-4.0`) or `isaqb-org/*` sources (`CP-01`).
- [ ] Zero Big-Bang rewrite cutovers or `securityLevel: "loose"` Mermaid configs remain (`AP-01`, `AP-03`).

## 6. Source Citations

- [`../methodology.md`](../../methodology.md) -- Stage 3 justification rubric and formatting contract.
- `INV-024/03` (`03-architecture-docs-diagrams-and-modernization.md`) -- Primary static analysis (`P01`--`P14`), diagram/modernization matrices, and `structurizr/cli @ 64464b1` / `adr/madr @ 0aeec91` / `mermaid-js/mermaid @ 13d747f` citations.
- [`../agentic-workflows/context-engineering-knowledge-and-memory.md`](../../agentic/context-and-memory/context-engineering-knowledge-and-memory.md) -- `INV-016` doc-sync and progressive context budgeting (`<= 24 KB`).
- [`../cloud-and-iac/iac-state-secrets-and-zero-trust.md`](../../cloud-iac/providers-iac-emulators/iac-state-secrets-and-zero-trust.md) -- Subject F IaC linting and secret-hygiene fitness functions.
- [`../cloud-and-iac/multi-cloud-niche-providers-and-ha.md`](../../cloud-iac/providers-iac-emulators/multi-cloud-niche-providers-and-ha.md) -- Subject F edge routing and failover topologies for Strangler Fig cutovers.
