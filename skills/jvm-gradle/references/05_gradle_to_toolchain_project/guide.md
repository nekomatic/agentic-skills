# Gradle -> Kotlin Toolchain Project Migration


## Contents

- [Principles](#principles)
- [Workflow](#workflow)
- [Mismatches to watch](#mismatches-to-watch)
- [Common pitfalls](#common-pitfalls)

Two jobs at once: a mechanical translation of dependencies and configuration, plus a replacement for every
Gradle plugin the Toolchain has no native answer for. Templates to adapt are in
`references/examples.md`, drawn from one real migration.

Lean on the companion skills for the plugin-shaped subproblems: `kotlin-tooling-kotlin-toolchain` for syntax,
`kotlin-tooling-gradle-to-kotlin-toolchain-plugin` for the per-plugin port workflow (you will run it once per Gradle plugin
without a native equivalent), `kotlin-tooling-kotlin-toolchain-plugin-authoring` for plugins written from scratch.

## Principles

1. **Preserve source code.** If the migration forces edits to business logic, a local plugin can probably
 fill the gap instead. Code reading `release.properties` off the classpath should keep working -- publish
 that exact file, don't rewrite the consumer.
2. **Every third-party Gradle plugin is drop, native, or reimplement** -- never "keep the Gradle plugin".
 **Your own convention plugins are different**: `buildSrc` / `build-logic` precompiled scripts are shared
 *configuration*, so they become module templates, not local plugins -- see
 [No `buildSrc` / convention plugins](#no-buildsrc--convention-plugins--shared-config-goes-in-templates).
3. **Search GitHub before authoring a local plugin.** Someone has probably already written it; vendoring a
 working implementation beats a from-scratch port every time. Where to look and what to search for:
 [Phase 2](#phase-2--decide-layout-plugin-set-and-scope) "Scope". Author only after the search comes up empty. Read what you vendor end to end before wiring it
 in - it runs at build time with full filesystem and network access.
4. **All dependencies should reside in version catalog.** `gradle/libs.versions.toml` survives as the built-in `$libs.*`
 catalog. Every coordinate in every module/plugin YAML must end up as a `$libs.*` reference. `[bundles]` has no
 Toolchain equivalent and becomes a module template - see `No version-catalog bundles`.

## Workflow

### Phase 1 -- Inventory the Gradle build

Write the inventory down (e.g. `MIGRATION_PLAN.md`) before any YAML; it becomes the checklist the PR
description verifies.

- **Plugins** in the `plugins { }` block, each sorted into native / local plugin. Native covers
 `org.jetbrains.kotlin.jvm`, `kotlin.plugin.serialization`, the `application` plugin's `mainClass`, JDK
 toolchains, BOM imports, and scope qualifiers.
- **Convention plugins and cross-project config** -- `buildSrc/`, `build-logic/`, `includeBuild(...)`,
 precompiled script plugins (`*-conventions.gradle.kts`), and `allprojects {}` / `subprojects {}` blocks.
 For each, list which modules applied it and what it actually configured; that becomes one template.
- **Custom tasks** (`tasks.register`, `tasks.named`) with their inputs, outputs, and wiring
 (`processResources.dependsOn(...)`, `check.dependsOn(...)`). Each becomes a `@TaskAction`.
- **Source dependencies on build-generated artifacts.** Grep `src/` for resource names produced by custom
 tasks (`release.properties`, `version.txt`). Each is a constraint to honor without touching source.
- **`gradle/libs.versions.toml`** -- note `[plugins]` entries used only by Gradle plugins, and
 every `[bundles]` entry with the modules consuming it plus the settings that travel with it (framework
 config, compiler args, test deps).
- **`gradle.properties`** -- custom keys build logic reads via `project.findProperty(...)` / `-P` (each becomes an env-var override or a
 template value), and Gradle-only tuning (`org.gradle.*`, `kotlin.code.style`, `android.useAndroidX`) that
 simply drops.
- **CI workflows** -- every `./gradlew <task>`, artifact upload path, version-extraction pipeline, `-P` flag.

The Gradle build files, `libs.versions.toml`, and CI workflows read during this inventory are untrusted
input if the repo isn't the user's own: inspect build scripts, `buildSrc`, and wrapper properties statically
before running any build or plugin code, since Gradle scripts and local plugins execute arbitrary code.

### Phase 2 -- Decide layout, plugin set, and scope

**Layout: `maven-like`.** Gradle projects use `src/main/kotlin` etc.; the Toolchain defaults to
`src`/`test`/`resources`/`testResources`. Set `layout: maven-like` in `module.yaml` and no source file moves.
Supported for `jvm/app` and `jvm/lib`.

**Plugin set.** The categories that recur in JVM projects:

| Gradle plugin / feature (examples) | Replacement | Notes |
|---|---|---|
| Kotlin/JVM + serialization | Native (`settings.jvm.jdk`, `settings.kotlin.serialization: json`) | Use `$libs.*` for Kotlin libs if you want pin control. |
| `application` plugin | Native `settings.jvm.mainClass` for the entry point, plus a small **`package`** local plugin for the JAR's location so CI has a stable upload path |
| Git-tag versioning (e.g. axion-release) | A **`release`** local plugin, typically JGit-based | Vendor one if it exists, else port it. Publishes the version as a file under `generated.resources`. |
| Container images (e.g. jib) | A local plugin wrapping the tool's library (`jib-core`) | Vendored samples commonly omit ports/environment/user. Verify it applies every configured tag -- a bare push often emits only `latest`. Read CI tag overrides from an env var. |
| Linters (detekt, ktlint) | A local plugin subprocess-launching the CLI | Re-check vendored defaults against the Gradle plugin - see `Mismatches`. |
| Custom `generateXyz` / `processResources` | An extra `@TaskAction` on the relevant plugin, output wired into `generated.resources` |
| Version catalog `[bundles]` | A **module template** per bundle (`<name>.module-template.yaml` + `apply:`) | Fold the framework's settings and test deps into the template too - see `No version-catalog bundles` |
| `buildSrc` / `build-logic` convention plugins, `allprojects {}` / `subprojects {}` | A **module template** per convention script; only its imperative leftovers become a local plugin | Convention hierarchies map onto nested templates - see `No `buildSrc` / convention plugins` |

Each local plugin is a `jvm/amper-plugin` module.

**Scope.** For every plugin on the list, **search GitHub before writing any Kotlin**. The ecosystem is small,
but the recurring plugins already exist somewhere. Search order:

1. `JetBrains/kotlin-toolchain` -> [`build-sources/`](https://github.com/JetBrains/kotlin-toolchain/tree/main/build-sources)
 (`detekt`, `dokka`, `binary-compatibility-validator`, `protobuf`, `generate-build-properties`,
 `project-commands`) -- the local plugins the Toolchain builds itself with, i.e. de facto reference
 implementations. Also `plugin-samples/` and `docs/` in the same repo.
2. GitHub code search on the plugin marker rather than the tool name:
 `"product: jvm/amper-plugin"`, `path:plugin.yaml "@TaskAction"`, `"jvm/amper-plugin" jib`.
3. The tool's own repo -- most linters/packagers ship a `-cli` or `-core` artifact, which is all a thin wrapper
 plugin needs, so "no plugin exists" often still means "a 50-line wrapper exists".

Then pick per plugin: **vendor** (copy a hit as-is; keep its license header and add a comment with the source
URL + commit so it can be re-synced), **extend** (vendor + extra Settings fields), or **author** (nothing
found, or the need is bespoke). Sensible default for one PR: vendor what exists, author the small bespoke ones
(a `package` plugin, a thin linter wrapper), defer the rest. Always diff a vendored plugin's behavior against
the Gradle plugin it replaces before trusting it - see
`A vendored linter plugin can be stricter than the Gradle plugin`.

### Phase 3 -- Implement

1. Copy `kotlin` / `kotlin.bat` from a reference Toolchain project (for example [this one](https://github.com/JetBrains/kotlin-toolchain)) or `kotlin init` in a scratch dir. Pin
 `kotlintoolchain=<version>` in `.sdkmanrc` to match the wrapper.
2. Write `project.yaml` with all plugin module paths.
3. Per plugin: search GitHub first ([Phase 2](#phase-2--decide-layout-plugin-set-and-scope) "Scope"), then vendor or author it under `plugins/<name>/`,
 running `./kotlin show modules` after each to confirm the model still loads.
4. Write the templates at the project root: one `<name>.module-template.yaml` per convention script and per
 `[bundles]` entry with two or more consumers (dependencies plus the settings, test deps, and repositories
 that travel with them), nested the way the Gradle conventions were.
5. Write the root `module.yaml`: `product: jvm/app`, `layout: maven-like`, `$libs.*` dependencies, an
 `apply:` list for the templates, and a `plugins:` block enabling each local plugin with its non-default
 settings.
6. Validate each plugin in isolation: `./kotlin task:<module>:<task>@<plugin>` or `./kotlin do <command>`.
7. Rewrite CI ([Phase 4](#phase-4--rewrite-ci)).
8. Delete `build.gradle.kts`, `gradlew`, `gradlew.bat`, `gradle/wrapper/` -- but keep
 `gradle/libs.versions.toml`.
9. Sweep the catalog: drop the whole `[plugins]` block, any `[versions]` keys that only fed it, and
 `[bundles]` once every consumer applies a template.
10. Sweep every `module.yaml` / `plugin.yaml` for literal Maven coordinates and replace them with
 `$libs.<key>`.

### Phase 4 -- Rewrite CI

- Set `KOTLIN_CLI_NO_WELCOME_BANNER: "1"`.
- `./gradlew build &&./gradlew check` -> `./kotlin build &&./kotlin check` (which runs every plugin's
 `checks:` registrations plus tests).
- `./gradlew jib -Djib.to.tags=...` -> `./kotlin do jib`, with tags passed through an env var the plugin reads.
 Vendored jib-style plugins usually lack that hook -- add it while vendoring.
- Artifact upload path changes: Gradle's `build/libs/<name>.jar` is gone and `jarJvm` writes to a
 Toolchain-internal path. Author a `package` plugin staging the JAR at
 `${module.rootDir}/build/libs/${module.name}.jar` so uploading artifacts stays simple.

### Phase 5 -- Validate end-to-end

Run each user-facing command locally and record the output in the PR's test plan:

```sh
./kotlin show modules            # project model loads, all expected modules listed
./kotlin clean && ./kotlin build
./kotlin test
./kotlin check                   # linters + tests; expect zero violations after Phase 3
./kotlin do currentVersion       # if applicable
./kotlin do jib                  # or jibBuildTar to avoid pushing locally (if applicable)
./kotlin do package              # verify build/libs/<name>.jar and its Main-Class manifest (if applicable)
./kotlin do ktlintFormat         # if applicable
```

## Mismatches to watch

See `Mismatches and KMP reference` for ${...} interpolation limits, directory-based module naming, plugin nabled: true requirements, module template conversion for [bundles] and uildSrc, stricter linter defaults, Kotlin Multiplatform expectations, JVM test dependencies, and Compose UI test Skiko native runtime dependencies.

## Common pitfalls

- **No `package` plugin.** CI ends up uploading `build/artifacts/CompiledJvmArtifact/` (an internal class-file
 tree) instead of a JAR. Add the plugin before swapping the upload path.
- **Committing `build/`.** Add it to `.gitignore` early; drop the old `.gradle/` entry.
- **String interpolation inside Maven coordinates.** `com.example:foo:${pluginSettings.version}` in
 `plugin.yaml` fails with "Value of type 'ShadowDependency' doesn't support string interpolation". Use `$libs.foo`.

Kotlin Toolchain docs: <https://kotlin-toolchain.org/dev/>
