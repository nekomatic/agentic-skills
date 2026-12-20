# Compiler Plugin Review Checklist

## K2 Support

- [ ] Uses `CompilerPluginRegistrar` (prerequisite for K2 support)
- [ ] Does not use K1-only `ComponentRegistrar`
- [ ] Sets `supportsK2 = true`
- [ ] Uses FIR extensions where frontend work is needed on K2
- [ ] Does not rely on K1-only extensions (`SyntheticResolveExtension`, `StorageComponentContainerContributor`, etc.)

## Pattern 1: FIR Declaration Generation + IR Body Generation

- [ ] Uses the two-stage flow: declarations (signatures) in FIR, bodies in IR
- [ ] Returns generated names properly from `getCallableNamesForClass` / `getNestedClassifiersNames`
- [ ] Uses matching `GeneratedDeclarationKey` between FIR generation and IR lookup
- [ ] Validates annotation usage with `FirAdditionalCheckersExtension`

## Pattern 2: FIR Checker + IR Transformation

- [ ] Target selection is accurate (annotation matching, type checks, etc.)
- [ ] Chooses `IrElementTransformerVoid` vs `IrElementVisitorVoid` appropriately
- [ ] Executes dependent transforms in the correct order
- [ ] Reports invalid usage early via FIR checkers

## Pattern 3: Multiple Lowering Passes

- [ ] Manages dependencies between passes cleanly
- [ ] Separates responsibilities across passes
- [ ] Orders pass execution correctly

## Code Quality

- [ ] Reads info strictly from `IrPluginContext` in IR (does not reach directly into FIR state)
- [ ] Reports errors through `FirAdditionalCheckersExtension` (avoids IR-phase error reporting where possible)
- [ ] Includes tests (unit tests via kctfork / `KotlinCompilation`)
- [ ] Accounts for multiplatform targets if applicable
- [ ] Identifies generated declarations via `GeneratedDeclarationKey` (`origin` check)

## Gradle Plugin / Distribution

- [ ] Generates coordinates, plugin id, and version from an SSOT such as `gradle.properties` (no hardcoded `VERSION`)
- [ ] Uses `Property` + `convention` for DSL defaults, and declares every forwarded key in `CommandLineProcessor.pluginOptions`
- [ ] Has a fail-fast guard warning when the Kotlin plugin is not applied
- [ ] Has a consumer Kotlin version guard (error below minimum / warn above max tested)
- [ ] Emits Java 17 bytecode for Gradle plugin and compiler plugin, with Gradle plugin metadata floor (`apiVersion`) readable by consumers' Gradle
- [ ] Tests the Gradle plugin with both `ProjectBuilder` (sanity) and TestKit fixtures (E2E)
- [ ] Verifies the published artifact with a `mavenLocal` smoke test (`release-operations.md`)

## Multi-Kotlin Version Support

- [ ] Versioning strategy is explicit (tandem release vs independent release)
- [ ] For independent releases: compat module layer or source set separation is in place
- [ ] Compat module layer: `ServiceLoader` dispatch picks highest `minVersion <= currentVersion`
- [ ] Compat module layer: Shadow JAR calls `mergeServiceFiles`
- [ ] Compat module layer: interface module `apiVersion` matches the oldest supported Kotlin version
- [ ] Source set separation: Gradle dynamically switches `srcDir`
- [ ] CI matrix tests all supported versions in parallel with `fail-fast: false`
- [ ] kctfork version map covers all supported Kotlin versions
- [ ] Runtime library ABI is protected by BCV (Binary Compatibility Validator)
- [ ] Considers fallback for special IDE-bundled compiler versions (`2.X.Y-ij...`)
