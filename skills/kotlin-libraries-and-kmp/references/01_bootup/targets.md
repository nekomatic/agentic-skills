# Choosing Targets

`--targets` controls what gets generated. When in doubt, use `standard`.

| Value | Targets | Best Suited For |
|---|---|---|
| `standard` (default) | android / jvm / js / wasmJs / iosArm64 / iosSimulatorArm64 | Most KMP libraries. Covers the targets commonly used by Compose Multiplatform consumers |
| `full` | standard + macosArm64 / watchos / tvos / linuxX64, linuxArm64 / mingwX64 / androidNative / wasmWasi | Pure logic libraries whose dependencies also support every target (collections, parsers, etc.) |
| `jvm` | `kotlin("jvm")` only | Gradle / IntelliJ / server libraries or anything depending on JVM-only APIs |

Things to check before choosing:

- **Target support of your dependencies.** If even one dependency lacks a
 target, drop that target.
- **Target audience.** Choose `standard` for Android/mobile app ecosystems, or
 `jvm` for JVM tooling.
- **CI duration.** `full` adds native cross-compilation. Only `linuxX64` and
 `macosArm64` run tests; the others compile only (see comments in `ci.yml`).

To add targets later, update `build-logic/src/main/kotlin/Targets.kt`, adjust
the `ci.yml` matrix, and re-run `./gradlew apiDump` (since klib dump targets
change). To switch from `jvm` to KMP, re-scaffolding is faster.

## Enabling Apple Targets

On macOS machines without Xcode (CommandLineTools only), linking Apple targets
fails with `xcrun exit code 72`. `appleTargetsEnabled` in `Targets.kt`
therefore resolves as follows:

| Condition | Apple Targets |
|---|---|
| `-PenableAppleTargets=true` | Always enabled (`publish.yml` sets this to require Xcode explicitly) |
| `-PdisableAppleTargets=true` | Always disabled |
| macOS where `xcode-select -p` points to `*.app` | Enabled |
| macOS with CommandLineTools only | Disabled |
| Linux / Windows | Enabled (Kotlin Gradle Plugin automatically skips unsupported host tasks, and `kotlin.native.ignoreDisabledTargets` suppresses warnings) |

Apple artifacts can only be built on macOS, so `publish.yml` runs on a macOS
runner.

## Intentionally Excluded

- x86_64 Apple targets (`iosX64` / `macosX64` / `tvosX64` / `watchosX64`):
 being deprecated in Kotlin.
- Legacy `androidTarget` (`com.android.library`): uses AGP 9's
 `com.android.kotlin.multiplatform.library` instead. Host tests are enabled via
 `withHostTest {}`; the test task is `testAndroidHostTest` and the AAR task is
 `assembleAndroidMain`.
