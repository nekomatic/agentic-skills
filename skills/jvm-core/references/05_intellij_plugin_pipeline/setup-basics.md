# Base Setup (Until `buildPlugin` & `runIde` Pass)

Minimal Gradle setup (IntelliJ Platform Gradle Plugin v2) for `compileKotlin`, `buildPlugin`, and `runIde`. Canonical files: `example/build.gradle.kts`, `example/settings.gradle.kts`, `example/gradle/libs.versions.toml`, and `example/gradle.properties` (generated via `scripts/scaffold.sh`).

## Verified Version Stack

| Component | Value | Notes |
| --- | --- | --- |
| Gradle (wrapper) | `9.6.0` | Not bundled; copy `gradlew` + `gradle/wrapper/` from an existing repo |
| IntelliJ Platform Gradle Plugin | `2.18.1` | Version declared in `settings.gradle.kts` |
| Target SDK | `intellijIdea("2026.1")` | Build **261** (`IU-261.22158.x`) |
| Kotlin | `2.3.0` | Must be `<=` IDE bundled Kotlin version |
| Compose Compiler | `2.3.0` | Match Kotlin version (`org.jetbrains.kotlin.plugin.compose`) |
| Compose Multiplatform | `1.9.0` | Preview-only (standalone Compose Desktop) |
| Jewel (standalone) | `0.37.0` + `jewelForIde` `261.26222.65` | Preview-only (`setup-preview.md`) |
| `jvmToolchain` | `21` (JBR 21) | Set `JAVA_HOME` / `-Dorg.gradle.java.home` if host default is 17 |

## Why Standalone Gradle Build

Keep `<plugin-module>/` as an **isolated Gradle build** with its own `settings.gradle.kts` because a single Gradle build cannot load two Kotlin Gradle Plugin versions (the plugin must build against `<=` the IDE's bundled Kotlin version). Always invoke `./gradlew` from `<plugin-module>/` (or `./gradlew -p <plugin-module>...` from root/CI).

## Unified Distribution Traps (2025.3 / Build 253+)

- **`intellijIdeaCommunity("2026.1")` cannot resolve**: Community and Ultimate merged into unified `intellijIdea("2026.1")`.
- **Settings import**: `settings.gradle.kts` requires `import org.jetbrains.intellij.platform.gradle.extensions.intellijPlatform` for `defaultRepositories`.
- **Plugin version conflict**: Declare the `org.jetbrains.intellij.platform.settings` version in `settings.gradle.kts` and apply `id("org.jetbrains.intellij.platform")` **without a version** in `build.gradle.kts`.

## Dependencies & `kotlin.stdlib.default.dependency=false`

- `bundledPlugin("org.jetbrains.kotlin")` provides the K2 Analysis API (`plugins/Kotlin/lib/kotlin-plugin.jar`).
- `bundledModule(...)` x6 (`jewel.foundation`, `jewel.ui`, `jewel.ideLafBridge`, `compose.runtime.desktop`, `compose.foundation.desktop`, `skiko`) pull IDE-bundled Jewel/Compose; declare matching `<dependencies><module name="..."/></dependencies>` in `plugin.xml`.
- `testFramework(TestFrameworkType.Platform)` + `junit:junit:4.13.2` (Platform 2.0.0-rc1+ no longer supplies JUnit 4 automatically).
- **Mandatory in `gradle.properties`**: `kotlin.stdlib.default.dependency=false` so the plugin uses the IDE-bundled Kotlin stdlib without `verifyPluginProjectConfiguration` warnings.

## K2 Enforcement & `sinceBuild` / `untilBuild`

- Set `kotlin { jvmToolchain(21) }`, `buildSearchableOptions = false`, `sinceBuild = "261"`, and `tasks.test { systemProperty("idea.kotlin.plugin.use.k2", "true") }` (do **not** add `useJUnitPlatform` to `test`).
- Pair `untilBuild = provider { null }` (which avoids locking out slower Android Studio builds) with a CI `./gradlew verifyPlugin` gate (`pluginVerification { ides { recommended } }`), or pin `untilBuild = "261.*"`.
- Use `configurations.getByName("previewImplementation")` (not deprecated `by configurations.getting` on Gradle 9.6).
