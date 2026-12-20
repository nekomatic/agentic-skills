# Multi-Kotlin Version Support: Initial Setup

Support multiple Kotlin versions from a single Kotlin Compiler Plugin JAR.
Handle ongoing version additions and removals as a separate maintenance workflow after initial setup.

## Contents

- [Strategy Selection](#strategy-selection)
- [Architecture A: Source Set Separation](#architecture-a-source-set-separation)
- [Architecture B: Compat Module Layer (Metro Style)](#architecture-b-compat-module-layer-metro-style)
- [Initial CI Matrix Configuration](#initial-ci-matrix-configuration)
- [Consumer Kotlin Compatibility Floor](#consumer-kotlin-compatibility-floor)
- [Toggling Apple Targets](#toggling-apple-targets)
- [Binary Compatibility Validation (BCV)](#binary-compatibility-validation-bcv)
- [Implementation Checklist (Initial Setup)](#implementation-checklist-initial-setup)

---

## Strategy Selection

### Tandem Release vs Independent Release

| Strategy | Implementation Cost | Consumer Effort | Examples |
|---|---|---|---|
| **Tandem** (plugin version = Kotlin version) | Low | Must upgrade plugin on every Kotlin upgrade | `kotlinx.serialization`, Jetpack Compose |
| **Independent** (one JAR for multiple versions) | High | Plugin version decoupled from Kotlin version | Metro, `kitakkun/Kondition` |

If you choose an independent release, pick one of the two architectures below.

---

## Architecture A: Source Set Separation

**Best for**: Supporting both K1 (PSI/`ComponentRegistrar`) and K2 (FIR/`CompilerPluginRegistrar`).

```
compiler-plugin/
\-- src/
    |-- main/kotlin/          # shared (e.g., IR transformations)
    |-- v2_0_0/kotlin/        # K2 (FIR + CompilerPluginRegistrar)
    \-- pre_2_0_0/kotlin/     # K1 (PSI + ComponentRegistrar)
```

1. Define a `VersionSpecificAPI` interface under `src/main/kotlin/`
2. Place the K2 implementation in `src/v2_0_0/kotlin/` and the K1 implementation in `src/pre_2_0_0/kotlin/`
3. In `build.gradle.kts`, read the `KOTLIN_VERSION` environment variable or version catalog value and add the matching source directory via `sourceSets["main"].kotlin.srcDir(...)`
4. Set `supportsK2 = true` on the K2 `CompilerPluginRegistrar`

---

## Architecture B: Compat Module Layer (Metro Style)

**Best for**: Targeting K2+ and absorbing IR API differences across Kotlin minor/patch versions.

```
compiler-plugin/
|-- compat/             # Interface + ServiceLoader loader (apiVersion = 2.0)
|-- compat-k2000/       # IR implementation for Kotlin 2.0.0-2.0.1x
|-- compat-k2020/       # IR implementation for Kotlin 2.0.20-2.1.x
|-- compat-k23/         # IR implementation for Kotlin 2.2.0+
\-- build.gradle.kts    # Shadow JAR bundling all compat modules (mergeServiceFiles)
```

### Creating the `compat/` Interface Module

```kotlin
// Compile with apiVersion = "2.0"
interface IrInjector {
    fun transform(moduleFragment: IrModuleFragment, pluginContext: IrPluginContext)

    interface Factory {
        val minVersion: String
        fun create(): IrInjector
    }
}
```

`ServiceLoader` dispatch logic: select the factory with the highest `minVersion <= current Kotlin version`. Automatically skip any `Factory` that throws `NoClassDefFoundError` during loading (so incompatible implementations are safely ignored).

### Shadow JAR Configuration

```kotlin
val bundled: Configuration by configurations.creating { isTransitive = false }
dependencies {
    bundled(project(":compiler-plugin:compat-k2000"))
    bundled(project(":compiler-plugin:compat-k23"))
}
tasks.shadowJar {
    configurations = listOf(bundled)
    mergeServiceFiles()   // merge META-INF/services entries
    archiveClassifier.set("")
}
```

---

## Initial CI Matrix Configuration

```yaml
jobs:
  test:
    strategy:
      fail-fast: false
      matrix:
        kotlin: ["2.0.0", "2.1.21", "2.2.20", "2.3.20"]
    steps:
      - run: ./gradlew :compiler-plugin:test -Ptest.kotlin=${{ matrix.kotlin }}
```

Keep the kctfork version mapping and CI YAML aligned with every supported Kotlin version in the matrix.

---

## Consumer Kotlin Compatibility Floor

In an independent release, consumers on an older Kotlin (e.g., 2.0.x) must be able to read the `runtime` and `gradle-plugin` modules built with a newer Kotlin (e.g., 2.3.20). Because Kotlin only reads metadata up to one version ahead, align all of the following (required for 2.0-2.4 support in `debuggable-compiler-plugin`):

| Target | Setting | What Breaks Without It |
|---|---|---|
| `runtime` (KMP) / `gradle-plugin` | `compilerOptions { apiVersion = KOTLIN_2_0; languageVersion = KOTLIN_2_0 }` (oldest supported version) | Consumer compiler rejects metadata (`metadata version 2.3.0, expected 2.0.0`) |
| `gradle.properties` | `kotlin.stdlib.default.dependency=false` | KGP automatically adds `kotlin-stdlib:<build-version>` as a dependency |
| `runtime` commonMain / `gradle-plugin` | `compileOnly(libs.kotlin.stdlib)` (explicit version) | Published metadata forces consumers onto a newer stdlib their older compiler cannot read |
| `runtime` (with Android target) | Strip `kotlin-stdlib` in `doLast` of `GenerateModuleMetadata` / `GenerateMavenPom` | `androidMain` requires `implementation(stdlib)`, which leaks the stdlib requirement |
| Other transitive deps (e.g., `compose.runtime`) | Likewise declare `compileOnly` to defer to the consumer's version | Forces consumer Compose or other libraries to upgrade |

Native and Wasm compiler plugin classpaths resolve on a different variant than JVM. If compat modules are exposed as transitive dependencies, also return the same coordinates from `getPluginArtifactForNative` (otherwise native builds fail with `ClassNotFoundException:...compat...`).

## Toggling Apple Targets

On environments without Xcode (CommandLineTools only), iOS/macOS link and test tasks fail on `xcrun`. You can declare Apple targets in `runtime` and KMP integration tests only when `-PenableAppleTargets=true`, and pass `-PenableAppleTargets=true` on `macos-latest` during release to publish all targets (as done in `capture-compiler-plugin`).

## Binary Compatibility Validation (BCV)

Protect the public API of the runtime library with Binary Compatibility Validator (BCV). Enable `klib` validation for KMP runtimes so native, JS, and Wasm ABIs are also covered:

```kotlin
// root build.gradle.kts
plugins {
    id("org.jetbrains.kotlinx.binary-compatibility-validator") version "<bcv>"
}
apiValidation {
    @OptIn(kotlinx.validation.ExperimentalBCVApi::class)
    klib { enabled = true }
}
```

Run `./gradlew apiDump` to generate and commit the API snapshot, then let CI run `apiCheck` to catch accidental breaking changes. (BCV is omitted from the scaffold because `check` fails until the initial `apiDump` is committed.)

---

## Implementation Checklist (Initial Setup)

- [ ] Decide between tandem and independent release
- [ ] Decide between Architecture A and B (if independent)
- [ ] Create `compat/` interface module (for Architecture B)
- [ ] Create per-version implementation modules (B) or source set configuration (A)
- [ ] Configure Shadow JAR (for Architecture B)
- [ ] Configure CI matrix
- [ ] Configure kctfork version map
- [ ] Configure BCV (if a runtime module exists)
- [ ] Verify tests pass across all target Kotlin versions

Handle ongoing version additions and removals as a follow-up maintenance task after initial setup.
