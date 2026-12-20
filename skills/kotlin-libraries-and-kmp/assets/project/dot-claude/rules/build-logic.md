---
paths:
 - "build-logic/**"
 - "gradle/libs.versions.toml"
 - "**/build.gradle.kts"
 - "**/settings.gradle.kts"
 - "gradle.properties"
---

# Build Logic Conventions

## Version Catalog Is the SSoT

- Declare dependency, plugin, and library (`example-lib`) versions only in
 `gradle/libs.versions.toml`. Do not hardcode version strings in
 `build.gradle.kts` or convention plugins.
- Keep build constants (`jvmToolchain` / `compileSdk` / `minSdk` / Kotlin
 `languageVersion`, etc.) in `[versions]` in the catalog and read them from
 convention plugins via `libs.versions.xxx`.
- `build-logic/` shares the same catalog via `settings.gradle.kts`. Add plugin
 dependencies through a helper like `plugin(libs.plugins.xxx)` that converts
 them to plugin marker coordinates (no duplicate version management).
<!-- @bootup:if ai-skills -->
- Bump this library's version with `.claude/skills/bump-library-version/`
 rather than editing by hand.
<!-- @bootup:end -->
<!-- @bootup:if !ai-skills -->
- When bumping this library's version, update Maven coordinate versions in
 README / docs in the same change.
<!-- @bootup:end -->

## Comment the "Why"

Build configuration is where rationale gets lost fastest. **Document why a value
was chosen and cite workaround sources in comments.**

```toml
[versions]
# Lowered from the latest so that consumers on Kotlin 2.2 can still use the library.
# coreLibrariesVersion must match this (see build-logic).
kotlin-language = "2.2"
```

- When lowering or pinning a version, record the reason and source (issue URL, etc.).
- For workarounds, state the removal condition (e.g. `Remove when KT-xxxxx is fixed`).
- Write comments in English.

## Catalog Key Prefix Collision Trap

Gradle treats `-`, `_`, and `.` in catalog keys as separators when generating
accessors. **If one key is a prefix of another, the shorter accessor turns into
a "group".** `libs.versions.kotlin` ceases to be a value and becomes a container
for `kotlin.xxx`, breaking existing `libs.versions.kotlin.get` calls (which
then require `.asProvider`). Because adding a single key silently breaks
unrelated references, it is easy to miss.

```toml
# BAD: libs.versions.kotlin becomes a group holding kotlin.language instead of a value
kotlin = "2.4.10"
kotlin-language = "2.2"

# GOOD: avoid prefix collisions
kotlin = "2.4.10"
kotlinLanguage = "2.2"
```

- Before adding a key, verify it is neither a prefix of nor prefixed by an
 existing key.
- The same applies to the library version key `example-lib`: do not add
 `example-lib-xxx` under `[versions]` (`[libraries]` uses a separate namespace
 so it is safe).

## Convention Plugins

- Put shared module configuration into convention plugins under `build-logic/`.
 Each module's `build.gradle.kts` should only apply plugins and declare
 module-specific dependencies.
- Build new modules by combining existing convention plugins (`example-lib.kmp`
 / `example-lib.jvm` / `example-lib.publish`, etc.). Do not copy config
 between modules.
- Preserve configuration cache and project isolation: do not configure other
 projects via `allprojects { }` / `subprojects { }`, and do not reference
 `project` during task execution.

## Verification After Changes

```bash
./gradlew help                       # Configuration phase (catalog and plugin resolution)
./gradlew build                      # Full build
# @bootup:if integration-test
./gradlew -p integrationTest test    # Shared catalog, so run integration tests too
# @bootup:end
```
