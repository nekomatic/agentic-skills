# Adopted Techniques and Rationale

This document explains why `scaffold.sh` generates the layout it does. Every
technique comes from production repositories (sources noted). Read this when
reviewing generated output or deciding which assumptions would break if you
change something.

Source abbreviations: `koma-strict` / `katachi` / `compose-preview-lab` (`cpl`)
/ `debuggable-compiler-plugin` (`debuggable`) / `capture-compiler-plugin`
(`capture`) / `cream`.

## Gradle Foundation

| Technique | Rationale | Source |
|---|---|---|
| Include `build-logic/` via `pluginManagement { includeBuild(...) }` (not `buildSrc`) | `buildSrc` sits on the root classpath, so using `alias(libs.plugins.x)` with a version at the root causes "already on the classpath with an unknown version". With an included build, modules keep using `alias`. | koma-strict |
| `build-logic` reads the same `gradle/libs.versions.toml` | Avoids duplicating plugin versions. | koma-strict, cpl |
| `plugin(libs.plugins.x)` helper converts to plugin marker coordinates (`<id>:<id>.gradle.plugin:<ver>`) for `implementation` | Reuses `[plugins]` directly without re-declaring KGP etc. in `[libraries]`. | koma-strict |
| Lookup via `libs.version("...")` / `libs.library("...")` inside precompiled script plugins | Precompiled scripts do not get type-safe catalog accessors. Missing keys fail fast at configuration time. | cpl (`util/Gradle.kt`), cream |
| Apply all plugins with `apply(false)` in root `build.gradle.kts` | Ensures every module loads plugins from the same classloader. | koma-strict, cpl |
| Keep library version in catalog and set `allprojects { version = libs.versions.<lib> }` | Single source of truth for version. `logVersion` task exposes it to CI and scripts. | cpl, koma-strict |
| Avoid catalog keys where both `foo` and `foo-bar` exist (use camelCase for build constants) | Otherwise the accessor becomes both a leaf and a branch, requiring `.asProvider`. | design |
| Put `foojay-resolver-convention` in both root and `build-logic` settings | Automatically downloads the JDK for `jvmToolchain(17)`. Required in both because `build-logic` is a separate build. | koma-strict, katachi |
| `gradle-daemon-jvm.properties` (`toolchainVersion=21`) and wrapper `distributionSha256Sum` | Pins the Gradle daemon JDK and verifies wrapper distribution integrity. | debuggable, capture, koma-strict |
| `kotlin.incremental.js=false` / `.js.klib=false` | Workaround for KT-82395 (broken JS incremental compilation). | debuggable, capture |
| `TYPESAFE_PROJECT_ACCESSORS` | Allows `projects.xxx` dependencies. Since a subproject sharing the root name conflicts, `scaffold.sh` rejects `--module-name` equal to `--name`. | cpl |

## Library API

| Technique | Rationale | Source |
|---|---|---|
| `explicitApi` | Makes visibility explicit during code review. | koma-strict, cpl |
| `@Internal<Lib>Api` (`ERROR`) / `@Experimental<Lib>Api` (`WARNING`) opt-in markers; own modules opt in via convention | Shows the boundary only to consumers. Registered in BCV `nonPublicMarkers` so they are excluded from compatibility dumps. | cpl |
| Derive Android namespace from package + module name | Eliminates manual maintenance when adding modules. | cpl (`ModuleNameUtils`) |

## Quality Gates

| Technique | Rationale | Source |
|---|---|---|
| `binary-compatibility-validator` for `apiDump` / `apiCheck`, with `klib.enabled` for KMP | Catches non-JVM ABI breaks in PRs as well. | cpl |
| ktlint excludes check absolute path (`it.file.absolutePath.contains("/build/")`) | `exclude("**/build/**")` matches relative to source directory and fails to exclude generated files. | ksp-plugin-setup verification |
| `.editorconfig` is SSoT for lint rules; test function name convention disabled | Allows free-form descriptive test names. | cream, cpl |
| kotest `FreeSpec`; KMP uses KSP + kotest plugin for JS/Wasm/Native | Non-JVM targets need KSP-generated launchers. Apply the kotest plugin after KSP. | cream, koma-strict |
| Android enables `withHostTest {}` to run `commonTest` on JVM host | AGP 9 KMP Android has no host test by default. | ksp-plugin-setup verification |
| Standalone `integrationTest/` Gradle build depending on Maven coordinates + `includeBuild("../")` | Verifies the library through the exact published coordinates consumers use. Opt-in walls and `explicitApi` leaks are invisible inside the library build. | katachi (sample), cpl |

## Publishing

| Technique | Rationale | Source |
|---|---|---|
| vanniktech `maven-publish` + `publishToMavenCentral` (no args) | `SonatypeHost` was removed from the DSL in 0.34. | koma-strict, katachi |
| Derive `artifactId` from project path (`:a:b` -> `a-b`) | Avoids hardcoding coordinates as modules grow; matches composite build substitution (`group` + `project.name`). | koma-strict |
| Javadoc jar uses `JavadocJar.Dokka("dokkaGeneratePublication*")` | `"dokkaGenerate"` is a lifecycle task with no outputs and produces an empty jar. KMP uses HTML; JVM uses `dokka-javadoc`. | katachi |
| Skip signing only for `*ToMavenLocal` (matched on final task segment) | Allows `publishToMavenLocal` without a local GPG key, including `:x:publishToMavenLocal`. | koma-strict |
| `publish.yml`: release `published` trigger + `tag == catalog` + non-SNAPSHOT check + `--no-configuration-cache` + non-cancelling concurrency | Prevents mismatched-version releases and avoids leaving staging repos behind on cancel. | katachi, koma-strict |
| Publishing runs CI (`workflow_call`) first | Prevents publishing a broken build. | design |
| Inject secrets via `ORG_GRADLE_PROJECT_*` | Matches the Maven Central publish secret setup script conventions. | koma-strict |

## CI

| Technique | Rationale | Source |
|---|---|---|
| Separate jobs for lint / api-check / platform matrix / publish-local / integration-test / docs, aggregated by a `final` job | Lets branch protection require a single `final` check. | debuggable |
| `cancel-in-progress` for PRs only | Validates every commit on `main` individually. | katachi |
| `paths-ignore: **/*.md,.local/**` | Avoids running CI for docs-only changes. | debuggable |
| Use macOS runners only for Apple target jobs | Minimizes expensive runner minutes. | koma-strict, cpl |
| Upload `build/reports` on failure | Allows diagnosing failures without reproducing locally. | katachi, debuggable |
| `clear-ci-cache.yml` (manual trigger) | Escape hatch for stale cache failures. | cpl |

## Docs

| Technique | Rationale | Source |
|---|---|---|
| Write aggregated Dokka output directly to `docs/public/api-docs` and invoke via `generateApiDocs` wrapper in CI | Astro serves it statically; if Dokka task names change, only the wrapper needs updating. | katachi |
| `docs.yml` toggles `--frozen-lockfile` and `setup-node` cache based on lockfile presence | Works even on initial commits before a lockfile is committed. | design |

## Storage Layout Inside This Skill

| Technique | Rationale |
|---|---|
| Store dotfiles as `dot-claude/`, `dot-github/`, `dot-gitignore` and restore in `scaffold.sh` | Keeping `.claude/skills` directly would cause this repo or target installs to load them as active skills, and `.gitignore` would actually take effect. |
| Express target/option variants via `@bootup:if` directives | Keeps `example/` compilable as `standard` while making branching deterministic (syntax documented at top of `scaffold.sh`). |
