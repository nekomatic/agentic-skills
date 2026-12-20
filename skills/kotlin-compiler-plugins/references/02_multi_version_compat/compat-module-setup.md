# Compat Module Layer: Setup and Adding New Modules

## Contents

- [Architecture Overview](#architecture-overview)
- [Interface Module (`compat/`)](#interface-module-compat)
- [Per-Version Implementation Modules (Delegation Pattern)](#per-version-implementation-modules-delegation-pattern)
- [Shadow JAR Configuration](#shadow-jar-configuration)
- [ServiceLoader Dispatch Example](#serviceloader-dispatch-example)
- [Command Example for Adding a New Compat Module](#command-example-for-adding-a-new-compat-module)
- [Absorbing Small Accessor Diffs with Reflection](#absorbing-small-accessor-diffs-with-reflection)

## Architecture Overview

```
compiler-plugin/
+-- compat/                       # Shared SPI (interfaces common to all compat modules)
|   +-- src/main/kotlin/.../compat/
|       +-- CompatContext.kt           # SPI interface (includes nested Factory)
|       +-- CompatContextLoader.kt     # ServiceLoader dispatch
|       +-- KotlinToolingVersion.kt    # Maturity-aware version comparison (references/kotlin-tooling-version.md)
|       +-- IrDeclarationOriginCompat.kt # Reflection shim example (references/reflection-shim.md)
|       +-- IrAnnotationCompat.kt      # Reflection shim example
+-- compat-k210/                  # Kotlin 2.1.20+
+-- compat-k222/                  # Kotlin 2.2.x      (CompatContext by k210.CompatContextImpl())
+-- compat-k2220/                 # Kotlin 2.2.20+    (CompatContext by k222.CompatContextImpl())
+-- compat-k230/                  # Kotlin 2.3.0+     (CompatContext by k2220.CompatContextImpl())
+-- compat-k2320/                 # Kotlin 2.3.20+    (enables capability flags)
+-- compat-k2321/                 # Kotlin 2.3.21+    (enables KLIB cross-module hint)
+-- compat-k240_beta2/            # Kotlin 2.4.0-Beta2+ (absorbs IrAnnotationImpl diff)
+-- build.gradle.kts              # Shadow JAR bundles all compat modules & merges ServiceLoader metadata
```

Each compat module pins its own `compileOnly("org.jetbrains.kotlin:kotlin-compiler-embeddable:X.Y.Z")`. ShadowJar bundles the main implementation plus every compat module into a single JAR, and `ServiceLoader` selects the matching `Factory` for the runtime Kotlin compiler version.

## Interface Module (`compat/`)

### CompatContext.kt

```kotlin
package me.tbsten.compose.preview.lab.compiler.compat

import org.jetbrains.kotlin.ir.builders.IrBuilderWithScope
import org.jetbrains.kotlin.ir.declarations.IrModuleFragment
import org.jetbrains.kotlin.ir.declarations.IrSimpleFunction
import org.jetbrains.kotlin.ir.expressions.IrCall
import org.jetbrains.kotlin.ir.symbols.IrConstructorSymbol
import org.jetbrains.kotlin.ir.symbols.IrSimpleFunctionSymbol
import org.jetbrains.kotlin.ir.types.IrType

/**
 * SPI that absorbs version-specific differences in the Kotlin compiler API.
 *
 * Implementations are registered as a [Factory] in
 * `META-INF/services/.../CompatContext$Factory` and [CompatContextLoader] picks
 * the best one at runtime based on the current Kotlin compiler version.
 *
 * When a new Kotlin version introduces API drift, add an abstract method here
 * and implement it in each compat module ([Factory.minVersion]).
 */
public interface CompatContext {
    // ----------------------------- API shim methods -----------------------------
    // Absorb cases where only the call signature differs between versions.
    // Because each compat module compiles against its own baseline Kotlin,
    // the emitted bytecode references the matching JVM signature.

    public fun irCall(builder: IrBuilderWithScope, callee: IrSimpleFunctionSymbol): IrCall

    public fun addConstructorCallAnnotation(
        function: IrSimpleFunction,
        type: IrType,
        constructorSymbol: IrConstructorSymbol,
    )

    public fun transformModuleFragment(moduleFragment: IrModuleFragment, transformer: Any)

    // ----------------------------- Capability flags -----------------------------
    // Expose booleans indicating whether a specific API class exists or is stable.
    // Main implementation reads these flags to skip registering extensions so the
    // plugin can still start on older Kotlin versions.
    // See references/version-gating.md.

    /**
     * Returns whether `FirDeclarationGenerationExtension.getTopLevelClassIds` API
     * is stable (Kotlin 2.3.20+).
     *
     * Implementations:
     * - `compat-k210` / `compat-k222` / `compat-k2220` / `compat-k230` -> `false`
     * - `compat-k2320` / `compat-k2321` / `compat-k240_beta2` -> `true`
     */
    public fun supportsFirHintGeneration(): Boolean

    /**
     * Returns whether `FirNamedFunction` exists (Kotlin 2.3.20+) so the FIR
     * Checker extension can be loaded without `NoClassDefFoundError`.
     *
     * Implementations: same threshold as [supportsFirHintGeneration].
     */
    public fun supportsFirCheckers(): Boolean

    /**
     * Returns whether `referenceFunctions`-based cross-module hint discovery is
     * safe on KLIB targets (JS/Wasm/iOS/native). Requires Kotlin 2.3.21+ (KT-82395 fix).
     *
     * Implementations:
     * - pre-2.3.21 -> `false`
     * - `compat-k2321` / `compat-k240_beta2` -> `true`
     */
    public fun supportsKlibCrossModuleHint(): Boolean

    // ----------------------------- Factory + load -------------------------------

    public interface Factory {
        /** Minimum Kotlin version this implementation supports (e.g. "2.3.0", "2.4.0-Beta2"). */
        public val minVersion: String
        public fun create(): CompatContext
    }

    public companion object {
        public fun load(knownVersion: KotlinToolingVersion? = null): CompatContext =
            CompatContextLoader.load(knownVersion)
    }
}
```

### CompatContextLoader.kt

Loads all `Factory` implementations via `ServiceLoader` and selects the one with the highest `minVersion <= currentCompilerVersion`. Reads the current Kotlin version from `META-INF/compiler.version` (bundled inside `kotlin-compiler-embeddable`).

```kotlin
package me.tbsten.compose.preview.lab.compiler.compat

import java.util.ServiceLoader

internal object CompatContextLoader {
    fun load(knownVersion: KotlinToolingVersion? = null): CompatContext {
        val factories = ServiceLoader
            .load(CompatContext.Factory::class.java, CompatContext.Factory::class.java.classLoader)
            .toList()

        if (factories.isEmpty()) {
            error(
                "No CompatContext.Factory implementations found. " +
                    "The :compiler-plugin:compat-k* modules may not be bundled into the published plugin jar.",
            )
        }

        val currentVersion = knownVersion
            ?: detectCurrentKotlinVersion()
            ?: error("Could not detect Kotlin compiler version (META-INF/compiler.version missing). " +
                "Available: ${factories.map { it.minVersion }}")

        val compatible = factories.filter { factory ->
            runCatching { currentVersion >= KotlinToolingVersion(factory.minVersion) }
                .getOrDefault(false)
        }

        val best = compatible.maxByOrNull { KotlinToolingVersion(it.minVersion) }
            ?: error("No compatible CompatContext.Factory for Kotlin $currentVersion. " +
                "Available: ${factories.map { it.minVersion }}")

        return best.create()
    }

    private fun detectCurrentKotlinVersion(): KotlinToolingVersion? {
        val loader = CompatContextLoader::class.java.classLoader ?: return null
        val text = loader.getResourceAsStream("META-INF/compiler.version")
            ?.use { it.bufferedReader().readText().trim() }
            ?: return null
        if (text.isEmpty()) return null
        return runCatching { KotlinToolingVersion(text) }.getOrNull()
    }
}
```

For maturity-aware comparison in `KotlinToolingVersion` (`STABLE > RC > BETA > ALPHA > MILESTONE > DEV > SNAPSHOT`), see `references/kotlin-tooling-version.md`.

### compat/build.gradle.kts

```kotlin
plugins {
    id("convention-jvm")
    id("convention-format")
}

dependencies {
    compileOnly(libs.kotlinCompilerEmbeddable)

    testImplementation(libs.kotestRunnerJunit5)
    testImplementation(libs.kotlinCompilerEmbeddable)
}

kotlin {
    compilerOptions {
        optIn.add("org.jetbrains.kotlin.compiler.plugin.ExperimentalCompilerApi")
    }
}

tasks.withType<Test> {
    useJUnitPlatform()
    // kctfork bundles a kotlin-compiler-embeddable that cannot parse Java 26 version
    // strings, so the test JVM has to run on Java 21.
    javaLauncher.set(javaToolchains.launcherFor {
        languageVersion.set(JavaLanguageVersion.of(21))
    })
}
```

---

## Per-Version Implementation Modules (Delegation Pattern)

### Recommended Pattern: Delegate with `by` and Override Only Diffs

```kotlin
// compiler-plugin/compat-k2320/src/main/kotlin/.../compat/k2320/CompatContextImpl.kt
package me.tbsten.compose.preview.lab.compiler.compat.k2320

import me.tbsten.compose.preview.lab.compiler.compat.CompatContext
import me.tbsten.compose.preview.lab.compiler.compat.k230.CompatContextImpl as K230Impl

/**
 * Kotlin 2.3.20+ implementation.
 *
 * Delegates everything to the 2.3.x impl ([K230Impl]) and only overrides the
 * capability flags that turn on with 2.3.20 (FirNamedFunction class introduced,
 * FirDeclarationGenerationExtension top-level API stable).
 */
class CompatContextImpl : CompatContext by K230Impl() {
    override fun supportsFirHintGeneration(): Boolean = true
    override fun supportsFirCheckers(): Boolean = true

    class Factory : CompatContext.Factory {
        override val minVersion: String = "2.3.20"
        override fun create(): CompatContext = CompatContextImpl()
    }
}
```

This keeps `compat-k2320` down to just **2 methods + Factory**, avoiding large copy-paste files.

### build.gradle.kts

```kotlin
plugins {
    id("convention-jvm")
    id("convention-format")
}

dependencies {
    compileOnly(project(":compiler-plugin:compat"))
    compileOnly(project(":compiler-plugin:compat-k230"))   // delegation target

    // Pin this compat module's baseline Kotlin
    compileOnly("org.jetbrains.kotlin:kotlin-compiler-embeddable:2.3.20")
}

kotlin {
    compilerOptions {
        optIn.add("org.jetbrains.kotlin.compiler.plugin.ExperimentalCompilerApi")
        // Match this module's baseline minor
        apiVersion.set(org.jetbrains.kotlin.gradle.dsl.KotlinVersion.KOTLIN_2_3)
        languageVersion.set(org.jetbrains.kotlin.gradle.dsl.KotlinVersion.KOTLIN_2_3)
    }
}
```

> **Note**: The delegated `K230Impl` class must be on the classpath at compile and runtime. `compileOnly(project(":compiler-plugin:compat-k230"))` is enough because ShadowJar bundles all compat modules together at runtime.

### META-INF/services

`compat-k2320/src/main/resources/META-INF/services/me.tbsten.compose.preview.lab.compiler.compat.CompatContext$Factory`:

```
me.tbsten.compose.preview.lab.compiler.compat.k2320.CompatContextImpl$Factory
```

> The `$` in the filename is a literal `$` on disk (no escaping needed in the file path). Double-check shell quoting when committing or scripting.

### Add to `settings.gradle.kts`

```kotlin
include(":compiler-plugin:compat-k2320")
```

### Add to Main `compiler-plugin/build.gradle.kts`

```kotlin
val embedded by configurations.dependencyScope("embedded")
val embeddedClasspath by configurations.resolvable("embeddedClasspath") { extendsFrom(embedded) }

configurations.named("compileOnly").configure { extendsFrom(embedded) }
configurations.named("testImplementation").configure { extendsFrom(embedded) }

dependencies {
    add(embedded.name, projects.compilerPlugin.compat)
    add(embedded.name, projects.compilerPlugin.compatK210)
    add(embedded.name, projects.compilerPlugin.compatK222)
    add(embedded.name, projects.compilerPlugin.compatK2220)
    add(embedded.name, projects.compilerPlugin.compatK230)
    add(embedded.name, projects.compilerPlugin.compatK2320)   // new line
    add(embedded.name, projects.compilerPlugin.compatK2321)
    add(embedded.name, projects.compilerPlugin.compatK240Beta2)
}
```

Typesafe accessors convert kebab/underscore to camelCase: `compat-k2320` -> `projects.compilerPlugin.compatK2320`, `compat-k240_beta2` -> `projects.compilerPlugin.compatK240Beta2`.

---

## Shadow JAR Configuration

Core section of `compiler-plugin/build.gradle.kts`:

```kotlin
plugins {
    alias(libs.plugins.conventionJvm)
    alias(libs.plugins.conventionPublish)
    alias(libs.plugins.shadow)
}

val shadowJar = tasks.named<ShadowJar>("shadowJar") {
    archiveClassifier = ""
    from(java.sourceSets["main"].output)
    configurations = listOf(embeddedClasspath)

    // Merge META-INF/services/.../CompatContext$Factory across all compat modules
    mergeServiceFiles()

    // Kotlin itself is provided by the IDE/Gradle; exclude to avoid conflicts
    dependencies {
        exclude(dependency("org.jetbrains.kotlin:.*"))
        exclude(dependency("org.jetbrains:annotations"))
    }

    duplicatesStrategy = DuplicatesStrategy.INCLUDE
}

// Disable the default jar task (shadowJar is the published artifact)
tasks.named<Jar>("jar") { enabled = false }

// Replace apiElements / runtimeElements with shadowJar
arrayOf("apiElements", "runtimeElements").forEach { name ->
    configurations.named(name).configure { artifacts.removeIf { true } }
    artifacts.add(name, shadowJar)
}

tasks.named("assemble") { dependsOn(shadowJar) }
```

`mergeServiceFiles` is mandatory. Concatenating every compat module's `META-INF/services/.../CompatContext$Factory` file allows `ServiceLoader` to discover all factories.

---

## ServiceLoader Dispatch Example

When the runtime compiler is Kotlin 2.3.20:

1. `ServiceLoader` enumerates factories for `k210`, `k222`, `k2220`, `k230`, `k2320`, `k2321`, and `k240_beta2`.
2. `minVersion` filter: `2.1.20 <= 2.3.20 [OK]`, `2.2.0 <= 2.3.20 [OK]`, `2.2.20 <= 2.3.20 [OK]`, `2.3.0 <= 2.3.20 [OK]`, `2.3.20 <= 2.3.20 [OK]`, `2.3.21 <= 2.3.20 [NO]`, `2.4.0-Beta2 <= 2.3.20 [NO]`.
3. Highest matching `minVersion` is `"2.3.20"` -> selects `compat-k2320`'s `CompatContextImpl`.
4. `supportsFirHintGeneration` returns `true`, so the FIR generator is registered.

When the runtime compiler is Kotlin 2.1.21:

1. Same enumeration -> only `compat-k210` satisfies `minVersion <= 2.1.21`.
2. Selects `compat-k210`'s implementation.
3. `supportsFirHintGeneration` returns `false`, so the FIR generator is skipped (avoiding startup crash).

---

## Command Example for Adding a New Compat Module

```bash
# 1. Copy the closest existing module
cp -r compiler-plugin/compat-k230 compiler-plugin/compat-k2320

# 2. Bulk-replace package names in source files (macOS needs -i '', Linux uses -i)
find compiler-plugin/compat-k2320/src -type f \( -name '*.kt' -o -name '*' \) -print0 | \
  xargs -0 sed -i '' 's/\.compat\.k230\b/.compat.k2320/g'

# 3. Rename package directories
find compiler-plugin/compat-k2320/src -type d -name 'k230' | \
  while IFS= read -r d; do mv "$d" "$(dirname "$d")/k2320"; done

# 4. Update FQN in META-INF/services
sed -i '' 's/\.k230\./\.k2320\./g' \
  compiler-plugin/compat-k2320/src/main/resources/META-INF/services/*

# 5. Pin new baseline kotlin-compiler-embeddable in build.gradle.kts
sed -i '' 's|kotlin-compiler-embeddable:2\.3\.0|kotlin-compiler-embeddable:2.3.20|' \
  compiler-plugin/compat-k2320/build.gradle.kts

# 6. Update Factory.minVersion
sed -i '' 's|"2\.3\.0"|"2.3.20"|' \
  compiler-plugin/compat-k2320/src/main/kotlin/**/CompatContextImpl.kt

# 7. Point the delegation target at the right existing module
# (manual edit: `CompatContext by k230.CompatContextImpl()` -> `by k2320.CompatContextImpl()`, etc.)
```

> **Note**: Forgetting to replace the package name causes `ServiceLoader` to load the wrong `Factory` FQN. Verify the built JAR afterwards with `jar tf compiler-plugin/build/libs/*.jar | grep CompatContext`.

---

## Absorbing Small Accessor Diffs with Reflection

When only the **dispatch shape** of a symbol changes in a patch release (e.g., enum companion getter vs static field GET), you can absorb it with a reflection-based shim in `compat/` instead of creating a new compat module.

Example (`IrDeclarationOriginCompat.kt`):

```kotlin
object IrDeclarationOriginCompat {
    /** Resolves `IrDeclarationOrigin.LOCAL_FUNCTION_FOR_LAMBDA` at runtime. */
    val LOCAL_FUNCTION_FOR_LAMBDA: IrDeclarationOrigin by lazy {
        resolveOrigin("LOCAL_FUNCTION_FOR_LAMBDA")
    }

    private fun resolveOrigin(name: String): IrDeclarationOrigin {
        val clazz = Class.forName("org.jetbrains.kotlin.ir.declarations.IrDeclarationOrigin")
        // 2.3.0/10: Companion.getX() / 2.3.20+: static field GET -- try both shapes
        runCatching {
            val companionField = clazz.getDeclaredField("Companion")
            val companion = companionField.get(null)
            val getter = companion.javaClass.getMethod("get${name.toCamel()}")
            return getter.invoke(companion) as IrDeclarationOrigin
        }
        runCatching {
            val field = clazz.getDeclaredField(name)
            return field.get(null) as IrDeclarationOrigin
        }
        error("Cannot resolve IrDeclarationOrigin.$name on this Kotlin version")
    }
}
```

See `references/reflection-shim.md` for full details.
