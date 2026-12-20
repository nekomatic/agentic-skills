---
name: kotlin-compiler-plugins
description: >-
  Design, scaffold, test, and maintain Kotlin K2 compiler plugins (FIR and IR
  extensions, AutoService/KSP registration, KotlinCompilerPluginSupportPlugin Gradle
  wrappers, kctfork and TestKit tests, multi-Kotlin version compat modules or source-
  set separation, SSOT CI matrices, and reflection shims) plus deterministic KMP
  Tuple0-TupleN code generation. USE FOR: choosing FIR vs IR extension points,
  scaffolding compiler-plugin modules, maintaining multi-version Kotlin support, and
  generating type-safe Tuple/awaitAllCatching/KSerializer utilities. DO NOT USE FOR:
  C# Roslyn analyzers, general Kotlin app builds, or Maven Central publishing setup.
license: MIT
compatibility: Kotlin 2.x K2 compiler (FIR/IR), Gradle JVM 21, Python 3 stdlib for bundled tuple generator; static references and scripts only.
metadata:
  style: tech
---

# Kotlin Compiler Plugins (K2 FIR/IR) & Tuple Utilities

This skill unifies Kotlin compiler plugin precedent research (30+ real-world K1/K2
plugins), multi-version Kotlin compatibility engineering (compat module SPI layers,
source-set separation, capability flags, reflection shims, SSOT CI matrices), full
K2 compiler-plugin project scaffolding, and deterministic KMP `Tuple0`-`TupleN`
utility generation.

## How to use this skill

1. Classify the task into one of four workflows:
   - **Research / Design**: choose FIR vs IR extension points and compare real-world
     precedents before writing compiler code.
   - **Scaffold**: generate a multi-module K2 compiler plugin project (`buildSrc`,
     `compiler-plugin`, `gradle-plugin`, `runtime`, `integration-test`) via
     `scripts/scaffold.sh`.
   - **Multi-version maintenance**: add or remove a supported Kotlin version using
     compat modules (`ServiceLoader` + ShadowJar) or source-set separation driven by
     an SSOT version list.
   - **Tuple utility generation**: run `scripts/generate.py` to emit `Tuple0`-`TupleN`
     data classes, `kotlinx.serialization` serializers, `awaitAll`,
     `awaitAllCatching`, `Result` combinators, and `allNotNullOrNull` helpers.
2. Read the **Core invariants** below before modifying registrars, Gradle wrappers, or
   version matrices.
3. Open only the single matching reference file from the **Capability index**.
4. Inspect `examples/` for minimal original K2 FIR/IR and Tuple wiring skeletons.
5. Walk the **Pre-flight checklist** before declaring work complete.

Run bundled scripts (`scripts/scaffold.sh`, `scripts/generate.py`, and
`assets/scripts/*`) as-is rather than rewriting them inline.

## Boundaries and verification discipline

- **Static-only examples**: Files under `examples/` are minimal original sketches,
  not buildable Gradle projects. Do not claim compilation, kctfork execution, or
  TestKit pass without running them in a host project.
- **Compiler API instability**: Kotlin compiler plugin APIs (`FIR`/`IR`) are unstable
  across minor Kotlin releases. Verify exact signatures against the pinned
  `kotlin-compiler-embeddable` version and test across every version in your SSOT
  matrix.
- **Version-range discipline**: Tandem releases (`plugin == Kotlin`) are simplest;
  independent multi-version releases require explicit compat boundaries and
  `mergeServiceFiles()` in ShadowJar.

## Mental model -- six invariants you must hold

1. **Declare in FIR, transform in IR.** Use FIR extensions
   (`FirDeclarationGenerationExtension`, `FirAdditionalCheckersExtension`) for symbols
   visible to user code, IDE resolution, and type checking. Use `IrGenerationExtension`
   for rewriting bodies, injecting calls, and generating runtime behavior.
2. **Match `pluginId` across every layer.** Keep `CommandLineProcessor.pluginId`,
   `CompilerPluginRegistrar.pluginId`, `KotlinCompilerPluginSupportPlugin
   .getCompilerPluginId()`, and Gradle configuration constants strictly identical.
3. **Register SPI services cleanly.** Use AutoService + KSP (or explicit
   `META-INF/services/` files) for `CommandLineProcessor`, `CompilerPluginRegistrar`,
   and `CompatContext` providers. When bundling compat modules with ShadowJar, enable
   `mergeServiceFiles()` so services do not overwrite each other.
4. **Drive CI matrices from a single SSOT.** Store supported Kotlin versions in
   `supported-kotlin-versions.txt`, keep CI `fail-fast: false`, and test published
   artifacts against standalone consumer builds (including `--absent` checks when
   verifying zero overhead for disabled plugins).
5. **Version compatibility needs explicit strategy.** Choose tandem versioning when
   possible; otherwise isolate K1/K2 breaks with source-set separation or isolate K2
   patch-level API churn with `CompatContext` modules + `ServiceLoader`, backed by
   capability flags and minimal reflection shims.
6. **Generate repetitive tuple code deterministically.** Never hand-write or trim
   hundreds of lines of `Tuple0`-`TupleN` Kotlin code. Invoke `scripts/generate.py`
   with `--package`, `--max`, `--out`, and `--parts`, and check preflight collisions.

## Capability index

### Precedents, Extension Points, and Patterns (`references/01_precedents_and_patterns/`)

- [overview.md](references/01_precedents_and_patterns/overview.md): Survey of real-
  world compiler plugins indexed by features and FIR/IR extension points.
- [patterns.md](references/01_precedents_and_patterns/patterns.md): Core compiler
  plugin design pattern taxonomy.
- [review-checklist.md](references/01_precedents_and_patterns/review-checklist.md):
  Compiler plugin review checklist covering registration and multi-version hygiene.
- [external-kitakkun-skills.md](references/01_precedents_and_patterns/external-kitakkun-skills.md):
  Topic map for external FIR/IR implementation guides.
- Deep-dive precedent profiles under `references/01_precedents_and_patterns/details/`:
  - [01-noarg-allopen-sam-with-receiver.md](references/01_precedents_and_patterns/details/01-noarg-allopen-sam-with-receiver.md)
  - [02-ksp-atomicfu.md](references/01_precedents_and_patterns/details/02-ksp-atomicfu.md)
  - [03-kotlinx-serialization.md](references/01_precedents_and_patterns/details/03-kotlinx-serialization.md)
  - [04-koin-anvil-metro-moshix-redacted.md](references/01_precedents_and_patterns/details/04-koin-anvil-metro-moshix-redacted.md)
  - [05-debuglog-zipline-arrow-kitakkun.md](references/01_precedents_and_patterns/details/05-debuglog-zipline-arrow-kitakkun.md)
  - [06-assign-jvm-abi-gen-dataframe-scripting.md](references/01_precedents_and_patterns/details/06-assign-jvm-abi-gen-dataframe-scripting.md)
  - [07-lombok-compose.md](references/01_precedents_and_patterns/details/07-lombok-compose.md)
  - [08-parcelize-power-assert-kapt-js-plain-objects.md](references/01_precedents_and_patterns/details/08-parcelize-power-assert-kapt-js-plain-objects.md)

### Multi-Version Compatibility (`references/02_multi_version_compat/`)

- [compat-module-setup.md](references/02_multi_version_compat/compat-module-setup.md):
  `CompatContext` SPI, delegation, and ShadowJar `mergeServiceFiles()`.
- [source-set-separation.md](references/02_multi_version_compat/source-set-separation.md):
  Gradle dynamic source-set switching across compiler eras.
- [multi-version-workflow.md](references/02_multi_version_compat/multi-version-workflow.md):
  Full workflow for adding or removing a supported Kotlin version.
- [ci-matrix.md](references/02_multi_version_compat/ci-matrix.md): SSOT-driven GitHub
  Actions matrix templates (`fail-fast: false`).
- [kotlin-tooling-version.md](references/02_multi_version_compat/kotlin-tooling-version.md):
  Comparing Stable, RC, Beta, and dev maturities.
- [version-gating.md](references/02_multi_version_compat/version-gating.md): Capability
  flags and self-skipping checks.
- [reflection-shim.md](references/02_multi_version_compat/reflection-shim.md): Absorbing
  narrow compiler API diffs with guarded reflection shims.
- [troubleshooting.md](references/02_multi_version_compat/troubleshooting.md) |
  [release-operations.md](references/02_multi_version_compat/release-operations.md)

### K2 Project Setup (`references/03_setup_pipeline/`)

- [plugin-registration.md](references/03_setup_pipeline/plugin-registration.md):
  `CommandLineProcessor`, `CompilerPluginRegistrar`, FIR, and IR registration.
- [gradle-plugin-impl.md](references/03_setup_pipeline/gradle-plugin-impl.md):
  `KotlinCompilerPluginSupportPlugin`, DSL extension, version guard, and BuildConfig.
- [testing-patterns.md](references/03_setup_pipeline/testing-patterns.md): `kctfork`
  unit tests, `ProjectBuilder`, and Gradle TestKit E2E tests.
- [multi-version-setup.md](references/03_setup_pipeline/multi-version-setup.md) |
  [publish-convention.md](references/03_setup_pipeline/publish-convention.md)

### Tuple Utility Generator (`references/04_tuple_generator/`)

- [usage-guide.md](references/04_tuple_generator/usage-guide.md): Generator CLI flags,
  exit codes, dependency additions, and confirmation options.
- Pattern guides: [tuple-to-list.md](references/04_tuple_generator/tuple-to-list.md),
  [tuple-serializer.md](references/04_tuple_generator/tuple-serializer.md),
  [await-all.md](references/04_tuple_generator/await-all.md),
  [await-all-catching.md](references/04_tuple_generator/await-all-catching.md),
  [tuple-result.md](references/04_tuple_generator/tuple-result.md),
  [all-not-null-or-null.md](references/04_tuple_generator/all-not-null-or-null.md).

## Common replacement table

| Preferred baseline | Avoid |
| --- | --- |
| FIR for visible symbols/checks + IR for body rewrites | Mutating IR to hide missing declarations from type checker |
| `supportsK2 = true` + K2 FIR/IR registrars | Legacy K1-only `ComponentRegistrar` |
| `CompatContext` SPI + ShadowJar `mergeServiceFiles()` | Duplicated full plugin forks per Kotlin minor version |
| SSOT `supported-kotlin-versions.txt` + `fail-fast: false` | Hardcoded drifting CI matrices |
| `scripts/generate.py` for `Tuple0`-`TupleN` | Hand-editing or truncating repetitive Tuple sources |

## Pre-flight checklist before declaring work done

- [ ] `pluginId` matches identically across CLI processor, compiler registrar, Gradle
      support plugin, and runtime constants.
- [ ] `CompilerPluginRegistrar.supportsK2` returns `true` and SPI service entries are
      generated (and merged if shaded).
- [ ] Kotlin version guard checks unsupported ranges clearly instead of crashing deep
      inside compiler resolution.
- [ ] Multi-version CI reads from `supported-kotlin-versions.txt` with
      `fail-fast: false`; `kctfork` and Compose compatibility maps match.
- [ ] Unit tests (`kctfork` + Kotest) and standalone consumer smoke tests pass across
      targeted Kotlin versions.
- [ ] Generated Tuple utilities include required dependencies
      (`kotlinx-serialization-json`, `kotlinx-coroutines-core`) only when selected.

## Conventions used across this skill

- "FIR" = Frontend Intermediate Representation (K2 type resolution & checkers).
- "IR" = Intermediate Representation (lowering & body transformation).
- "SSOT" = single source of truth (`supported-kotlin-versions.txt`).
- "kctfork" = maintained fork of Kotlin Compile Testing for in-process plugin tests.

## Where to look inside this skill

- `references/` -- precedents, multi-version compat, K2 setup, and Tuple guides.
- `scripts/scaffold.sh` -- multi-module K2 compiler plugin project scaffolder.
- `scripts/generate.py` + `scripts/tuple_templates.py` -- deterministic Tuple generator.
- `assets/scripts/` + `assets/workflows/` -- SSOT test harness, smoke test, and CI YAML.
- `examples/k2_fir_ir_plugin/` -- original K2 CLI/Registrar/FIR/IR/Gradle skeleton.
- `examples/tuple_usage/` -- original KMP Tuple pipeline usage sketch.
