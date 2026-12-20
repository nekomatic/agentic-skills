# Source Set Separation Approach Details

## Contents

- [Directory Layout](#directory-layout)
- [`VersionSpecificAPI` Interface](#versionspecificapi-interface)
- [Per-Version Implementations](#per-version-implementations)
- [Shared `CompilerPluginRegistrar`](#shared-compilerpluginregistrar)
- [Dynamic Source Set Selection in Gradle](#dynamic-source-set-selection-in-gradle)
- [Switching with `KOTLIN_VERSION`](#switching-with-kotlin_version)
- [`META-INF/services` Registration](#meta-infservices-registration)

Used to absorb the large break between K1 (PSI/`ComponentRegistrar`) and K2 (FIR/`CompilerPluginRegistrar`).
Gradle selects the matching source directory based on the Kotlin version.

## Directory Layout

```
compiler-plugin/
+-- src/
    +-- main/kotlin/               # Shared across all versions (IR transforms, etc.)
    |   +-- com/example/myplugin/
    |       +-- MyCommandLineProcessor.kt
    |       +-- MyCompilerPluginRegistrar.kt (shared entry point)
    |       +-- VersionSpecificAPI.kt        # abstract interface
    +-- v2_0_0/kotlin/             # Kotlin 2.0.0+  (K2: FIR + CompilerPluginRegistrar)
    |   +-- com/example/myplugin/
    |       +-- VersionSpecificAPIImpl.kt
    +-- pre_2_0_0/kotlin/          # Kotlin 1.9.x-  (K1: PSI + ComponentRegistrar)
        +-- com/example/myplugin/
            +-- VersionSpecificAPIImpl.kt
```

Finer patch-level directories such as `v2_2_0/kotlin/` can be added as needed.

## `VersionSpecificAPI` Interface

Defined in `src/main/kotlin/` (common to all versions):

```kotlin
package com.example.myplugin

import org.jetbrains.kotlin.compiler.plugin.CompilerPluginRegistrar.ExtensionStorage
import org.jetbrains.kotlin.config.CompilerConfiguration

interface VersionSpecificAPI {
    fun registerExtensions(storage: ExtensionStorage, config: CompilerConfiguration)
}
```

## Per-Version Implementations

### For K2 (`src/v2_0_0/kotlin/`)

```kotlin
package com.example.myplugin

import org.jetbrains.kotlin.compiler.plugin.CompilerPluginRegistrar.ExtensionStorage
import org.jetbrains.kotlin.config.CompilerConfiguration
import org.jetbrains.kotlin.fir.extensions.FirExtensionRegistrarAdapter
import org.jetbrains.kotlin.ir.backend.common.extensions.IrGenerationExtension

class VersionSpecificAPIImpl : VersionSpecificAPI {
    override fun registerExtensions(storage: ExtensionStorage, config: CompilerConfiguration) {
        with(storage) {
            FirExtensionRegistrarAdapter.registerExtension(MyFirExtensionRegistrar())
            IrGenerationExtension.registerExtension(MyIrGenerationExtension())
        }
    }
}
```

### For K1 (`src/pre_2_0_0/kotlin/`)

```kotlin
package com.example.myplugin

import org.jetbrains.kotlin.compiler.plugin.CompilerPluginRegistrar.ExtensionStorage
import org.jetbrains.kotlin.config.CompilerConfiguration

class VersionSpecificAPIImpl : VersionSpecificAPI {
    override fun registerExtensions(storage: ExtensionStorage, config: CompilerConfiguration) {
        // Register PSI-based extensions (for K1)
    }
}
```

## Shared `CompilerPluginRegistrar`

K2 registrars must set `supportsK2 = true`:

```kotlin
// src/main/kotlin/
class MyCompilerPluginRegistrar : CompilerPluginRegistrar() {
    override val supportsK2: Boolean = true

    override fun ExtensionStorage.registerExtensions(config: CompilerConfiguration) {
        // Because Gradle switches source sets, only the target version's
        // VersionSpecificAPIImpl class exists at compile time.
        VersionSpecificAPIImpl().registerExtensions(this, config)
    }
}
```

## Dynamic Source Set Selection in Gradle

`compiler-plugin/build.gradle.kts`:

```kotlin
val kotlinVersion = providers.environmentVariable("KOTLIN_VERSION")
    .orElse(libs.versions.kotlin)
    .get()

// Derive source directory names from version string
// Format "v2_0_0": v{major}_{minor}_{patch}
val versionDirs = file("src").listFiles { f -> f.isDirectory && f.name.matches(Regex("^(v|pre)(_\\d+)+$")) }
    ?: emptyArray()

// Pick the closest directory (<= KOTLIN_VERSION)
val selected = versionDirs
    .mapNotNull { dir ->
        val name = dir.name
        // "v2_0_0" -> [2, 0, 0], "pre_2_0_0" -> pre (for K1)
        val isPre = name.startsWith("pre")
        val nums = name.removePrefix("v").removePrefix("pre").split("_").map { it.toIntOrNull() ?: 0 }
        Triple(dir, isPre, nums)
    }
    .let { dirs ->
        val currentNums = kotlinVersion.substringBefore("-").split(".").map { it.toIntOrNull() ?: 0 }
        dirs.filter { (_, isPre, nums) ->
            if (isPre) {
                // "pre_2_0_0" applies when current < 2.0.0
                compareVersions(currentNums, nums) < 0
            } else {
                // "v2_0_0" applies when current >= 2.0.0
                compareVersions(currentNums, nums) >= 0
            }
        }
        .maxByOrNull { (_, _, nums) -> nums.joinToString("") { it.toString().padStart(4, '0') } }
    }

if (selected != null) {
    kotlin.sourceSets["main"].kotlin.srcDir(selected.first)
}

fun compareVersions(a: List<Int>, b: List<Int>): Int {
    for (i in 0 until maxOf(a.size, b.size)) {
        val diff = (a.getOrElse(i) { 0 }) - (b.getOrElse(i) { 0 })
        if (diff != 0) return diff
    }
    return 0
}
```

## Switching with `KOTLIN_VERSION`

Testing an arbitrary Kotlin version in CI:

```bash
KOTLIN_VERSION=2.0.21 ./gradlew :compiler-plugin:test
KOTLIN_VERSION=2.3.20 ./gradlew :compiler-plugin:test
```

Add a version catalog override in `settings.gradle.kts` so dependencies switch in lockstep:

```kotlin
// settings.gradle.kts
val kotlinOverride = providers.environmentVariable("KOTLIN_VERSION").orNull
if (kotlinOverride != null) {
    dependencyResolutionManagement {
        versionCatalogs {
            named("libs") {
                version("kotlin", kotlinOverride)
            }
        }
    }
}
```

## `META-INF/services` Registration

When both K1 and K2 registrars are registered, the active compiler invokes the matching one:

`src/main/resources/META-INF/services/org.jetbrains.kotlin.compiler.plugin.CompilerPluginRegistrar`:
```
com.example.myplugin.MyCompilerPluginRegistrar
```

`src/main/resources/META-INF/services/org.jetbrains.kotlin.compiler.plugin.ComponentRegistrar` (K1 only, deprecated):
```
com.example.myplugin.MyComponentRegistrar
```
