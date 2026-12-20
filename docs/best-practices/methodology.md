# Multi-Stack Engineering Methodology: Distillation & Justification Rubric

This document governs how distilled guidance under `docs/best-practices/` is promoted,
classified, justified, cited, and handed off to deliverable skills under `skills/`.
Every topic document across all `16` scopes (`78` topic documents) and all `14` active
deliverable skill scopes MUST follow this rubric equally across stacks.

## 1. Core Constraints

- **Pinned GA Runtime & Specification Baselines**: All recommendations, APIs, target
  baselines, and original snippets MUST target supported GA releases and exclude
  pre-release previews unless explicitly flagged as unsupported/historical:

  | Ecosystem / Scope | Pinned GA Baseline | Notes / Exclusions |
  |---|---|---|
  | **`.NET` (`C#` & `F#`)** | `.NET 8 / 9 / 10` (`C# 12--14`, `F# 8--10`) | Stable GA TFMs only; exclude `.NET 11` / `C# 15` previews (`net11.0`). Explicitly differentiate **`netstandard2.0`** (cross-runtime baseline incl. `.NET Framework 4.6.1--4.8` and required for Roslyn analyzers/source generators) vs. **`netstandard2.1`** (`.NET Core 3.0+` / `.NET 5--10` / modern Mono/Unity; **unsupported on `.NET Framework`** and invalid for Roslyn analyzers/generators) |
  | **JVM & Kotlin** | Java `21+` LTS, Kotlin `2.x` (`K2` FIR/IR), Gradle `8+` | Covers Spring Boot, Ktor, Arrow, JPA/Flyway, Kafka, Temporal, IntelliJ Platform, and KMP |
  | **Native (`C` / `C++` / `Rust`)** | `C11`/`C17`, `C++20`/`C++23`, Rust `1.80+` (`edition 2021+`) | Covers `libuv`, Abseil, CMake, Tokio, Axum, SQLx, Clippy, ASan/UBSan/TSan, and Miri |
  | **Python** | Python `3.12+` (`uv`, PEP 723, Pydantic v2, Ruff) | Covers strict typing (`mypy`/`pyright`), structured `asyncio.TaskGroup`, and isolated `uv` environments |
  | **PL, Compilers & Hardware** | Language-agnostic (HM/HKT, MLIR/LLVM, e-graphs, IEEE 754 / FP8 / SIMD) | Covers formal type soundness, SSA/bytecode VMs, and deterministic numerics across CPU/GPU/NPU/MCU |
  | **Audio DSP & Embedded RE** | Lock-free C++17/20 & Rust DSP; M68k / dual-CPU clean-room RE | Zero heap allocations on audio threads; strict clean-room vs. dirty-room quarantine |
  | **Cross-Stack, Cloud, K8s & AI/ML** | PostgreSQL/SQLite/NoSQL, OpenAPI/gRPC, Terraform/OpenTofu/Pulumi, K8s, PyTorch/MCP/ACP | Covers both active `xstack` skills and docs-only scopes (`ai-ml`, `architecture`, `cloud-iac`, `containers-k8s`, `hardware`, `certifications`) |
  | **Agentic Workflows & Editorial** | `agentskills.io`, `llmstxt.org`, Diataxis, EARS, ISO 24495, WCAG, ASD-STE100 | Stack-agnostic harness, hooks, plugins, RPI planning, Ralph loops, swarms, and docs/visual standards |

- **Static-Only / No Execution**: All underlying upstream repository analysis
  (`INV-001`--`INV-039`) is strictly static and read-only. No collected third-party
  code, build script, generator, or skill script is compiled, restored, tested, or
  executed during analysis.
- **License & Paywall-Summarization Hygiene**: Respect all third-party licenses.
  Distill idioms and write minimal, **original**, idiomatic illustrative snippets
  (~10--35 lines) rather than copying large verbatim blocks. Flag commercial or
  restrictive licensing terms explicitly across all ecosystems (for example, `Duende`
  runtime packages, `MediatR`/vendor changes, `isocpp/CppCoreGuidelines` custom license,
  `BSD-3-Clause`, `Apache-2.0`, `UIUC/NCSA`, `GPL`/`LGPL`/`AGPL`, `BSL-1.1`, `CC-BY-SA-4.0`,
  or missing `LICENSE` files). For proprietary or paywalled editorial/architecture
  standards (`AP Stylebook`, `CMOS`, `ISO 24495-1`/`-2`, full `ASD-STE100` dictionary,
  `TOGAF`, `iSAQB`), summarize public high-level principles only and point to official
  specs or OSS linter packages (`Vale`) -- never reproduce copyrighted word lists or
  exam banks verbatim.
- **Encoding & Formatting**: Save general Markdown documentation as **UTF-8 with BOM**,
  using printable ASCII characters only (`NonASCII=0`, `BadCtrl=0`), with balanced
  triple-backtick fences and verified relative links. **Exception (`SKILL.md` & `llms.txt`)**:
  Save every `SKILL.md` and `llms.txt` strictly as **UTF-8 without BOM** (so YAML
  frontmatter `---` sits at byte `0` for strict parsers such as JetBrains IDEs and
  `agentskills.io` loaders). Name nested template fixtures inside `examples/` or
  `assets/` as `SKILL.md.tmpl` so recursive scanners never import dummy skills.

## 2. The 5-Pillar Justification Rubric

Every classification decision (`[+]`, `[ ]`, or `[-]`) MUST be justified explicitly
against the following five pillars rather than asserted by preference or popularity:

| # | Pillar | Evaluation Questions |
|---|---|---|
| 1 | **Correctness & Concurrency** | Is it thread-, borrow-, and ownership-safe under real concurrency? Are lifetimes, RAII/disposal, cancellation, determinism, async state machines, and edge cases sound? Does it prevent silent data corruption, UAF, or deadlocks? |
| 2 | **Security & Threat Resistance** | Does it resist OWASP defects (injection, SSRF, open redirect, CSRF, path traversal, broken authZ), DoS/OOM (unbounded buffers, zip/decompression bombs, ReDoS, recursion overflow), secret/PII leakage, and build-time supply-chain risks? |
| 3 | **Performance & Memory Profile** | Does it avoid unnecessary heap/GC/LOH allocations, redundant buffer copies, lock-free/RT audio glitches, socket/pool exhaustion, sync-over-async starvation, and unbounded queues? Does it honor zero-copy views, backpressure, and pooling lifetimes? |
| 4 | **Maintainability, Portability & Build/Runtime Determinism** | Does it prefer compile-time safety (source generators/AOT/trim compatibility, `K2`/typestate/type checks, explicit C/ABI boundaries, reproducible lockfiles) over fragile runtime reflection? Does it preserve clean boundaries, clear diagnostics, cross-platform paths, and minimal lock-in? |
| 5 | **Operational, Licensing & Cost Hygiene** | Is it observable, testable, gracefully shutdown-safe, and FinOps-conscious? Are upstream maintenance health and license obligations acceptable for production adoption? |

## 3. Classification Criteria (`[+]` vs. `[ ]` vs. `[-]`)

| Notation | Label | Prefix | Definition | Mandatory Justification Fields |
|---|---|---|---|---|
| `[+]` | **Best Practice** | `BP-XX` | Recommended default across standard production workloads. Satisfies all 5 pillars with no unresolved critical hazards. | `Why Best Practice` (5-pillar rationale) + `Why Not Alternatives` (contrasted trade-offs) + minimal original snippet |
| `[ ]` | **Conditional Pattern** | `CP-XX` | Valid **only** within explicit operational, scale, framework, or compatibility boundaries. Involves a documented trade-off or extra hardening burden. | `Apply Only When` + `Do NOT Apply When` + `Why Conditional` (5-pillar trade-off) + minimal original snippet |
| `[-]` | **Non-Best-Practice / Anti-Pattern** | `AP-XX` | Documented failure mode, security vulnerability, sample-only shortcut, unmaintained/broken approach, or deprecated API. | `What It Looks Like` + `Why It Is a Bad Practice` (citing concrete counter-evidence) + `Replace With` |

## 4. Promotion Threshold & Evidence Standards

- Promote a pattern to `[+]` **Best Practice** only when validated across:
  1. Multiple independent upstream repositories (`INV-001`--`INV-039`), OR
  2. An authoritative official specification / first-party reference (`dotnet/AspNetCore.Docs`,
     `dotnet/extensions`, `tokio-rs/tokio`, `rust-lang/rust-clippy`, `abseil/abseil-cpp`,
     `JetBrains/intellij-community`, `spring-projects`, `pydantic/pydantic`,
     `llvm/llvm-project`, `cncf/curriculum`, `agentskills/agentskills`), OR
  3. Multiple verified authoritative web sources / empirical studies (`INV-010`, `INV-016`;
     direct canonical `https://` URLs preferred; paywalled specs summarized conceptually only).
- Real defects, sample shortcuts, and security bugs discovered during static analysis
  across any stack (for example, `libuv` post-`uv_close` use-after-free before `close_cb`,
  Rust `std::sync::MutexGuard` held across `.await`, `KaitaiStream.ProcessZlib` unbounded
  decompression bomb, `FlatBufferVerify.cs` L753 stride-4 bug, `iform-file` path
  traversal, and `JetBrains/skills` catalog/frontmatter drift) MUST be cited honestly as
  `[-]` counter-evidence rather than silently omitted.
- Distinguish **library sample shortcuts** (fine for local demos, unsafe in production)
  from **recommended API design**.

## 5. Required Document Structure (Domain Best-Practice Docs)

Every topic file at `docs/best-practices/<scope>/<domain>/<topic>.md` follows this uniform layout:

1. **Title & Metadata Header**: Domain, Target Scope, Side (Server / Client / Tooling / Shared),
   Justification Rubric link (`../../methodology.md`), and Primary Evidence (`INV-NNN` IDs and
   upstream repository/spec attributions).
2. **`## 1. Context & When to Apply`**: Problem boundary, target workloads, and key
   version/licensing caveats.
3. **`## 2. Decision & Justification Matrix ([+] vs. [ ] vs. [-])`**: Complete summary
   table listing every `BP-XX`, `CP-XX`, and `AP-XX` ID with exact classification and
   5-pillar rationale summary.
4. **`## 3. Recommended Best Practices ([+]) & Conditional Patterns ([ ])`**: Detailed
   justified entries with minimal original illustrative snippets.
5. **`## 4. Non-Best-Practices & Anti-Patterns ([-])`**: Concrete failure modes, real
   counter-evidence, and explicit replacements.
6. **`## 5. Production Hardening & Review Checklist`**: Actionable `[ ]` verification items
   for PR reviews and architecture audits.
7. **`## 6. Source Citations`**: Relative link to `../../methodology.md` plus upstream
   repository (`<owner>/<repo> @ <sha>`), paper, and official specification citations.

## 6. Deliverable Skill Contract (`skills/`)

Distilled documents serve as the canonical knowledge baseline for self-contained
deliverable skills under `skills/`. Follow
[`standards-and-multi-style-skill-authoring.md`](agentic/skill-engineering/standards-and-multi-style-skill-authoring.md),
[`editorial-spec-and-domain-style-packs.md`](agentic/skill-engineering/editorial-spec-and-domain-style-packs.md),
and [`deep-knowledge-skills-and-granularity.md`](agentic/skill-engineering/deep-knowledge-skills-and-granularity.md):

- **Strict Self-Containment**: Deliverable skills under `skills/` MUST be standalone
  and self-contained (zero dependencies on external `docs/` files, zero `../` escapes
  outside the skill folder). Embed required rubrics, templates, and reference tables
  directly inside each skill's own `references/` or `assets/`.
- **4-Layer Verifiability vs. Nuance Split**:
  1. *Layer 1 (Machine-Checked, 0 prompt tokens)*:
     - `.NET` / `F#`: `.editorconfig`, `Directory.Build.props`, Roslyn analyzers, `BannedSymbols.txt`, `ArchUnitNET`
     - JVM / Kotlin: `Detekt`, `NullAway`, `ErrorProne`, Gradle convention/verification plugins
     - Native (`C` / `C++` / `Rust`): `Clippy`, `Miri`, `Clang-Tidy`, `-Wall -Wextra -Werror`, ASan/UBSan/TSan
     - Python: `Ruff`, `mypy`/`pyright`, `uv` lockfiles
     - Editorial / Cross-Stack / Agentic: `Vale`, `markdownlint`, `axe-core`, and bundled PEP 723 `scripts/*.py` / `.ps1` gates (`uv run` / `npx`)
  2. *Layer 2 (Path-Scoped Conventions)*: `.github/instructions/*.instructions.md`
     with narrow globs and root `DESIGN.md` token contracts.
  3. *Layer 3 (On-Demand `SKILL.md`)*: Progressive-disclosure workflows, decision
     tables, critics, and routers (`<= 200--300` lines, hard max `500`, flat 1-hop
     `references/*.md` with ToC when `> 150` lines, zero `../` escapes).
  4. *Layer 4 (Always-On `AGENTS.md`)*: Lean (~60--150 lines) irreducible repo
     commands, layout, and security boundaries only.
- **Two-Stage Separation Protocol**: Separate **`Stage A: Reason / Architect / Draft`**
  from **`Stage B: Deterministic Linters + Targeted Style / Critic Pass`** so heavy
  style rules never compete with deep reasoning (`ManyIFEval`, `Self-Refine`).
- **Hybrid Collective Architecture & Standalone Companions**: Consolidate domain `ref`, `style`, `knowledge`, `tech`, `architect`, and `pipeline` prose into **`1` Collective Technology Skill** per domain (`metadata.style: tech`, <= 280L `SKILL.md`, categorized `references/`, original MIT `examples/`), while retaining standalone **`-review`** (two-pass PR critic), **`-gates`** (script-backed static CI gate), and mutually exclusive methodology (`pipeline` / `style`) companions.
  - Isolate mutually exclusive philosophies (`Chicago` vs. `London` TDD, `TCR` microcycle, `AP` vs.
    `CMOS`, `WCAG`, `ASD-STE100`, `anti-slop`) in separate opt-in companion skills (`H8`).
  - Use strictly the 6 `agentskills.io` frontmatter keys with `USE FOR:` and
    mirrored `DO NOT USE FOR:` exclusions (`<= 1,024` chars, zero XML `<T>` tags).
  - Verify `<50%` cross-skill keyword overlap and pass `>= 20`-prompt trigger and
    dormancy eval suites (`expect_activation: "false"`).
- **Controlled-Language `SKILL.md` Prose & Wrapper Separation**: Write instructions
  with `ASD-STE100`-style concise imperatives (`<= 20` words), uppercase `RFC 2119`
  keywords (`MUST`, `SHOULD`, `MAY`), and positive replacement tables (`Use X instead
  of Y`) derived directly from `BP-XX` and `AP-XX` pairs. Explicitly separate
  passive **Reference/Router** skills (0 execution tools) from executable **Tool/CLI
  Wrapper** skills (`allowed-tools`).
