# Add/Remove Supported Kotlin Version -- Workflow

## Contents

- [Step 0: Confirm Requirements and Detect Architecture](#step-0-confirm-requirements-and-detect-architecture)
- [Step 1A: Compat Module Layer](#step-1a-compat-module-layer)
- [Step 1B: Source Set Separation](#step-1b-source-set-separation)
- [Step 2: Update Common Files](#step-2-update-common-files)
- [Step 3: Run and Triage Tests](#step-3-run-and-triage-tests)
- [Step 4: Update Documentation](#step-4-update-documentation)
- [Checklist](#checklist)
- [Reference Links](#reference-links)
- [Detailed References (Within This Skill)](#detailed-references-within-this-skill)

Detailed workflow for adding or removing supported Kotlin versions in a Kotlin compiler plugin.
Assumes the project already has a multi-version compatibility layer (compat module layer or source set separation).

Referenced from Step 6 of `SKILL.md`.

---

## Step 0: Confirm Requirements and Detect Architecture

Extract the following from the user's request (do not re-ask if already clear):

1. **Target version** -- Kotlin version to add, remove, or replace (stable / Beta / RC / dev).
2. **Operation** -- add / remove / replace.
3. **Project architecture** -- one of:
 - **A: Compat Module Layer** -- `compiler-plugin/compat-kXX/` modules selected at runtime by `ServiceLoader`, bundled into one JAR with ShadowJar.
 - **B: Source Set Separation** -- `src/v2_0_0/kotlin` / `src/pre_2_0_0/kotlin` directories switched by Gradle at build time.

If unclear, inspect `settings.gradle.kts` and `build.gradle.kts`.

### Layout for A (Primary Layout Assumed by This Skill)

```
compiler-plugin/                  # Main impl compiled on baseline Kotlin (published as ShadowJar)
+-- compat/                       # Shared SPI: CompatContext, KotlinToolingVersion, ServiceLoader
+-- compat-k210/                  # Kotlin 2.1.20+ impl
+-- compat-k222/                  # Kotlin 2.2.x impl (delegation: by k210)
+-- compat-k2220/                 # Kotlin 2.2.20+ impl (delegation: by k222)
+-- compat-k230/                  # Kotlin 2.3.0+ impl (delegation: by k2220)
+-- compat-k2320/                 # Kotlin 2.3.20+ (capability flag on/off)
+-- compat-k2321/                 # Kotlin 2.3.21+ (KLIB IC safety)
+-- compat-k240_beta2/            # Kotlin 2.4.0-Beta2+ impl
```

Each compat module pins its own `compileOnly("org.jetbrains.kotlin:kotlin-compiler-embeddable:X.Y.Z")`.

---

## Step 1A: Compat Module Layer

### 1A-1: Check Whether Existing Compat Modules Suffice

Compare each module's `Factory.minVersion` using `KotlinToolingVersion`. The factory with the highest `minVersion <= current` is selected. Beta and RC rank below STABLE (`2.4.0 > 2.4.0-Beta2 > 2.4.0-Beta1`) -- see `./kotlin-tooling-version.md`.

**Decision flow**:

1. Append the target version line to `scripts/supported-kotlin-versions.txt` (SSOT).
2. Run `./scripts/compiler-plugin-test.sh X.Y.Z`.
3. **Pass -> proceed to Step 2.**
4. **Triage by failure pattern**:
 - `NoSuchMethodError` / `NoClassDefFoundError` / `IncompatibleClassChangeError` -> an API boundary changed:
 - Small accessor/enum diff -> absorb with a **reflection-based shim** (`./reflection-shim.md`).
 - Method signature diff -> update the matching compat module or create a new compat module.
 - **New class absent on older Kotlin** (e.g., `FirNamedFunction` introduced in 2.3.20) -> gate the feature with a **capability flag** (`supportsFirCheckers`).
 - kctfork fails to start -> update the kctfork version map (Step 2).

**When removing a version**: remove the SSOT line and update docs/Step 2 files. Keeping the old compat module around is fine (minimizes diff if re-added later).

### 1A-2: When a New Compat Module Is Needed (Delegation Pattern Recommended)

Only add a module when a new API boundary appears. Delegate shared methods to the closest existing module with `by` and override only the differences (typically 10-30 lines per module).

```kotlin
// compiler-plugin/compat-k2320/src/main/kotlin/.../compat/k2320/CompatContextImpl.kt
package me.tbsten.compose.preview.lab.compiler.compat.k2320

import me.tbsten.compose.preview.lab.compiler.compat.CompatContext
import me.tbsten.compose.preview.lab.compiler.compat.k230.CompatContextImpl as K230Impl

class CompatContextImpl : CompatContext by K230Impl() {
    // Override only the differing methods
    override fun supportsFirHintGeneration(): Boolean = true
    override fun supportsFirCheckers(): Boolean = true

    class Factory : CompatContext.Factory {
        override val minVersion: String = "2.3.20"
        override fun create(): CompatContext = CompatContextImpl()
    }
}
```

See `./compat-module-setup.md` for `build.gradle.kts`, `settings.gradle.kts`, `META-INF/services`, and ShadowJar wiring.

---

## Step 1B: Source Set Separation

Add a new source directory using the `src/v{version}/kotlin` or `src/pre_{version}/kotlin` convention.

See `./source-set-separation.md` for full code.

1. **Create directory**: `src/v{major}_{minor}_{patch}/kotlin/`.
2. **Implement `VersionSpecificAPIImpl`**: put version-specific logic there.
3. **Update Gradle's dynamic source-set selection logic** if needed.

---

## Step 2: Update Common Files

Update regardless of architecture.

### 2-1: SSOT (`scripts/supported-kotlin-versions.txt`)

Single source of truth for both the CI matrix and the test script. Adding one line propagates to all CI jobs.

```
2.1.20
2.1.21
...
2.3.21
2.4.0-Beta2   # new line
```

### 2-2: CI Matrix (Dynamic, `fromJSON`)

The CI workflow converts the SSOT into a JSON array and feeds it into the matrix (`resolve-supported-kotlin-versions` job -> `compiler-plugin-test` job). **Template file: `assets/workflows/compiler-plugin-test.yml`** -- if missing, copy it to `.github/workflows/compiler-plugin-test.yml` (or merge into an existing `pull-request.yml`).

**Key points**:
- `fail-fast: false` is mandatory so stable results stay visible even if Beta/RC fails.
- `java-version: 17` in `setup-java` sets the **CI runner JVM**. If kctfork cannot parse a newer JDK version string, pin `javaToolchains.launcherFor { languageVersion.set(JavaLanguageVersion.of(21)) }` on the Gradle test task (see 2-3).

See `./ci-matrix.md` for full YAML and Gradle details.

### 2-3: kctfork Version Map (for Compat Module Unit Tests)

When using kctfork (`ZacSweers/kotlin-compile-testing`), select a version matching the test Kotlin. A small boundary `when` expression is enough:

```kotlin
// compiler-plugin/build.gradle.kts
val testKotlinVersion: String =
    (findProperty("test.kotlin") as String?) ?: libs.versions.kotlin.get()

val kctforkVersion: String = when {
    testKotlinVersion.startsWith("2.1") -> "0.10.0"           // K2JVMCompilerArguments.jvmDefaultStable absent before 2.2.0
    testKotlinVersion.startsWith("2.4") -> "0.13.0-alpha01"   // Follows 2.4 API changes
    else -> libs.versions.kctfork.get()                       // Latest stable by default
}
```

Check latest kctfork releases at https://github.com/ZacSweers/kotlin-compile-testing/releases when adding a new minor.

**Java toolchain pin**: The `kotlin-compiler-embeddable` bundled by kctfork cannot parse Java 26+ version strings. Always pin the test task to Java 21:

```kotlin
tasks.withType<Test> {
    javaLauncher.set(javaToolchains.launcherFor {
        languageVersion.set(JavaLanguageVersion.of(21))
    })
}
```

### 2-4: Compose Multiplatform Map (for KMP/CMP Projects)

If integration tests use Compose Multiplatform, maintain a Kotlin -> Compose version map in nightly/matrix workflows. Check "Supports Kotlin X.Y" in JetBrains/compose-multiplatform release notes.

Example (`.github/workflows/nightly-checking.yml`):

```yaml
matrix:
  include:
    - kotlin_version: '2.3.21'
      compose_version: '1.11.0-alpha04'
    - kotlin_version: '2.4.0-Beta2'
      compose_version: '1.11.0-alpha04'
      gradle_version: '9.4.1'   # if new Kotlin also requires upgrading Gradle wrapper
```

Rewriting `kotlin = "..."` and `compose = "..."` in `gradle/libs.versions.toml` via `sed -i` cleanly switches versions.

### 2-5: README

Update the Supported Kotlin Versions table in both `README.md` and `README.ja.md` (if the repo maintains localized READMEs).

---

## Step 3: Run and Triage Tests

Repeat until all versions and tests are GREEN.

```bash
# Single-version test (compat module + main JVM tests)
./scripts/compiler-plugin-test.sh 2.4.0-Beta2

# All versions (CI equivalent; prints failed versions summary at end)
./scripts/compiler-plugin-test.sh --all
```

If the target project lacks `scripts/compiler-plugin-test.sh`, copy `assets/scripts/compiler-plugin-test.sh` to `<project-root>/scripts/` and run `chmod +x` (also copy `assets/scripts/supported-kotlin-versions.txt` if missing, and edit it to match supported versions). **Run the script as-is without rewriting or reimplementing it.**

### Failure Pattern -> Action

| Symptom | Cause | Fix |
|---|---|---|
| `NoSuchMethodError` | Compiler API called directly by main impl changed | Add a method to `CompatContext` and implement per compat module |
| `NoClassDefFoundError` | Class introduced in newer Kotlin loaded too early | Gate with a `CompatContext.supportsXxx` capability flag (`./version-gating.md`) |
| `IncompatibleClassChangeError` | Binary signature changed (return type / param) | Absorb with a reflection shim (`./reflection-shim.md`) |
| `Cannot parse 'X' as Java version` | kctfork cannot parse newer JDK version string | Pin test JVM toolchain to `JavaLanguageVersion.of(21)` |
| `metadata version is X.Y.0` | Test classpath Kotlin differs from baseline | Add `-Xskip-prerelease-check -Xskip-metadata-version-check` to `compileTestKotlin` |
| KGP init failure | `force` resolution leaked into main classpath | Restrict `force` to `testCompileClasspath` / `testRuntimeClasspath` |

See `./troubleshooting.md` for reproduction steps and Gradle snippets.

---

## Step 4: Update Documentation

Once all versions are GREEN:

1. **`docs/support-kotlin-versions.md`** (SSOT doc for compat layout and current support matrix)
 - Update the support matrix table.
 - Add any new shim under "Binary incompatibilities absorbed via reflection" (if applicable).
2. **CHANGELOG / current.md**: update target version status.
3. **Commits**: split logically:
 - SSOT (`scripts/supported-kotlin-versions.txt`) + CI matrix -> 1 commit
 - New compat module (delegation impl + Factory + `META-INF/services` + `settings.gradle.kts` + main `build.gradle.kts` `add(embedded.name,...)`) -> 1 commit
 - README / docs -> 1 commit

---

## Checklist

- [ ] Confirm target version, operation, and existing architecture.
- [ ] Add/update compat module or source set (only if needed; use delegation pattern).
- [ ] Add/remove target version in SSOT (`scripts/supported-kotlin-versions.txt`).
- [ ] Confirm CI matrix updates automatically from SSOT (`fail-fast: false`).
- [ ] Check kctfork version selection (may need bump on a new minor).
- [ ] Update Compose map (for KMP/CMP projects).
- [ ] Update README(s) and `docs/support-kotlin-versions.md`.
- [ ] Update Gradle plugin Kotlin version guards (`SUPPORTED_KOTLIN_MIN` / `MAX_TESTED_EXCLUSIVE`).
- [ ] Decide next release bump: add = MINOR, remove = MAJOR (`./release-operations.md`).
- [ ] All versions GREEN (Beta/RC may self-skip unsupported tests).
- [ ] Document the motivating issue (`KT-xxxxx`) in any new reflection shim.
- [ ] Document the `Implementations:` true/false table in KDoc for any new capability flag.

---

## Reference Links

- kctfork releases: https://github.com/ZacSweers/kotlin-compile-testing/releases
- Compose Multiplatform releases: https://github.com/JetBrains/compose-multiplatform/releases
- Kotlin releases: https://github.com/JetBrains/kotlin/releases
- Real-world examples:
 - [ZacSweers/metro](https://github.com/ZacSweers/metro) -- `compiler-compat/` (`CompatContext` + `KotlinToolingVersion` origin)
 - [TBSten/compose-preview-lab](https://github.com/TBSten/compose-preview-lab) -- 8 compat modules + capability flags + reflection shims + dynamic CI matrix
 - [kitakkun/multi-kotlin-support-example](https://github.com/kitakkun/multi-kotlin-support-example) -- source set separation reference

## Detailed References (Within This Skill)

- [`./compat-module-setup.md`](./compat-module-setup.md) -- `CompatContext` SPI / delegation pattern / ShadowJar config / commands to add a compat module
- [`./source-set-separation.md`](./source-set-separation.md) -- source set separation details
- [`./ci-matrix.md`](./ci-matrix.md) -- SSOT-driven dynamic matrix YAML template / per-version test script / classpath isolation
- [`./kotlin-tooling-version.md`](./kotlin-tooling-version.md) -- `KotlinToolingVersion` with `Maturity` comparison logic
- [`./version-gating.md`](./version-gating.md) -- capability flag (`supportsXxx`) design + test `isAtLeast(...)` self-skip
- [`./reflection-shim.md`](./reflection-shim.md) -- reflection shims for small diffs without adding a compat module
- [`./troubleshooting.md`](./troubleshooting.md) -- causes and fixes by failure pattern
