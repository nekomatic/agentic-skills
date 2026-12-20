# CI Matrix and kctfork Version Map Details

## Contents

- [Design Policy: SSOT-Driven + Dynamic Matrix](#design-policy-ssot-driven--dynamic-matrix)
- [SSOT (`scripts/supported-kotlin-versions.txt`)](#ssot-scriptssupported-kotlin-versionstxt)
- [GitHub Actions Workflow](#github-actions-workflow)
- [Per-Version Test Script (`scripts/compiler-plugin-test.sh`)](#per-version-test-script-scriptscompiler-plugin-testsh)
- [Gradle Side (`compiler-plugin/build.gradle.kts`)](#gradle-side-compiler-pluginbuildgradlekts)
- [JS KLIB Cross-Module Test Pitfall](#js-klib-cross-module-test-pitfall)
- [kctfork Version Selection Details](#kctfork-version-selection-details)
- [Nightly Checking (Proactive Beta/RC Layer)](#nightly-checking-proactive-betarc-layer)

## Design Policy: SSOT-Driven + Dynamic Matrix

Expand the CI matrix dynamically with `fromJSON` from a **line-based text file** (the SSOT). This provides:

- Adding a new Kotlin version is a single-line edit in the SSOT, automatically propagated to all CI jobs.
- `compiler-plugin-test.sh` reads the exact same SSOT locally, avoiding "fails in CI, cannot reproduce locally".
- The support matrix table in README / docs stays easy to synchronize with the SSOT.

Real-world example: the `resolve-supported-kotlin-versions` + `compiler-plugin-test` job pair in [TBSten/compose-preview-lab/.github/workflows/pull-request.yml](https://github.com/TBSten/compose-preview-lab/blob/main/.github/workflows/pull-request.yml).

---

## SSOT (`scripts/supported-kotlin-versions.txt`)

**Actual template file: `assets/scripts/supported-kotlin-versions.txt`**

If missing in the target project, copy it to `<project-root>/scripts/supported-kotlin-versions.txt` and edit it to match the actually supported versions and support-range comments.

Format rules: one version per line. Blank lines and lines starting with `#` are treated as comments. CI filters them out with `grep -vE '^[[:space:]]*(#|$)'`. Document the rationale for the minimum supported version (which API boundary drives it) and the version-addition steps in the header comment.

---

## GitHub Actions Workflow

**Actual template file (generic part): `assets/workflows/compiler-plugin-test.yml`**

If the target project lacks a compiler-plugin test workflow, copy this file to `<project-root>/.github/workflows/compiler-plugin-test.yml` (or merge its two jobs into an existing `pull-request.yml`). It contains:

1. **`resolve-supported-kotlin-versions`** -- converts the SSOT to a JSON array via `grep -vE '^[[:space:]]*(#|$)' | jq -R. | jq -sc.` and exports it as a job output.
2. **`compiler-plugin-test`** -- expands the dynamic matrix with `fromJSON` and runs `./scripts/compiler-plugin-test.sh "${{ matrix.kotlin }}"` for each version. `fail-fast: false` is mandatory (so stable results remain visible even if an RC/Beta fails).

Lint, binary compatibility (`apiCheck`), and baseline-Kotlin unit tests (JVM/JS/Wasm/Android/iOS target matrix) are project-specific and omitted from this template. See [TBSten/compose-preview-lab/.github/workflows/pull-request.yml](https://github.com/TBSten/compose-preview-lab/blob/main/.github/workflows/pull-request.yml) for a full example.

---

## Per-Version Test Script (`scripts/compiler-plugin-test.sh`)

**Actual file: `assets/scripts/compiler-plugin-test.sh`**

If missing in the target project, copy it to `<project-root>/scripts/compiler-plugin-test.sh` and run `chmod +x`.

- `./scripts/compiler-plugin-test.sh <kotlin-version>` -- tests a single version. Overrides the `kotlin-compiler-embeddable` used by kctfork via `-Ptest.kotlin` (applied through `resolutionStrategy.force` in `compiler-plugin/build.gradle.kts`, shown below).
- `./scripts/compiler-plugin-test.sh --all` -- runs all SSOT versions sequentially and prints a list of failed versions at the end (for local CI-equivalent verification).

`--rerun-tasks` is mandatory (always passed inside the script). Gradle build cache does not treat `-Ptest.kotlin` as a task input, so without it running the same test task against another Kotlin version gets skipped as `UP-TO-DATE`.

---

## Gradle Side (`compiler-plugin/build.gradle.kts`)

### Read `-Ptest.kotlin` and Override Only the Test Classpath

Keep the `main` implementation compiled against the baseline Kotlin (do not shift the main classpath). Override only the test classpath via `resolutionStrategy.force`.

```kotlin
val compilerPluginBaselineKotlin: String = libs.versions.kotlin.get()
val testKotlinVersion: String = (findProperty("test.kotlin") as String?) ?: compilerPluginBaselineKotlin

// kctfork version selection -- boundary checks are enough instead of a huge map
val kctforkVersion: String = when {
    testKotlinVersion.startsWith("2.1") -> "0.10.0"           // K2JVMCompilerArguments.jvmDefaultStable absent before 2.2.0
    testKotlinVersion.startsWith("2.4") -> "0.13.0-alpha01"   // Follows 2.4 API changes
    else -> libs.versions.kctfork.get()
}

dependencies {
    compileOnly("org.jetbrains.kotlin:kotlin-compiler-embeddable:$compilerPluginBaselineKotlin")

    testImplementation("dev.zacsweers.kctfork:core:$kctforkVersion")
    testImplementation("org.jetbrains.kotlin:kotlin-compiler-embeddable:$testKotlinVersion")
}

// Allow test classpath compiled against a different Kotlin than baseline
if (testKotlinVersion != compilerPluginBaselineKotlin) {
    tasks.named<org.jetbrains.kotlin.gradle.tasks.KotlinCompile>("compileTestKotlin") {
        compilerOptions {
            freeCompilerArgs.addAll(
                "-Xskip-prerelease-check",
                "-Xskip-metadata-version-check",
            )
        }
    }
}

// Restrict force resolution to test classpaths (affecting main breaks KGP init)
listOf("testCompileClasspath", "testRuntimeClasspath").forEach { name ->
    configurations.named(name).configure {
        resolutionStrategy {
            force("org.jetbrains.kotlin:kotlin-compiler-embeddable:$testKotlinVersion")
        }
    }
}

tasks.withType<Test> {
    useJUnitPlatform()
    systemProperty("test.kotlin.version", testKotlinVersion)

    // The kotlin-compiler-embeddable bundled by kctfork cannot parse Java 26
    // version strings. Always pin the test JVM to a Java 21 toolchain.
    javaLauncher.set(javaToolchains.launcherFor {
        languageVersion.set(JavaLanguageVersion.of(21))
    })
}
```

### Common Mistakes

| Mistake | Consequence |
|---|---|
| `configurations.all { resolutionStrategy.force(...) }` | Overrides KGP's own dependencies -> `Could not initialize class...buildtools...` |
| Always adding skip flags to `compileTestKotlin` | Masks main-vs-test drift and disables the safety net |
| Forgetting `--rerun-tasks` | 2nd and later versions skip as `UP-TO-DATE` without actually running |
| Setting only `java-version: 21` in `setup-java` | Gradle daemon uses 21, but the test task JVM may differ; pin with `javaLauncher` |

---

## JS KLIB Cross-Module Test Pitfall

JS/Wasm KLIB resolution follows KMP variant resolution. Pulling `org.jetbrains.kotlin:kotlin-stdlib-js` from a JVM project can resolve an unexpected variant, so define a dedicated configuration with the `@klib` qualifier:

```kotlin
val kotlinStdlibJsKlib by configurations.creating {
    isCanBeConsumed = false
    isCanBeResolved = true
}
dependencies {
    add(kotlinStdlibJsKlib.name, "org.jetbrains.kotlin:kotlin-stdlib-js:$testKotlinVersion@klib")
}

// Pass to tests via a configuration-cache-safe ArgumentProvider
abstract class StdlibJsKlibArgumentProvider : CommandLineArgumentProvider {
    @get:org.gradle.api.tasks.Classpath
    abstract val klibFiles: ConfigurableFileCollection

    override fun asArguments(): List<String> =
        listOf("-Dtest.kotlin.stdlib.js.klib=${klibFiles.singleFile.absolutePath}")
}

tasks.withType<Test> {
    jvmArgumentProviders.add(
        objects.newInstance(StdlibJsKlibArgumentProvider::class).apply {
            klibFiles.from(kotlinStdlibJsKlib)
        },
    )
}
```

In the test base class that builds kctfork's JS compilation, append `System.getProperty("test.kotlin.stdlib.js.klib")` to `args.libraries`.

---

## kctfork Version Selection Details

Mapping when unit tests use kctfork (`ZacSweers/kotlin-compile-testing`). The table stays small because kctfork roughly ships one release per Kotlin minor.

| Kotlin | kctfork | Notes |
|---|---|---|
| 2.1.x | 0.10.0 | `K2JVMCompilerArguments.jvmDefaultStable` was added in 2.2.0; use 0.10.x on 2.1 |
| 2.2.x | `libs.versions.kctfork` (current stable) | The version catalog value is usually sufficient |
| 2.3.x | `libs.versions.kctfork` (current stable) | Same as above |
| 2.4.x (Beta) | 0.13.0-alpha01 | Tracks Kotlin 2.4 compiler API changes |

When adding a new minor, check the matching release on the ZacSweers/kotlin-compile-testing Releases page:
https://github.com/ZacSweers/kotlin-compile-testing/releases

RC/Beta usually works with the latest stable kctfork; if startup fails, try the previous or next kctfork release.

---

## Nightly Checking (Proactive Beta/RC Layer)

Separate from PR-level `pull-request.yml`, run a nightly workflow to:

- Exercise Beta/RC x latest alpha Compose x new Gradle combinations with Property-Based Tests (PBT).
- Optionally run exploratory verification with an AI coding agent under a 60-minute budget.

See a real project's `.github/workflows/nightly-checking.yml` for details. Add this layer shortly after a new Kotlin release as a pre-CI-matrix check.

```yaml
name: Nightly Checking
on:
  schedule:
    - cron: '0 20 * * *'   # 05:00 JST
  workflow_dispatch:

jobs:
  pbt:
    strategy:
      fail-fast: false
      matrix:
        include:
          - kotlin_version: ''
            compose_version: ''
            name: 'default'
          - kotlin_version: '2.3.21'
            compose_version: '1.11.0-alpha04'
            name: 'Kotlin 2.3.21'
          - kotlin_version: '2.4.0-Beta2'
            compose_version: '1.11.0-alpha04'
            gradle_version: '9.4.1'
            name: 'Kotlin 2.4.0-Beta2'
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4
      - uses: actions/setup-java@v4
        with: { java-version: '17', distribution: 'temurin' }
      - uses: gradle/actions/setup-gradle@v5
      - name: Switch Kotlin / Compose version
        if: matrix.kotlin_version
        run: |
          sed -i "s/^kotlin = .*/kotlin = \"${{ matrix.kotlin_version }}\"/" gradle/libs.versions.toml
          sed -i "s/^compose = .*/compose = \"${{ matrix.compose_version }}\"/" gradle/libs.versions.toml
      - name: Upgrade Gradle wrapper
        if: matrix.gradle_version
        run: |
          sed -i "s|gradle-.*-bin.zip|gradle-${{ matrix.gradle_version }}-bin.zip|" gradle/wrapper/gradle-wrapper.properties
      - name: Run PBT
        run: ./gradlew jvmTest -Dkotest.tags="PBT" --warning-mode all
```

Design `gradle/libs.versions.toml` so that rewriting the Kotlin and Compose lines with `sed -i` cleanly switches versions.
