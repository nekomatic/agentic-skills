# External Reference: kitakkun/kotlin-compiler-plugin-skills

For **how to use FIR/IR extension APIs and step-by-step implementation procedures**, consult the topic-specific guides in the external `kotlin-compiler-plugin` skill from [kitakkun/kotlin-compiler-plugin-skills](https://github.com/kitakkun/kotlin-compiler-plugin-skills). This file is the mapping table (SSOT within this skill).

- Source: [kitakkun/kotlin-compiler-plugin-skills](https://github.com/kitakkun/kotlin-compiler-plugin-skills) (author: kitakkun, **MIT License**). Content is referenced by URL rather than copied here.
- Baseline: Kotlin 2.4.x. API claims are verified against `JetBrains/kotlin` source (`EVIDENCE.md`). API changes across Kotlin versions are recorded in `CHANGES.md` (present where applicable).
- `verification/` contains 13 working reference plugins: https://github.com/kitakkun/kotlin-compiler-plugin-skills/tree/main/verification

## How to Retrieve Guides

1. **Prefer a local installation if present.** It is installed if either holds:
 - `kotlin-compiler-plugin` appears in the available skills list.
 - `skills/kotlin-compiler-plugin/references/` exists under `~/.claude/plugins/cache/` (check with `find ~/.claude/plugins/cache -path '*kotlin-compiler-plugin/references*' -name guide.md`).
2. Otherwise fetch the raw URL via WebFetch or `curl -fsSL <url>`:

```
https://raw.githubusercontent.com/kitakkun/kotlin-compiler-plugin-skills/main/skills/kotlin-compiler-plugin/references/<topic>/guide.md
```

Replace `guide.md` with `EVIDENCE.md` or `CHANGES.md` when needed (not every topic has both).

To recommend installation to the user in Claude Code:

```
/plugin marketplace add kitakkun/kotlin-compiler-plugin-skills
/plugin install kotlin-compiler-plugin-skills@kotlin-compiler-plugin-skills
```

## Topic Index (24)

URL format: `<base>/<topic>/guide.md` where `<base>` = `https://raw.githubusercontent.com/kitakkun/kotlin-compiler-plugin-skills/main/skills/kotlin-compiler-plugin/references`.

### Foundation

| Topic | When to Read |
|---|---|
| `compiler-plugin-bootstrap` | Scaffolding a new plugin, hello-world, and overall registration flow |
| `compiler-plugin-debugging` | Visualizing behavior with `MessageCollector`, IR dumps, and debugger attach |
| `compiler-plugin-testing` | Writing official test-infra tests (diagnostic tests / IR box tests) |
| `gradle-plugin-integration` | Packaging as a Gradle plugin via `KotlinCompilerPluginSupportPlugin` |
| `multi-version-kotlin-support` | Supporting multiple Kotlin versions from a single plugin artifact |

### FIR (K2 Frontend)

| Topic | When to Read |
|---|---|
| `fir-extensions-overview` | Overview of the 17 FIR extension points, `FirSession` lifecycle, and selection |
| `fir-predicate-system` | Annotation matching DSL (`annotated` / `parentAnnotated`, etc.) used in nearly all FIR extensions |
| `fir-additional-checkers-extension` | Reporting custom compile-time diagnostics (warnings/errors) |
| `fir-declaration-generation-extension` | Synthesizing source-visible classes, functions, properties, or constructors |
| `fir-supertype-generation-extension` | Injecting supertypes (interfaces/base classes) into existing classes |
| `fir-status-transformer-extension` | Modifying declaration modifiers (visibility, modality, inline, etc.) |
| `fir-expression-resolution-extension` | Injecting implicit extension receivers during call resolution |
| `fir-session-components` | Sharing computed state across FIR extensions |
| `fir-type-attribute-extension` | Attaching plugin-specific attributes to types (e.g., `@Positive Int`) |
| `fir-sam-conversion-transformer-extension` | Customizing SAM conversions (sam-with-receiver pattern) |
| `fir-assign-expression-alterer-extension` | Rewriting `x = v` into an arbitrary statement (e.g., `x.assign(v)`) |
| `fir-function-type-kind-extension` | Defining a new function type family (e.g., `@Composable -> Unit`) |
| `fir-function-call-refinement-extension` | Refining return types at call sites (dataframe schema inference; advanced/unstable) |
| `fir-scripting-extensions` | Defining a `.kts`-style scripting dialect |
| `fir-repl-snippet-extensions` | Implementing REPL/Jupyter-style dialects (cross-snippet visibility) |

### IR (Backend)

| Topic | When to Read |
|---|---|
| `ir-plugincontext-usage` | Symbol lookup, diagnostic reporting, metadata registration (read first for IR) |
| `ir-call-rewriting` | Replacing calls in user code with different calls |
| `ir-body-modification` | Rewriting existing function bodies (including filling bodies of FIR-declared stubs) |
| `ir-synthetic-class-generation` | Synthesizing new IR classes (IR counterpart of FIR-generated declarations) |

## Splitting Usage Between This Skill and kitakkun Guides

| Question | This Skill (`kotlin-compiler-plugin-ref`) | kitakkun Guide |
|---|---|---|
| "Are there existing plugins doing something similar?" | `overview.md` / `patterns.md` / `details/` (30+ precedents with source URLs) | -- |
| "How do I write that Extension API?" | Precedent code in `details/` | Matching `fir-*` / `ir-*` guide (latest API usage) |
| Extension Point selection | Selection guides + precedents in `patterns.md` | `fir-extensions-overview` |
| Multi-Kotlin version support | `compat-module-setup.md` / `source-set-separation.md` / `multi-version-workflow.md` / `version-gating.md` / `reflection-shim.md` | Read alongside `multi-version-kotlin-support` + each guide's `CHANGES.md` |
| Testing | kctfork-based (`ci-matrix.md`) | `compiler-plugin-testing` (official diagnostic/box test infra) |
| Debugging | `troubleshooting.md` (version-drift failures) | `compiler-plugin-debugging` (IR dump / `MessageCollector` / debugger) |

- Use this skill for precedent search and architectural decisions, and kitakkun guides for implementation-time API verification.
- If the two disagree, prefer whichever is closer to the target project's Kotlin version: kitakkun guides target 2.4.x, while `details/` reflects the upstream source at survey time.
