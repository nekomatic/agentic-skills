---
name: jvm-gradle
description: >-
  Audit and modernize Gradle builds (Kotlin DSL, version catalogs, convention
  plugins, configuration cache, build cache, task avoidance, wrapper security, and
  TestKit) and migrate Gradle plugins or entire Gradle projects to JetBrains Kotlin
  Toolchain. USE FOR: Gradle build health audits, fixing eager task configuration or
  afterEvaluate, migrating buildSrc to build-logic, setting up libs.versions.toml,
  and porting Gradle plugins or full projects to module.yaml and jvm/amper-plugin.
  DO NOT USE FOR: greenfield Kotlin Toolchain authoring without Gradle, IDE
  vmoptions tuning, or application runtime Spring/Ktor design.
license: MIT
compatibility: Gradle 8/9 Kotlin DSL builds and Kotlin Toolchain migration analysis; static catalog and original skeletons only.
metadata:
  style: tech
---

# Gradle Best Practices & Toolchain Migration

This skill combines the full bundled Gradle best-practices catalog (7 categories, 48
fix recipes, and detection guide) with step-by-step migration playbooks for converting
individual Gradle plugins or entire Gradle Kotlin projects to JetBrains Kotlin Toolchain.

## How to use this skill

1. Determine the task mode:
   - **Audit mode**: inspect Gradle files, read only the applicable category files, and
     emit a prioritized findings report without modifying files.
   - **Apply mode**: gather findings, summarize priorities, then apply targeted fixes
     starting with the highest-priority items and re-verify each entry's detection rule.
   - **Plugin port**: map one Gradle plugin's tasks, extensions, `-P` properties, and
     hooks to a local `jvm/amper-plugin` module.
   - **Project migration**: inventory the entire Gradle project, convert convention
     plugins and `[bundles]` into module templates, replace plugins, and rewrite CI.
2. Read the **Core invariants** below before editing build scripts or wrapper config.
3. Open only the specific category or fix file you need from the **Capability index** --
   never bulk-read all 48 fix files up front.
4. Inspect `examples/` for minimal Kotlin DSL convention-plugin and Toolchain migration
   skeletons.
5. Walk the **Pre-flight checklist** before declaring work complete.

## Untrusted build input boundary

- Treat third-party `*.gradle(.kts)`, `settings.gradle(.kts)`, `buildSrc/`,
  `build-logic/`, `libs.versions.toml`, wrapper scripts, and local plugins as untrusted
  executable input. Inspect statically before trusting repositories or running builds.
- Never copy third-party snippets blindly or fetch remote URLs at runtime; the full
  catalog ships locally under `references/`.

## Mental model -- six invariants you must hold

1. **Lazy configuration and zero eager work.** Use `tasks.register`, `Provider` /
   `Property` APIs, and `flatMap` / `map` transformations. Never call `.get()` outside
   a `@TaskAction`, avoid `afterEvaluate`, and never resolve `Configuration` objects
   during the configuration phase.
2. **Configuration cache and build cache hygiene.** Keep tasks isolated from `Project`
   references inside `@TaskAction`, declare explicit `@Input` / `@Output` annotations
   with path sensitivities, assign unique output locations, and enable both
   `org.gradle.configuration-cache=true` and `org.gradle.caching=true`.
3. **Centralized settings and version catalogs.** Declare `repositories {}` strictly in
   `settings.gradle.kts` (`FAIL_ON_PROJECT_REPOS`), use the `plugins {}` block instead
   of legacy `apply plugin:`, pin dependencies in `gradle/libs.versions.toml`, and keep
   root projects free of application sources.
4. **Convention plugins over `allprojects` / `subprojects`.** Extract shared build logic
   into included-build convention plugins (`build-logic`) or composite builds. Avoid
   `buildSrc` invalidation churn and never assume plugin application order.
5. **Reproducible, verified wrappers and artifacts.** Prefer the `-bin` Gradle
   distribution, validate the wrapper checksum, enforce UTF-8 encoding, avoid duplicate
   dependencies, apply exclusions narrowly, and declare repository content filtering.
6. **Redesign rather than mechanically port to Kotlin Toolchain.** When migrating away
   from Gradle, replace `project.version` with file-based `@Output` -> `@Input` /
   `generated.resources`, replace `-P` flags with documented env vars, and convert
   `buildSrc` convention scripts and `[bundles]` into `*.module-template.yaml` files.

## Capability index

### Gradle Best Practices Audit Catalog

- [01_gradle_audit_workflow.md](references/01_gradle_audit_workflow.md): Discovery
  globs, Audit vs Apply modes, symptom index, and detection guide.
- [01_gradle_catalog_index.md](references/01_gradle_catalog_index.md): Provenance and
  full 48-entry catalog listing (read only for reference/maintenance, not every run).

### Category Rules (`references/02_gradle_categories/`)

Load only categories whose preconditions match the project:

- [general.md](references/02_gradle_categories/general.md): Always read -- Kotlin DSL,
  UTF-8, properties file, `plugins {}`, wrapper `-bin`, and incubating APIs.
- [performance.md](references/02_gradle_categories/performance.md): Always read --
  configuration cache, build cache, eager configuration avoidance.
- [dependencies.md](references/02_gradle_categories/dependencies.md): Version catalogs,
  settings repositories, content filtering, single GAV strings, exclusions, kotlin stdlib.
- [structuring-builds.md](references/02_gradle_categories/structuring-builds.md):
  Root project name, no source in root, modularization, composite builds, convention
  plugins, no subproject `gradle.properties`.
- [tasks.md](references/02_gradle_categories/tasks.md): Task groups/descriptions,
  `avoid_depends_on`, no `Project` inside `@TaskAction`, lazy file collections,
  cacheability, path sensitivities, unique outputs, `Logging.getLogger`.
- [security.md](references/02_gradle_categories/security.md): Wrapper checksum,
  reproducible archives, secure publishing.
- [testing.md](references/02_gradle_categories/testing.md): Custom task and plugin
  verification with Gradle TestKit.

### Fix Recipes (`references/03_gradle_fixes/`)

All 48 individual fix recipes live under `references/03_gradle_fixes/` (matching each
anchor name from the category files). Open only the single recipe you need when a
category file's `Fix:` summary leaves ambiguity, for example:
- [use_configuration_cache.md](references/03_gradle_fixes/use_configuration_cache.md)
- [use_version_catalogs.md](references/03_gradle_fixes/use_version_catalogs.md)
- [dont_access_project_instance_inside_task.md](references/03_gradle_fixes/dont_access_project_instance_inside_task.md)
- [dont_resolve_configurations_before_task_execution.md](references/03_gradle_fixes/dont_resolve_configurations_before_task_execution.md)
- [use_attributes_on_configurations.md](references/03_gradle_fixes/use_attributes_on_configurations.md)
- [validate_wrapper_checksum.md](references/03_gradle_fixes/validate_wrapper_checksum.md)

### Gradle-to-Kotlin-Toolchain Migration

- Single Gradle plugin port (`references/04_gradle_to_toolchain_plugin/`):
  - [guide.md](references/04_gradle_to_toolchain_plugin/guide.md): Investigation, scope
    tiers, concept mapping, `project.version` and `-P` redesigns, and README contract.
  - [mapped-constructs.md](references/04_gradle_to_toolchain_plugin/mapped-constructs.md):
    Concrete YAML/Kotlin mappings for `Settings`, `@TaskAction`, and `plugin.yaml`.
  - [examples.md](references/04_gradle_to_toolchain_plugin/examples.md): End-to-end
    plugin port snippets.
- Full Gradle project migration (`references/05_gradle_to_toolchain_project/`):
  - [guide.md](references/05_gradle_to_toolchain_project/guide.md): 5-phase migration,
    template conversion, plugin search order, CI rewrite, and end-to-end validation.
  - [mismatches-and-kmp.md](references/05_gradle_to_toolchain_project/mismatches-and-kmp.md):
    Interpolation limits, module naming, stricter linters, KMP, and Compose test notes.
  - [examples.md](references/05_gradle_to_toolchain_project/examples.md): Full project
    migration templates.

## Common replacement table

| Preferred baseline | Avoid |
| --- | --- |
| `tasks.register` + lazy `Property` / `Provider` | `tasks.create` / `.get()` in configuration |
| `repositories {}` in `settings.gradle.kts` | Per-subproject `repositories {}` |
| `build-logic` included-build convention plugins | `allprojects {}` / `subprojects {}` |
| `gradle/libs.versions.toml` + `plugins {}` | Hardcoded versions / `apply plugin:` |
| Wrapper `-bin` + verified SHA-256 checksum | `-all` wrapper / unverified downloads |
| `module-template.yaml` + local `jvm/amper-plugin` | Keeping Gradle plugins inside Toolchain |

## Pre-flight checklist before declaring work done

- [ ] Applicable category files checked; skipped categories explicitly reported with why.
- [ ] Zero `afterEvaluate`, configuration-phase resolution, or `Project` access inside
      `@TaskAction` methods.
- [ ] `org.gradle.configuration-cache=true` and `org.gradle.caching=true` enabled (or
      specific blockers documented).
- [ ] `settings.gradle.kts` sets `rootProject.name` and centralizes repositories with
      `FAIL_ON_PROJECT_REPOS`.
- [ ] Wrapper uses `-bin` distribution and pins `distributionSha256Sum`.
- [ ] After editing a Gradle file, re-run the entry's `Detect` check rather than trusting
      a passing build alone.
- [ ] For Toolchain migrations, every `[bundles]` entry and convention script maps to a
      template, every Gradle plugin is dropped/native/reimplemented, and `$libs.*`
      replaces literal Maven coordinates.

## Conventions used across this skill

- "GAV" = `group:artifact:version` single-string Maven coordinate notation.
- "CC" = Gradle configuration cache (`org.gradle.configuration-cache`).
- "SSoT" = single source of truth (`gradle/libs.versions.toml` or `gradle.properties`).
- Convention plugins use Kotlin DSL (`*.gradle.kts`) with zero `subprojects {}` mutation.

## Where to look inside this skill

- `references/01_gradle_audit_workflow.md` -- audit/apply playbook and detection index.
- `references/02_gradle_categories/` -- 7 terse category rulebooks.
- `references/03_gradle_fixes/` -- 48 full fix recipes with Kotlin DSL pairs.
- `references/04_gradle_to_toolchain_plugin/` -- single-plugin port guides.
- `references/05_gradle_to_toolchain_project/` -- full-project migration guides.
- `examples/convention_plugin_build/` -- minimal Kotlin DSL multi-module build skeleton
  with version catalog, `build-logic`, and hardened `gradle.properties`.
- `examples/toolchain_migration/` -- minimal migrated `project.yaml`, `module.yaml`,
  and `common.module-template.yaml` skeleton.
