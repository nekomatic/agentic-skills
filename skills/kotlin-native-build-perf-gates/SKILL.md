---
name: kotlin-native-build-perf-gates
description: >-
  Diagnose and speed up Kotlin/Native iOS compilation and linking in Kotlin
  Multiplatform projects (linkDebug*/linkRelease*, XCFramework, toolchain caching,
  transitiveExport, KSP). USE FOR: slow KMP iOS builds, ~/.konan cache misses,
  configuration cache setup, and local-vs-CI native build performance tuning. DO
  NOT USE FOR: JVM Gradle audits, Maven Central publishing, or IntelliJ plugin
  development.
license: MIT
allowed-tools: Read Bash
compatibility: Kotlin Multiplatform projects targeting iOS/Native with Gradle; read-only bash audit script.
metadata:
  style: gates
---

# Kotlin/Native Build Performance Gates

Turn "the iOS build is slow" into a measured diagnosis and a small set of safe fixes.
Two rules apply throughout:

1. Never trade away required release behavior. A faster local loop must not change
   what CI publishes.
2. Measure before and after with the same command and build state. An unmeasured fix
   is a guess.

## Step 0: Classify the slow scenario

Establish four facts before editing anything: **where** (local or CI), **what** (debug
feedback loop or release/distribution artifact), **state** (first build, clean, warm,
or no-op), and **phase** (which tasks dominate the log).

| Symptom in the build log | Likely cause | Read |
| --- | --- | --- |
| `linkRelease*` or `*ReleaseXCFramework` tasks in a local dev loop | Building distribution artifacts locally | [artifacts-and-targets.md](references/artifacts-and-targets.md) |
| Kotlin/Native compiler distribution downloaded on every CI run | `~/.konan` not preserved across runs | [caching-and-gradle.md](references/caching-and-gradle.md) |
| Long pause before the first task starts | Configuration phase without configuration cache | [caching-and-gradle.md](references/caching-and-gradle.md) |
| All iOS targets build when only one simulator is needed | Broad task or unused targets | [artifacts-and-targets.md](references/artifacts-and-targets.md) |
| `ksp*` tasks ahead of `compileKotlinIos*` | Generated-code work on the native path | [exports-and-generated-code.md](references/exports-and-generated-code.md) |
| Small edit recompiles and relinks everything | Disabled compiler caches or incrementality | [caching-and-gradle.md](references/caching-and-gradle.md), [experimental.md](references/experimental.md) |
| Machine overloaded while several `link*` tasks run at once | Parallel native linking | [caching-and-gradle.md](references/caching-and-gradle.md) |

## Step 1: Audit and measure

1. Run the read-only static audit from the project root:

   ```bash
   scripts/audit-native-build.sh /path/to/project
   ```

   Inspect every `file:line` finding (disabled caches, broad local tasks,
   `transitiveExport`, broad KSP config, missing CI `.konan` cache) against project
   policy.
2. Optimize the exact command the developer or CI waits for.
3. Measure warm runs (second run onward) using `kotlin.build.report.output=file`,
   `--scan`, or `--profile`.
4. If no macOS/Xcode host is available, analyze logs or checked-in metrics statically
   and state that explicitly.

## Step 2: Fix in safe order

1. **Restore healthy defaults**: remove cache workarounds, enable Gradle build and
   configuration caches, keep `~/.konan` warm in CI ([references/caching-and-gradle.md](references/caching-and-gradle.md)).
2. **Build only what the loop needs**: target a single debug simulator task locally
   while keeping release XCFrameworks in CI ([references/artifacts-and-targets.md](references/artifacts-and-targets.md)).
3. **Cut export and generated-code cost**: drop `transitiveExport`, narrow
   `export(...)`, and scope KSP to native compilations that need it
   ([references/exports-and-generated-code.md](references/exports-and-generated-code.md)).
4. **Experimental switches last, with explicit agreement**
   ([references/experimental.md](references/experimental.md)).

## Verify

- [ ] Re-run baseline command comparing warm build against warm build.
- [ ] Second run with configuration cache reports cache reuse.
- [ ] Local dev log excludes `linkRelease*` and `*ReleaseXCFramework`.
- [ ] CI still produces every required release artifact unchanged.
- [ ] `scripts/audit-native-build.sh` shows no unaccepted findings.

## Bundled resources

- Static audit script: [scripts/audit-native-build.sh](scripts/audit-native-build.sh)
- Reference guides: `references/artifacts-and-targets.md`, `references/caching-and-gradle.md`, `references/exports-and-generated-code.md`, `references/experimental.md`
- Evaluation criteria: [evals/EVALUATION.md](evals/EVALUATION.md)
