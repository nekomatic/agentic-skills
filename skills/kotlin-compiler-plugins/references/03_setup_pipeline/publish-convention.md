# Publish / Release Convention

Design guide for Maven Central publishing and CI / release workflows. **The actual files under `example/` are the single source of truth (SSoT)** (copied and renamed by `scaffold.sh`):

| File | Role |
|---|---|
| `example/gradle.properties` | SSoT for `GROUP` / `VERSION_NAME` / `COMPILER_PLUGIN_ID` / `SUPPORTED_KOTLIN_*` / `POM_*` + build speed settings |
| `example/build.gradle.kts` | Configures `allprojects { group; version }` from `gradle.properties` |
| `example/buildSrc/src/main/kotlin/publish.gradle.kts` | vanniktech convention (`id("buildsrc.convention.publish")`) |
| `example/.github/workflows/ci.yml` | CI workflow for PRs and `main` |
| `example/.github/workflows/release.yml` | Tag push -> Maven Central -> GitHub Release |

## SSoT for Coordinates and Versions

- Every module's Maven coordinates are `GROUP:<project.name>:VERSION_NAME`. **Do NOT call `coordinates(...)` inside individual modules**; only configure `pom { name; description }` (calling `coordinates(...)` breaks the SSoT)
- The `compiler-plugin` and `runtime` versions injected by the Gradle plugin also come from `BuildConfig` generated from `gradle.properties` (`gradle-plugin-impl.md`). Hardcoding them breaks resolution after publishing if a referenced version does not exist
- Bumping a version should only require editing the single `VERSION_NAME` line. If versions appear in READMEs or docs, automate bumping with a small project-local helper
- Provide shared POM metadata (url / license / scm / developer) via `POM_*` Gradle properties (read automatically by `com.vanniktech.maven.publish`). Maven Central rejects artifacts with empty `url`, `scm`, or `developer`

## Signing

`signAllPublications` is only enabled when `signingInMemoryKey` (CI: `ORG_GRADLE_PROJECT_signingInMemoryKey`) or `signing.keyId` is present. This allows `publishToMavenLocal` to succeed locally without signing keys.

## Gradle Plugin Marker

Combining `java-gradle-plugin` with vanniktech publishes both the plugin artifact (`GROUP:gradle-plugin`) and the plugin marker (`<plugin-id>:<plugin-id>.gradle.plugin`) to Maven Central. Consumers only need `pluginManagement { repositories { mavenCentral } }` to use `plugins { id("<plugin-id>") version "x.y.z" }` (no Gradle Plugin Portal publish required).

## Build Speed Settings (`gradle.properties`)

| Setting | Reason |
|---|---|
| `org.gradle.caching` / `configuration-cache` / `parallel` | Standard Gradle acceleration |
| `org.gradle.jvmargs=-Xmx4G` / `kotlin.daemon.jvmargs=-Xmx4G` | Kotlin compiler and KMP (native) builds run out of memory easily |
| `kotlin.incremental.js=false` / `kotlin.incremental.js.klib=false` | Workaround for [KT-82395](https://youtrack.jetbrains.com/issue/KT-82395) |
| `kotlin.native.binary.gc=cms` | Concurrent GC for Kotlin/Native |

To pin the daemon JDK, run `./gradlew updateDaemonJvm --jvm-version=21` and commit the generated `gradle/gradle-daemon-jvm.properties` (do not hand-write it because it contains OS-specific toolchain URLs). When adding an Android target, restrict `google` in `settings.gradle.kts` with `content { includeGroupByRegex("com\\.android.*")... }` so non-Google dependencies do not query `google`.

## CI (`ci.yml`)

- `concurrency.cancel-in-progress: ${{ github.ref != 'refs/heads/main' }}` -- cancels superseded PR runs while never cancelling `main`
- `paths-ignore: ['**/*.md', '.local/**']` -- skips CI for documentation-only changes
- List Gradle tasks one per line under `run: >-` (so `scaffold.sh` can easily drop lines for skipped modules)
- Upload `**/build/reports/**` only on failure
- Use a `final` job (`if: always` aggregating `needs.*.result`) as the required check in branch protection, so adding/removing jobs does not require updating protection rules
- Include a `publishToMavenLocal` job to catch POM / publication wiring mistakes before release
- Add a multi-Kotlin version matrix workflow when supporting multiple Kotlin versions

## Release (`release.yml`)

- Trigger: `v*.*.*` tag push. `workflow_dispatch` supports `dryRun` (default `true`) to rehearse without publishing
- Verify the git tag matches `VERSION_NAME` before publishing (prevents publishing the wrong version from a typoed tag)
- `concurrency: { group: release, cancel-in-progress: false }` -- never run two Maven Central publishes concurrently or cancel one mid-flight
- `publishAndReleaseToMavenCentral --no-configuration-cache` -- vanniktech's signing tasks do not support the configuration cache
- Run on `macos-latest` so KMP runtime Apple klibs are published in the same run
- Configure `softprops/action-gh-release` with `generate_release_notes: true` and `prerelease: ${{ contains(github.ref_name, '-') }}` (marks `v1.0.0-rc1` as pre-release)
- Store Secrets named `ORG_GRADLE_PROJECT_*` and pass them straight into `env:` (Gradle reads them as project properties without a mapping table)
- Alternative pattern: trigger on GitHub Release `published` and offer a `stage_only` input on `workflow_dispatch` to stage artifacts on Central Portal for manual publishing (as in `debuggable-compiler-plugin`)
