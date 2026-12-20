# Operations: Published Artifact Verification, Versioning Policy, and In-Repo Skills/Rules

Operational patterns for maintaining a compiler plugin over time. Examples draw from TBSten/debuggable-compiler-plugin (`scripts/`, `.claude/skills/`, `docs/test-strategy.md`) and TBSten/capture-compiler-plugin (`docs/versioning.md`, `.claude/rules/`).

## 1. Smoke Test via `mavenLocal` (Published Artifact Verification)

Unit tests using kctfork pass the `Registrar` directly to an in-process compiler, so they **cannot** catch these regressions:

- Shadow JAR missing a compat module or `META-INF/services` entries.
- Wrong plugin marker, POM, or Gradle Module Metadata (consumer cannot resolve, or stdlib version gets bumped unexpectedly).
- Real KGP `SubpluginArtifact` resolution (including native/wasm classpaths).

To catch these: run `publishToMavenLocal` -> build a **standalone consumer project** (not included in the root build; resolves plugin id + version from `mavenLocal`) with the target Kotlin version -> verify injected symbols in bytecode via `javap -p -c`.

**Actual file: `assets/scripts/smoke-test.sh`**. Copy to `<project-root>/scripts/` and run `chmod +x`. **Run the script as-is without rewriting or reimplementing it.**

```bash
# Verify symbols are injected
scripts/smoke-test.sh --kotlin 2.3.20 --consumer integration-test/smoke \
  --class build/classes/kotlin/jvm/main/example/CounterStore.class --expect debuggableFlow,logAction
# Verify zero-overhead when disabled via DSL
scripts/smoke-test.sh --kotlin 2.3.20 --consumer integration-test/smoke-disabled \
  --class build/classes/kotlin/jvm/main/example/CounterStore.class --expect debuggableFlow,logAction --absent
```

In the consumer's `settings.gradle.kts`, read `settings.providers.gradleProperty("integration.kotlin")` as the Kotlin plugin version and pick matching Compose versions with `when`. For KMP consumers, also run `compileKotlin<Target>` for native/wasm/js to catch ShadowJar loading regressions. In CI, run this across the SSOT matrix (`ci-matrix.md`).

## 2. Local Parallel Reproduction of the CI Matrix

`compiler-plugin-test.sh --all` runs serially. To run all versions faster locally (pattern from `scripts/test-all.sh` / `smoke-test-all.sh`):

- Run Gradle inside a per-worker `rsync` copy (`.local/tmp/test-worker-<version>/`) to avoid `build/` collisions. Share `GRADLE_USER_HOME` (dependency cache is file-locked and avoids redownloading).
- For smoke tests, run `publishToMavenLocal` **once up front** and pass `--skip-publish` to workers (concurrent writes to `~/.m2` race).
- Default parallelism to `CPU/2` (capped at 4), configurable via `--serial` / `--parallel N`.
- Print a final summary table (`version / result / duration / log path`) and exit non-zero if any worker fails.

## 3. Versioning Policy (SemVer)

For independently released compiler plugins, supported Kotlin versions are part of compatibility alongside the public API:

| Change | Bump |
|---|---|
| Breaking change to public API (runtime / Gradle DSL / plugin id) | MAJOR |
| **Adding a supported Kotlin version** (e.g., new compat module) | MINOR (does not affect existing users) |
| **Removing a supported Kotlin version** | MAJOR (forces users to upgrade Kotlin) |
| Adding DSL options or features | MINOR |
| Bug fixes / internal refactors | PATCH |

Compiler plugin internals (FIR/IR extensions, compat SPI, diagnostic IDs) are not public API. During `0.x`, breaking changes are allowed in MINOR releases if noted in release notes. Keep `VERSION_NAME` in `gradle.properties` as the single version SSOT.

## 4. In-Repo Skills for Scattered Multi-File Updates

Both "supported Kotlin version" and "library version" often touch 10+ files and are easy to miss by hand. Keep dedicated project-local skills under `.claude/skills/`:

| Skill | Purpose |
|---|---|
| `support-kotlin-version` | Pick or create compat module -> sync SSOT / CI / README / kctfork & Compose maps -> run all versions -> update notes. Specializes Step 6 of this skill to the repo's exact file list. |
| `bump-library-version` | Read and update SSOT (`gradle.properties`) and whitelisted sync targets (integration-test properties/catalog, README snippets) one file at a time -> `grep` sweep for the old version string to catch omissions -> commit `chore(release): bump to X.Y.Z`. |

Key tips: start with why the skill exists and a **table of touched files (path / role / when to edit)**. Explicitly list files **not** to touch (app `versionName`, third-party versions, `.local/`). Script deterministic replacements.

## 5. Enforcing Directory Responsibilities with `.claude/rules/` `paths` Globs

Compat module layouts drift easily. Use path-scoped rules so each directory's responsibility loads only when touching files inside it:

```markdown
---
paths:
    - "compiler-plugin/compat/src/main/kotlin/**/compat/**/*.kt"
    - "compiler-plugin/compat-k*/src/main/kotlin/**/*.kt"
---
This directory contains only the SPI and thin per-version adapters that absorb Kotlin Compiler API drift. Keep business logic in the main module...
```

- Distinguish direct children (`feature/*/*.kt`) from recursive subtrees (`feature/*/*/**`) with globs to apply separate rules per level.
- Maintain a `RULES.md` index table listing each rule's target path and scope.

## 6. Test Strategy Document

Maintain `docs/test-strategy.md` with a coverage matrix showing which layer verifies what, so contributors immediately know where to place tests for new features or Kotlin versions:

| Aspect \ Layer | kctfork unit (version matrix) | IR dump / box | TestKit E2E | mavenLocal smoke (version matrix) | runtime unit |
|---|---|---|---|---|---|
| Transform output | [+] | [+] | | [+] (`javap`) | |
| Gradle DSL -> CLI options | | | [+] | [+] | |
| Published artifact (shadow / marker / metadata) | | | | [+] | |
| Zero-overhead when disabled | [+] | | | [+] (`--absent`) | |

Explicitly mark empty cells as "intentionally uncovered" or "TODO".
