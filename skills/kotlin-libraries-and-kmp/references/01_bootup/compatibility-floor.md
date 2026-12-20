# Compatibility Floor (Supporting Older Kotlin Consumers)

## What It Does

- Lowers `languageVersion` and `apiVersion` to the catalog's
 `kotlinLanguageVersion` (default `2.2`).
- Lowers `coreLibrariesVersion` to `kotlinCoreLibrariesVersion` (default
 `2.2.20`).
- Forces JS / Wasm configurations to resolve `kotlin-*` at the compiler version
 (`kotlin`) in `build-logic/src/main/kotlin/Targets.kt`.

## Why It Is Needed

By default, published metadata and the transitive `kotlin-stdlib` version match
the compiler version (`2.4`). Because the Kotlin compiler can read metadata from
at most one minor version ahead, consumers on Kotlin `2.2` would see every
library symbol fail with `Unresolved reference` (as reported in practice on
`katachi`).

## KMP Reality (JS / Wasm ABI Constraint)

`coreLibrariesVersion` applies project-wide. If lowered blindly in a KMP
project, JS / Wasm compilation fails with:

```
The Kotlin/Wasm standard library has the ABI version (2.2.0) that is not compatible
with the compiler's current ABI compatibility level (2.4).
```

The JS / Wasm stdlib is a klib and must match the compiler's ABI version to be
readable. Therefore, only JS / Wasm configurations (`js*` / `wasmJs*` /
`wasmWasi*` / `web*`) are substituted up to the compiler version during
resolution. The dependency declaration in the published Gradle Module Metadata
remains at the floor (`2.2.20`), so consumers resolve a stdlib matching their
own compiler.

## Minimum Version Seen by Consumers

| Consumer Target | Required Kotlin Version |
|---|---|
| JVM / Android | Floor (default `2.2`) or later |
| JS / Wasm / Native | Same or newer than the version used to build this library (default `2.4`), because Kotlin cannot read klibs produced by a newer compiler |

The README Setup section documents this requirement. Update the README whenever
you change the floor or `kotlin`.

## When Changing the Floor

1. Update `kotlinLanguageVersion` and `kotlinCoreLibrariesVersion` together in
 `gradle/libs.versions.toml`.
2. Fix any compile errors where code uses language features or stdlib APIs
 newer than the floor. For features that merely revert to preview status at
 the floor version (such as context parameters), you can add the matching `-X`
 flag (e.g. `-Xcontext-parameters`) to `freeCompilerArgs` instead of
 rewriting code (since this library still compiles with the newer compiler,
 the only effect is preview warnings).
3. Update the minimum Kotlin version documented in the README.

With the `jvm` preset (`--targets jvm`), there are no JS / Wasm targets, so the
floor applies cleanly as-is.

## Open Questions

- Whether flags such as `-Xklib-abi-compatibility-level` can lower the klib
 compatibility floor for JS / Wasm / Native consumers.
