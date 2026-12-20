# Troubleshooting: Causes and Fixes by Failure Pattern

## Contents

- [1. `NoSuchMethodError: org.jetbrains.kotlin.<X>` (runtime)](#1-nosuchmethoderror-orgjetbrainskotlinx-runtime)
- [2. `NoClassDefFoundError: org.jetbrains.kotlin.fir.declarations.FirNamedFunction`](#2-noclassdeffounderror-orgjetbrainskotlinfirdeclarationsfirnamedfunction)
- [3. `IncompatibleClassChangeError`](#3-incompatibleclasschangeerror)
- [4. `Cannot parse 'X' as Java version` (kctfork test startup)](#4-cannot-parse-x-as-java-version-kctfork-test-startup)
- [5. `metadata version is X.Y.0, expected version is A.B.0`](#5-metadata-version-is-xy0-expected-version-is-ab0)
- [6. `Could not initialize class org.jetbrains.kotlin.buildtools.internal.<X>`](#6-could-not-initialize-class-orgjetbrainskotlinbuildtoolsinternalx)
- [7. Test skipped as `UP-TO-DATE` (2nd+ CI matrix entries)](#7-test-skipped-as-up-to-date-2nd-ci-matrix-entries)
- [8. Compat module missing from ShadowJar](#8-compat-module-missing-from-shadowjar)
- [9. `settings.gradle.kts` typesafe accessor missing (`projects.compilerPlugin.compatK240Beta2`)](#9-settingsgradlekts-typesafe-accessor-missing-projectscompilerplugincompatk240beta2)
- [10. Fails on Beta/RC but passes on stable](#10-fails-on-betarc-but-passes-on-stable)
- [11. JS/Wasm test misses `referenceFunctions` entries](#11-jswasm-test-misses-referencefunctions-entries)
- [12. Compose Multiplatform version mismatch](#12-compose-multiplatform-version-mismatch)
- [13. ServiceLoader cannot find `compat-kXX` Factory](#13-serviceloader-cannot-find-compat-kxx-factory)
- [14. `libs.versions.kotlin` becomes a group instead of a version](#14-libsversionskotlin-becomes-a-group-instead-of-a-version)
- [15. `Class '...Registrar' is not abstract and does not implement abstract base class member: val pluginId`](#15-class-registrar-is-not-abstract-and-does-not-implement-abstract-base-class-member-val-pluginid)
- [16. Older Kotlin consumers fail with `metadata version 2.3.0, expected 2.0.0`](#16-older-kotlin-consumers-fail-with-metadata-version-230-expected-200)
- [17. Gradle TestKit E2E fails intermittently with `OutOfMemoryError: Metaspace`](#17-gradle-testkit-e2e-fails-intermittently-with-outofmemoryerror-metaspace)

Checklist of common pitfalls when building and operating multi-Kotlin support. Look up the symptom and jump to the matching section.

---

## 1. `NoSuchMethodError: org.jetbrains.kotlin.<X>` (runtime)

**Symptom**: Crashes on plugin load or the first IR transform on a specific Kotlin version.

**Cause**: The signature of a Kotlin compiler API called directly by the main implementation (compiled against baseline Kotlin) changed in the runtime Kotlin version.

**Fix (in priority order)**:

1. **Add a shim method to `CompatContext`** -- when only the signature differs (e.g., `IrBuilderWithScope` receiver widening):
   ```kotlin
   public interface CompatContext {
       public fun irCall(builder: IrBuilderWithScope, callee: IrSimpleFunctionSymbol): IrCall
   }
   ```
 Each compat module calls `irCall(builder, callee)` against its own baseline so emitted bytecode targets the right JVM signature.

2. **Absorb with a reflection shim** -- if limited to 1 symbol / 1 enum entry / 1 method, add `compat/IrXxxCompat.kt` instead of a new compat module. See `reflection-shim.md`.

3. **Create a new compat module** -- when the drift is too broad for a shim. Use the delegation pattern from `compat-module-setup.md`.

---

## 2. `NoClassDefFoundError: org.jetbrains.kotlin.fir.declarations.FirNamedFunction`

**Symptom**: Fails at plugin startup (during FIR extension class load), disabling the entire plugin.

**Cause**: A field type or method signature directly references a class added in a newer Kotlin version. On older Kotlin, the JVM classloader resolves it eagerly and crashes before execution. A `try-catch` cannot save you (it fails during class verification/loading).

**Fix**: **Skip registration using a capability flag**:
```kotlin
if (compat.supportsFirCheckers()) {
    +::PreviewLabFirCheckersExtension
}
```
See `version-gating.md` for details and KDoc conventions.

---

## 3. `IncompatibleClassChangeError`

**Symptom**: Occurs when invoking a method or accessing a field.

**Cause**: Same symbol name, but return type or field type widened/narrowed (e.g., Kotlin 2.4 widened `IrUtilsKt.getAnnotation` return type from `IrConstructorCall?` to `IrAnnotation?`).

**Fix**: Use a reflection shim or reimplement the helper directly (e.g., walk `annotations.firstOrNull {... }` as in `IrAnnotationCompat`).

---

## 4. `Cannot parse 'X' as Java version` (kctfork test startup)

**Symptom**: Tests using kctfork (`dev.zacsweers.kctfork:core`) crash inside `KotlinCompilation.compile` with a stack trace mentioning Java 26+.

**Cause**: The Java version parser inside the `kotlin-compiler-embeddable` bundled by kctfork cannot parse JDK 26+ version strings. When the Gradle daemon runs on JDK 26, test JVMs inherit it.

**Fix**: Explicitly pin `javaLauncher` on test tasks to a Java 21 toolchain:

```kotlin
tasks.withType<Test> {
    javaLauncher.set(javaToolchains.launcherFor {
        languageVersion.set(JavaLanguageVersion.of(21))
    })
}
```

Note: prefer task-level `javaLauncher` over setting `org.gradle.java.home` globally in `gradle.properties`.

---

## 5. `metadata version is X.Y.0, expected version is A.B.0`

**Symptom**: Fails during `compileTestKotlin` when `-Ptest.kotlin=X.Y.Z` supplies a different Kotlin version on the test classpath than the baseline.

**Cause**: Test sources compile with the baseline KGP, but the test classpath carries the `-Ptest.kotlin` `kotlin-compiler-embeddable`. KGP rejects mismatched metadata versions.

**Fix**: Add skip flags only when `testKotlinVersion != baseline`:

```kotlin
if (testKotlinVersion != compilerPluginBaselineKotlin) {
    tasks.named<KotlinCompile>("compileTestKotlin") {
        compilerOptions {
            freeCompilerArgs.addAll(
                "-Xskip-prerelease-check",
                "-Xskip-metadata-version-check",
            )
        }
    }
}
```

**Do not**: Always enable skip flags (even on matching versions); that disables the safety net catching main-vs-baseline drift.

---

## 6. `Could not initialize class org.jetbrains.kotlin.buildtools.internal.<X>`

**Symptom**: Gradle build fails immediately before running `:compiler-plugin:test` during KGP initialization.

**Cause**: `configurations.all { resolutionStrategy.force(...) }` or a `subprojects {... }` block forced `kotlin-compiler-embeddable`, replacing KGP's own internal dependency.

**Fix**: Restrict `force` resolution to **test classpaths only**:

```kotlin
listOf("testCompileClasspath", "testRuntimeClasspath").forEach { name ->
    configurations.named(name).configure {
        resolutionStrategy {
            force("org.jetbrains.kotlin:kotlin-compiler-embeddable:$testKotlinVersion")
        }
    }
}
```

---

## 7. Test skipped as `UP-TO-DATE` (2nd+ CI matrix entries)

**Symptom**: The first matrix entry executes tests, but subsequent entries print `Task:compiler-plugin:test UP-TO-DATE`. Also reproducible locally when running `2.3.21` then `2.4.0-Beta2`.

**Cause**: Gradle build cache does not treat `-Ptest.kotlin` as a task input.

**Fix**: Always pass **`--rerun-tasks`** in the per-version test script:

```bash
./gradlew :compiler-plugin:test --rerun-tasks -Ptest.kotlin="$VERSION" --continue
```

---

## 8. Compat module missing from ShadowJar

**Symptom**: Using a locally published plugin fails with `error("No CompatContext.Factory implementations found")`.

**Cause a**: Forgot to add the new compat module to the `embedded` configuration:
```kotlin
dependencies {
    add(embedded.name, projects.compilerPlugin.compatK2320)
}
```

**Cause b**: Forgot `mergeServiceFiles` inside `shadowJar {... }`, so only one module's `META-INF/services/...$Factory` survives.

**Verify**:

```bash
./gradlew :compiler-plugin:shadowJar
unzip -p compiler-plugin/build/libs/*-all.jar \
  META-INF/services/me.tbsten.compose.preview.lab.compiler.compat.CompatContext\$Factory
```

All compat module Factory FQNs should appear, one per line.

---

## 9. `settings.gradle.kts` typesafe accessor missing (`projects.compilerPlugin.compatK240Beta2`)

**Symptom**: `projects.compilerPlugin.compatK240Beta2` is unresolved in the build script.

**Cause**: Missing `include(":compiler-plugin:compat-k240_beta2")` or missing `enableFeaturePreview("TYPESAFE_PROJECT_ACCESSORS")` in `settings.gradle.kts`.

**Fix**:
```kotlin
// settings.gradle.kts
enableFeaturePreview("TYPESAFE_PROJECT_ACCESSORS")

include(":compiler-plugin:compat-k240_beta2")
```

Camel-case rule: both hyphens and underscores become word boundaries (`compat-k240_beta2` -> `compatK240Beta2`).

---

## 10. Fails on Beta/RC but passes on stable

**Symptom**: Only `2.4.0-Beta2` fails; `2.3.21` (stable) passes.

**Triage**:

1. Check if `KotlinToolingVersion` maturity comparison mis-selected the factory -- log `compat.javaClass.simpleName`.
2. Check for Beta API breakage -- add or update a compat shim or module.
3. Check if kctfork lacks Beta support -- switch to a newer kctfork (e.g., `0.13.0-alpha01`) in the `when` block.

---

## 11. JS/Wasm test misses `referenceFunctions` entries

**Symptom**: Works on JVM, but JS/Wasm tests return an empty list.

**Cause**: KT-82395 (KLIB incremental compilation bug). Up through 2.3.20, stale KLIB caches can cause `referenceFunctions` to return wrong entries.

**Fix**: Gate with `supportsKlibCrossModuleHint` so only 2.3.21+ / 2.4.0-Beta2+ compat modules return `true`. See `version-gating.md`.

---

## 12. Compose Multiplatform version mismatch

**Symptom**: Nightly fails on a combination like Kotlin `2.4.0-Beta2` x Compose `1.11.0-alpha04`.

**Fix**: Check "Supports Kotlin X.Y" in JetBrains/compose-multiplatform release notes. Because Compose alphas lag new Kotlin releases, consider testing Kotlin Beta alongside stable Compose temporarily if compatible.

---

## 13. ServiceLoader cannot find `compat-kXX` Factory

**Symptom**: Works locally, but fails with NCDFE or service load error inside the JetBrains IDE plugin.

**Cause**: The IDE placed individual `compat-kXX-X.X.X-dev.jar` files on the classpath instead of the ShadowJar, bypassing `META-INF/services` merging.

**Fix**: Always reference the ShadowJar as the single `SubpluginArtifact` from the Gradle plugin (`SubpluginArtifact("me.tbsten.compose-preview-lab", "compiler-plugin", version)`), and do not publish compat modules separately.

---

## 14. `libs.versions.kotlin` becomes a group instead of a version

**Symptom**: `libs.versions.kotlin.get` fails to compile, breaking baseline version lookup.

**Cause**: When a version catalog defines both `kotlin = "..."` and `kotlin-compiler-k21 = "..."`, Gradle exposes `kotlin` as a group accessor, hiding the plain version accessor.

**Fix**: Give compat module pins a separate prefix (e.g., `compat-embeddable-k21 = "2.1.21"`), or call `libs.versions.kotlin.asProvider.get`.

---

## 15. `Class '...Registrar' is not abstract and does not implement abstract base class member: val pluginId`

**Cause**: Kotlin 2.3.0 added `CompilerPluginRegistrar.pluginId` as an abstract member (absent in 2.2.x and earlier).

**Fix**: Add `override val pluginId = "<plugin-id>"` in modules compiling against 2.3.0+. Do not add it in compat modules targeting < 2.3 (easiest is keeping the registrar in the baseline module).

---

## 16. Older Kotlin consumers fail with `metadata version 2.3.0, expected 2.0.0`

**Symptom**: Plugin dispatch works, but consumers on Kotlin 2.0/2.1 cannot read runtime or Gradle plugin classes.

**Cause**: The runtime or Gradle plugin was compiled with the newer Kotlin metadata version, or published metadata declares `kotlin-stdlib:<build-version>`, bumping consumers' stdlib.

**Fix**: Pin `apiVersion` / `languageVersion` to the oldest supported Kotlin version, declare stdlib as `compileOnly` with `kotlin.stdlib.default.dependency=false`, and strip stdlib from `.module`/POM for Android targets if needed.

---

## 17. Gradle TestKit E2E fails intermittently with `OutOfMemoryError: Metaspace`

**Cause**: Without a `gradle.properties` in the fixture, the child Gradle daemon spawned by TestKit runs with default 384 MiB metaspace, which overflows when loading the Kotlin compiler + plugin (+ KSP).

**Fix**: Add `org.gradle.jvmargs=-Xmx1g -XX:MaxMetaspaceSize=768m` and appropriate `kotlin.daemon.jvmargs` to the test fixture's `gradle.properties` (keep sized reasonably since it runs alongside the parent build).
