# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Overview

example-lib is a Kotlin library. <description>

- Published artifact: `<group-id>:example-lib-core`
- Package: `com.example.kotlinlibrarybootup`
- Repository: https://github.com/<owner>/<repo>
<!-- @bootup:if docs-site -->
- Documentation: https://<owner>.github.io/<repo>/ (API reference at `/api-docs/`)
<!-- @bootup:end -->

## Commands

```bash
# Build and run all tests
./gradlew build

# Tests (use jvmTest for fast feedback; allTests for all targets)
./gradlew jvmTest
./gradlew allTests
# @bootup:if kmp
./gradlew :example-lib-core:jvmTest --tests "com.example.kotlinlibrarybootup.SomeSpec"
# @bootup:end
# @bootup:if jvm
./gradlew :example-lib-core:test --tests "com.example.kotlinlibrarybootup.SomeSpec"
# @bootup:end

# Lint (ktlint)
./gradlew ktlintCheck
./gradlew ktlintFormat

# Binary compatibility (BCV). After changing public API, run apiDump and commit *.api diffs
./gradlew apiCheck
./gradlew apiDump

# Publish to Maven Local (for testing in a local app)
./gradlew publishToMavenLocal

# @bootup:if integration-test
# Integration test (standalone Gradle build; consumes root via includeBuild("../"))
./gradlew -p integrationTest test

# @bootup:end
# @bootup:if docs-site
# Generate Dokka API reference into docs/public/api-docs
./gradlew generateApiDocs

# Docs site
(cd docs && pnpm install && pnpm build)
# @bootup:end
# @bootup:if !docs-site
# Generate Dokka API reference into build/api-docs
./gradlew generateApiDocs
# @bootup:end
```

Before pushing, run `./gradlew apiDump ktlintFormat` (IDE `prepare push` run config).
<!-- @bootup:if ai-skills -->
See `.claude/skills/verify-changes/SKILL.md` for which tasks to run per change type.
<!-- @bootup:end -->

## Modules

| Module | Role | Published |
|---|---|:---:|
| `example-lib-core` | Core library module. `explicitApi` enabled | yes |
<!-- @bootup:if integration-test -->
| `integrationTest/` | Standalone Gradle build. Depends on Maven coordinates to test like consumers | no |
<!-- @bootup:end -->
| `build-logic/` | Included build containing convention plugins | no |
<!-- @bootup:if docs-site -->
| `docs/` | Astro Starlight documentation site (independent from Gradle; pnpm) | no |
<!-- @bootup:end -->

When adding a module, also update `include` in `settings.gradle.kts`, the
Modules table in README (en/ja), and Dokka aggregation (`dokka(project(...))`)
in `build.gradle.kts`.

## Build logic

- `build-logic/` is an included build loaded via `pluginManagement { includeBuild("build-logic") }`
<!-- @bootup:if kmp -->
 - `example-lib.kmp` / `example-lib.jvm`: Kotlin targets, toolchain, `explicitApi`, opt-in setup
<!-- @bootup:end -->
<!-- @bootup:if jvm -->
 - `example-lib.jvm`: Kotlin toolchain, `explicitApi`, opt-in setup, compatibility floor (Kotlin 2.2)
<!-- @bootup:end -->
 - `example-lib.publish`: Maven Central POM and signing via vanniktech maven-publish
 - `example-lib.lint`: ktlint
 - `example-lib.test`: kotest (JUnit Platform)
- `gradle/libs.versions.toml` is the SSoT for versions, including this library's version (`example-lib`)
- Build constants (`jvmToolchain` / `compileSdk` / `minSdk`, etc.) also live in the catalog with comments explaining why
- See `.claude/rules/build-logic.md` for detailed conventions

## Testing

- Framework: **kotest** (`FreeSpec`). Write descriptive test names stating intent, without numeric prefixes
<!-- @bootup:if kmp -->
- Place tests in `commonTest` whenever possible
<!-- @bootup:end -->
<!-- @bootup:if jvm -->
- Place tests in `src/test/kotlin` (`jvmTest` / `allTests` alias `test`)
<!-- @bootup:end -->
- See `.claude/rules/test.md` for details

## Release

<!-- @bootup:if ai-skills -->
1. Bump `example-lib` in `gradle/libs.versions.toml` (`.claude/skills/bump-library-version/`)
2. Prepare release notes (`.claude/skills/release-note/`)
<!-- @bootup:end -->
<!-- @bootup:if !ai-skills -->
1. Bump `example-lib` in `gradle/libs.versions.toml` (and align Maven coordinates in README / docs)
2. Prepare release notes
<!-- @bootup:end -->
3. Publish a GitHub Release tagged `v<version>`
4. `.github/workflows/publish.yml` runs and publishes to Maven Central (fails if tag and catalog version mismatch)

Maven Central / GPG secrets are passed as `ORG_GRADLE_PROJECT_*`. Registration steps live outside this repo (in the Maven Central publish workflow).

<!-- @bootup:if docs-site -->
## Docs

- `docs/` uses Astro Starlight. English at root, Japanese at `/ja/`
- `./gradlew generateApiDocs` outputs the API reference to `docs/public/api-docs/` (gitignored)
- `.github/workflows/docs.yml` runs Dokka -> Starlight build and deploys to GitHub Pages
- See `docs/CLAUDE.md` for guidelines

<!-- @bootup:end -->
## Rules

Follow the rules in `.claude/rules/`:

- `.claude/rules/kotlin.md` -- visibility, explicitApi, opt-in annotations, exceptions, KDoc
- `.claude/rules/test.md` -- kotest FreeSpec, test naming, test placement
- `.claude/rules/build-logic.md` -- version catalog SSoT, convention plugins, commenting culture
- `.claude/rules/markdown.md` -- keeping README / docs en/ja in sync

`.local/` is for local scratch work (tickets, logs, temp files). Do not commit it.
