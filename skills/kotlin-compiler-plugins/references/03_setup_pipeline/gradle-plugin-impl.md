# Gradle Plugin Implementation

Design guide for wrapping a compiler plugin as a Gradle plugin using `KotlinCompilerPluginSupportPlugin`.
**The actual files under `example/` are the single source of truth (SSoT)** (copied and renamed by `scaffold.sh`):

| File | Role |
|---|---|
| `example/gradle-plugin/src/main/kotlin/.../gradle/ExampleGradlePlugin.kt` | Main plugin implementation |
| `example/gradle-plugin/src/main/kotlin/.../gradle/ExampleExtension.kt` | DSL (`examplePlugin { }`) |
| `example/gradle-plugin/src/main/kotlin/.../gradle/ExampleKotlinVersionGuard.kt` | Consumer Kotlin version guard and comparison logic |
| `example/gradle-plugin/build.gradle.kts` | `BuildConfig` generation, metadata floor, plugin registration |
| `example/gradle-plugin/src/test/.../ExampleGradlePluginTest.kt` | `ProjectBuilder` sanity test |

## Implementation Components

| Override | Role |
|---|---|
| `apply(target)` | Register DSL (defaults via `convention`) -> check Kotlin plugin presence in `afterEvaluate` -> Kotlin version guard -> auto-add runtime dependency |
| `isApplicable(compilation)` | Select which compilations receive the plugin (usually `true`) |
| `getCompilerPluginId` | Must match `CommandLineProcessor.pluginId` (`BuildConfig.COMPILER_PLUGIN_ID`) |
| `getPluginArtifact` | Maven coordinates of the compiler plugin (`BuildConfig.GROUP_ID` / `VERSION`) |
| `applyToCompilation(compilation)` | Convert DSL values to `SubpluginOption` (`extension.enabled.map {... }`) |

## Key Design Points

### Embed Coordinates, IDs, and Versions via BuildConfig

The `generateBuildConfig` task in `gradle-plugin/build.gradle.kts` generates `BuildConfig.kt` from `gradle.properties` (`GROUP` / `VERSION_NAME` / `COMPILER_PLUGIN_ID` / `SUPPORTED_KOTLIN_*`). Registering it with `kotlin.srcDir(taskProvider)` automatically wires dependencies for `compileKotlin`, `sourcesJar`, and related tasks (avoid manually listing task names in `dependsOn`). If you prefer an external plugin, `com.github.gmazzo.buildconfig` is also a valid option.

### DSL Uses `Property` + `convention`

Create an abstract class with `abstract val enabled: Property<Boolean>` via `extensions.create` and set defaults with `convention(true)`. Consumers only specify values they want to override, and `applyToCompilation` converts them lazily to `SubpluginOption` via `Provider.map`. **Every key passed here must be declared as a `CliOption` on the compiler plugin side** (`plugin-registration.md`).

### Fail-Fast Guards

- Warn if evaluation finishes with no Kotlin plugin (jvm / multiplatform / android) applied. This prevents silent no-ops where `applyToCompilation` is never called (a common mistake is applying only to the root project instead of subprojects)
- Warn with manual instructions if the target configuration (`implementation` / `commonMainImplementation`) is missing
- If plugin application order matters, detect it with `pluginManager.hasPlugin(...)` and throw a `GradleException` (for example, `compose-preview-lab` fails if applied after the Compose compiler plugin on Kotlin < 2.3)

### Consumer Kotlin Version Guard

Compare `getKotlinPluginVersion` against `SUPPORTED_KOTLIN_MIN` and `SUPPORTED_KOTLIN_MAX_TESTED_EXCLUSIVE`:

| Consumer Kotlin | Behavior | Reason |
|---|---|---|
| `< MIN` | `GradleException` | Compiler APIs diverge too much; clearer than an internal `NoSuchMethodError` |
| `>= MAX_TESTED_EXCLUSIVE` | Warn only | Untested, but may still work; do not block consumer Kotlin upgrades |
| Unparseable | Warn and skip | Never break a build because of the guard itself |

Pre-releases sort below the same base stable version (`2.4.0-RC < 2.4.0`), so setting MAX to `2.4.0` treats `2.4.0-RC` as tested. `scaffold.sh` sets `MIN = <major>.<minor>.0` and `MAX = next minor` from `--kotlin-version`. When adding multi-Kotlin version support (compat modules), lower `MIN` to the oldest supported version and raise `MAX` each time a new version is added to CI.

### Auto-Adding the Runtime Dependency

In `afterEvaluate`, automatically add `GROUP:runtime:VERSION` so users only need `plugins { id("<plugin-id>") }`. Use `commonMainImplementation` for KMP and `implementation` otherwise. Allow disabling via `addRuntimeDependency = false` in the DSL.

### Metadata Floor and Bytecode Target

- Because the Gradle plugin is loaded inside the consumer's Gradle runtime (which bundles an older Kotlin), pin `apiVersion` and `languageVersion` to `KOTLIN_2_1` (Kotlin can read metadata up to one version ahead). `2.0` produces a deprecation warning in Kotlin 2.3
- To support consumers running on a JDK 17 daemon, `buildsrc.convention.kotlin-jvm` configures a JDK 21 toolchain with `jvmTarget = 17`

### Registration in `build.gradle.kts`

Use `gradlePlugin { plugins { create(...) { id = providers.gradleProperty("COMPILER_PLUGIN_ID").get } } }`. `java-gradle-plugin` generates `META-INF/gradle-plugins/<plugin-id>.properties`, and combining it with vanniktech publishes the plugin marker artifact as well (`publish-convention.md`).

`gradle-plugin` does NOT depend on `compiler-plugin` or `runtime` (they are resolved on the consumer side via `SubpluginArtifact` and auto-added runtime dependencies). Adding them as direct dependencies would pollute the consumer's buildscript classpath.
