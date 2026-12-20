---
name: kotlin-libraries-and-kmp
description: >-
  Scaffold, publish, migrate, and build UI for Kotlin and Kotlin Multiplatform
  (KMP) libraries: production OSS bootup (build-logic conventions, explicitApi,
  binary-compatibility-validator, ktlint, kotest, Dokka, standalone consumer
  integration tests), Maven Central publishing via Vanniktech with GPG signing and
  GitHub Secrets, kotlinx.collections.immutable 0.5.x participial migrations
  (KEEP-0459), and IntelliJ Kotlin UI DSL v2 forms (com.intellij.ui.dsl.builder).
  USE FOR: bootstrapping KMP libraries, Maven Central releases, persistent
  collection upgrades, and BoundConfigurable/DialogWrapper forms. DO NOT USE FOR:
  K2 compiler plugin authoring, Gradle-to-Toolchain conversion, or Kotlin/Native
  iOS build performance audits.
license: MIT
compatibility: Kotlin 2.x KMP/JVM libraries, Gradle convention builds, IntelliJ UI DSL v2; static templates, scripts, and original skeletons.
metadata:
  style: tech
---

# Kotlin Libraries, KMP Publishing, Persistent Collections & UI DSL v2

This skill unifies four Kotlin library and UI engineering capabilities:
production-grade Kotlin/KMP library bootstrapping (`build-logic`, `explicitApi`, BCV,
ktlint, Dokka, integration tests), Maven Central publishing via Vanniktech + GPG +
GitHub Actions, compiler-driven `kotlinx.collections.immutable` 0.5.x migrations
(KEEP-0459), and IntelliJ Kotlin UI DSL v2 forms (`com.intellij.ui.dsl.builder`).

## How to use this skill

1. Identify the workflow matching your task:
   - **Library bootup**: scaffold a `standard`, `full`, or `jvm` library using
     `scripts/scaffold.sh` and verify via `scripts/verify.sh`.
   - **Maven Central publishing**: add Vanniktech convention plugin, CI workflows, and
     GPG/Portal secrets via `scripts/setup-publish.sh` and `scripts/setup-secrets.sh`.
   - **Persistent collections migration**: bump `kotlinx.collections.immutable` to
     latest `0.5.x` and migrate call sites and custom implementers strictly from
     compiler deprecation warnings.
   - **IntelliJ UI DSL v2**: build dialogs and `BoundConfigurable` pages using
     `com.intellij.ui.dsl.builder` (never legacy removed v1 `com.intellij.ui.layout`).
2. Read the **Core invariants** below before editing convention plugins, publishing
   workflows, persistent collection call sites, or IntelliJ forms.
3. Open only the matching reference file from the **Capability index**.
4. Inspect `examples/` for minimal original KMP library, immutable collection, and
   UI DSL v2 skeletons.
5. Walk the **Pre-flight checklist** before declaring work complete.

Execute bundled scripts (`scripts/scaffold.sh`, `scripts/verify.sh`,
`scripts/setup-publish.sh`, `scripts/setup-secrets.sh`) as-is rather than rewriting
them inline.

## Boundaries and verification discipline

- **Static-only examples**: Files under `examples/` are illustrative source subsets,
  not buildable Gradle projects. Do not claim compilation, publishing, or IDE UI
  verification without running them in the target project.
- **Secrets never enter chat or repo**: Generate and upload GPG keys and Sonatype
  Central Portal tokens through the interactive secret setup workflow or CI secrets
  store -- never commit passphrases or armored private keys.
- **UI DSL v1 removed**: Never write against removed `com.intellij.ui.layout` builder
  APIs (`LayoutBuilder`, `CellBuilder`, `PropertyBinding`, `noteRow`, `titledRow`).

## Mental model -- six invariants you must hold

1. **Explicit API and binary compatibility from day one.** Enable `explicitApi()` and
   commit Binary Compatibility Validator (`api/`) dumps alongside source changes.
   Separate experimental and internal opt-in annotations clearly.
2. **Independent Kotlin/KSP2 alignment.** When changing the catalog Kotlin version
   during bootup, pass a matching `--ksp-version` explicitly -- KSP2 versions
   independently from Kotlin.
3. **Single version SSoT for Maven Central.** Derive `artifactId` from project path
   (do not hardcode `coordinates(...)`), skip signing for `publishToMavenLocal`, and
   validate tag-to-version match and non-SNAPSHOT status in release CI.
4. **Compiler-driven `kotlinx.collections.immutable` 0.5.x renames.** Never run blind
   find/replace across `add`/`remove`/`put`/`clear` -- the same names exist on
   mutating `Mutable*` and `.Builder` types. Migrate strictly from compiler warnings
   on `Persistent*` receivers, and delegate deprecated overrides on custom
   implementers to participial siblings (`adding`, `removingAt`, `putting`, `cleared`).
5. **Accessible, bound Kotlin UI DSL v2 forms.** Attach labels via `row("Label:")` or
   `Cell.label(...)` (for spacing, mnemonics, `labelFor`, and accessibility), pull
   user-visible text from message bundles, group radio buttons with `buttonsGroup { }`,
   and use `listCellRenderer` / `textListCellRenderer` instead of hand-rolled Swing
   renderers.
6. **EDT-only UI construction and lightweight input validation.** Construct
   `DialogPanel` on the EDT with zero service/I/O work inside `panel { }`. Reserve
   `validationOnInput` for impossible characters/ranges and put emptiness or expensive
   checks inside `validationOnApply`.

## Capability index

### KMP Library Bootup (`references/01_bootup/`)

- [workflow.md](references/01_bootup/workflow.md): Input confirmation, target presets
  (`standard`, `full`, `jvm`), `scaffold.sh` and `verify.sh` steps, and follow-up.
- [targets.md](references/01_bootup/targets.md): Target preset trade-offs and Apple
  target activation rules.
- [compatibility-floor.md](references/01_bootup/compatibility-floor.md): Kotlin
  compatibility floor and KMP JS/Wasm constraints.
- [techniques.md](references/01_bootup/techniques.md): Design rationale for generated
  conventions, BCV, lint, Dokka, and standalone integration tests.
- [extensions.md](references/01_bootup/extensions.md): Known limits and optional
  extensions (Compose, Kover, Konsist).

### Maven Central Publishing (`references/02_maven_central_publish/`)

- [workflow.md](references/02_maven_central_publish/workflow.md): Six-step Vanniktech
  convention setup, local verification, secrets setup, and release publishing.
- [convention-options.md](references/02_maven_central_publish/convention-options.md):
  Dokka javadocs, `languageVersion` floor, and signing options.
- [gpg-setup.md](references/02_maven_central_publish/gpg-setup.md) |
  [github-secrets.md](references/02_maven_central_publish/github-secrets.md)
- [release-flow.md](references/02_maven_central_publish/release-flow.md) |
  [troubleshooting.md](references/02_maven_central_publish/troubleshooting.md)

### Persistent Collections (`references/03_immutable_collections/`)

- [migration-0.5x.md](references/03_immutable_collections/migration-0.5x.md):
  Complete KEEP-0459 participial rename guide, `Persistent*` vs `Builder` safety rules,
  Java `-Xlint:deprecation` check, and custom implementer delegation pattern.

### IntelliJ Kotlin UI DSL v2 (`references/04_intellij_ui_dsl/`)

- [ui-dsl-v2-guide.md](references/04_intellij_ui_dsl/ui-dsl-v2-guide.md): Rows, labels,
  `RowLayout`, component factories, groups, `buttonsGroup`, sizing/gaps, data binding,
  `validationOnInput`/`validationOnApply`, `visibleIf`/`enabledIf`, `listCellRenderer`,
  `BoundConfigurable`, and hard rules.

## Common replacement table

| Preferred baseline | Avoid |
| --- | --- |
| `explicitApi()` + committed `api/` BCV dumps | Implicit public API drift |
| Vanniktech convention deriving `artifactId` | Duplicated manual `coordinates(...)` blocks |
| `adding` / `removingAt` / `putting` / `cleared` (0.5.x) | Blind regex rename touching `Mutable*` / `.Builder` |
| `com.intellij.ui.dsl.builder.panel { }` | Removed v1 `com.intellij.ui.layout` builders |
| `buttonsGroup { }` + `listCellRenderer` | Raw `javax.swing.ButtonGroup` / manual renderer |
| `validationOnApply` for empty required fields | Flagging empty required fields on every keystroke |

## Pre-flight checklist before declaring work done

- [ ] KMP library enables `explicitApi()`, commits `api/` BCV dumps, and passes
      `publishToMavenLocal` with POM, JAR, sources, and javadoc artifacts.
- [ ] Maven Central CI verifies non-SNAPSHOT release tag matches version SSoT and uses
      the 5 repository secrets (`MAVEN_CENTRAL_USERNAME`, `MAVEN_CENTRAL_PASSWORD`,
      `SIGNING_KEY_ID`, `SIGNING_PASSWORD`, `GPG_KEY_CONTENTS`).
- [ ] `kotlinx.collections.immutable` 0.5.x migration compiles cleanly with zero
      remaining library deprecation warnings and intact `Mutable*`/`.Builder` calls.
- [ ] Custom `Persistent*` implementers delegate deprecated overrides to participial
      methods (`@Suppress("OVERRIDE_DEPRECATION")`).
- [ ] IntelliJ UI DSL v2 forms use message bundles, `row("Label:")`, `buttonsGroup`,
      `validationOnApply` for emptiness checks, and zero I/O inside `panel { }`.
- [ ] For Kotlin/Native iOS compilation or linking slowdowns, invoke the companion
      native build performance gate scanner.

## Conventions used across this skill

- "BCV" = Kotlin Binary Compatibility Validator (`apiDump` / `apiCheck`).
- "SSoT" = single source of truth (`gradle/libs.versions.toml` or `gradle.properties`).
- "KMP" = Kotlin Multiplatform.
- Target presets: `standard` (android/jvm/js/wasmJs/iOS), `full`, and `jvm`.

## Where to look inside this skill

- `references/` -- bootup, Maven Central publishing, immutable collections 0.5.x, and
  Kotlin UI DSL v2 guides.
- `scripts/` -- `scaffold.sh`, `verify.sh`, `setup-publish.sh`, `setup-secrets.sh`.
- `assets/project/` -- source template bundle consumed by `scripts/scaffold.sh`.
- `examples/kmp_explicit_api_library/` -- KMP `explicitApi` API surface, opt-in
  annotations, and publish convention skeleton.
- `examples/immutable_collections_05x/` -- 0.5.x participial usage and custom
  `PersistentList` delegation skeleton.
- `examples/intellij_ui_dsl_v2/` -- `BoundConfigurable` settings form with data
  binding, `buttonsGroup`, and `validationOnInput`/`validationOnApply`.
