# Compiler Plugin Design Patterns

## Contents

- [Pattern 1: FIR Declaration Generation + IR Body Generation (Most Common)](#pattern-1-fir-declaration-generation--ir-body-generation-most-common)
- [Pattern 2: FIR Checker + IR Transformation](#pattern-2-fir-checker--ir-transformation)
- [Pattern 3: FIR Only (No IR Needed)](#pattern-3-fir-only-no-ir-needed)
- [Pattern 4: IR Only](#pattern-4-ir-only)
- [K1/K2 Dual-Support Mapping](#k1k2-dual-support-mapping)
- [FIR Extension Point Selection Guide](#fir-extension-point-selection-guide)
- [Multi-Version Support Architecture](#multi-version-support-architecture)
- [IR Extension Point Selection Guide](#ir-extension-point-selection-guide)

## Pattern 1: FIR Declaration Generation + IR Body Generation (Most Common)

```
FirDeclarationGenerationExtension -> Generates synthetic member declarations (signatures only)
        |
        v
IrGenerationExtension -> Generates declaration bodies (IR)
```

**Used by**: serialization, parcelize, noarg, metro, koin, back-in-time, js-plain-objects, kotlin-dataframe

**When to use**: When adding new members (functions, properties, constructors) or classes.

**Key points**:
- Return generated names from `getCallableNamesForClass` / `getNestedClassifiersNames`.
- Attach a `GeneratedDeclarationKey` in FIR and match the same key in IR.
- Validate annotation usage in `FirAdditionalCheckersExtension`.

**Minimal precedent**: noarg (adds a single constructor).
**Best reference precedent**: serialization (multiple generated members + checkers + metadata).

## Pattern 2: FIR Checker + IR Transformation

```
FirAdditionalCheckersExtension -> Validates annotation usage
        |
        v
IrGenerationExtension -> Transforms existing methods (rewrite toString, insert logging, etc.)
```

**Used by**: redacted, kondition, suspend-kontext, aspectk, power-assert

**When to use**: When transforming or augmenting existing code without adding new source-visible declarations.

**Key points**:
- Report invalid usage early as diagnostics in the FIR checker.
- Traverse and rewrite target elements with `IrElementTransformerVoid`.
- Pay attention to ordering when transforms depend on one another.

**Minimal precedent**: redacted (rewrites `toString` only).
**Best reference precedent**: kondition (inserts validation checks and value fitting).

## Pattern 3: FIR Only (No IR Needed)

```
FirStatusTransformerExtension / FirAssignExpressionAltererExtension / FirDeclarationGenerationExtension
-> Self-contained frontend change
```

**Used by**: allopen, sam-with-receiver, assign-plugin, arrow-optics

**When to use**:
- Changing class/member modifiers (e.g., making classes `open`).
- Customizing assignment expressions or SAM conversions.
- Adding only an empty companion object (no body needed).

**Minimal precedent**: allopen (`FirStatusTransformerExtension` only).

## Pattern 4: IR Only

```
IrGenerationExtension -> Transforms annotated elements directly in IR
```

**Used by**: MoshiX, Zipline, DebugLog (K1)

**When to use**: When no FIR frontend work is required and IR-level transformation suffices.

**Caveat**: Without a FIR checker, misuse errors surface only during the IR phase (worse IDE/user experience).

## K1/K2 Dual-Support Mapping

| K2 Extension | K1 Equivalent |
|---|---|
| `FirDeclarationGenerationExtension` | `SyntheticResolveExtension` |
| `FirAdditionalCheckersExtension` | `StorageComponentContainerContributor` -> `DeclarationChecker` |
| `FirStatusTransformerExtension` | `DeclarationAttributeAltererExtension` |
| `FirMetadataSerializerPlugin` | `DescriptorSerializerPlugin` |
| `IrGenerationExtension` | `IrGenerationExtension` (shared) |

> **Note**: New plugins generally only need K2 support; K1 is being deprecated.

## FIR Extension Point Selection Guide

| Goal | Appropriate Extension Point | Precedents |
|---|---|---|
| Synthesize new members/classes | `FirDeclarationGenerationExtension` | serialization, parcelize, noarg, lombok, metro, koin, arrow-optics, back-in-time, js-plain-objects, kotlin-dataframe |
| Add supertypes (interfaces) | `FirSupertypeGenerationExtension` | serialization, metro, back-in-time, kotlin-dataframe |
| Modify class/member status (`open`, etc.) | `FirStatusTransformerExtension` | allopen, lombok, metro |
| Report validation diagnostics | `FirAdditionalCheckersExtension` | almost all plugins (16+) |
| Customize SAM conversion | `FirSamConversionTransformerExtension` | sam-with-receiver, scripting |
| Register custom function types | `FirFunctionTypeKindExtension` | compose |
| Store custom metadata | `FirMetadataSerializerPlugin` | serialization |
| Manage session-scoped state/services | `FirExtensionSessionComponent` | redacted, metro, lombok, js-plain-objects, assign-plugin, compose, scripting |
| Rewrite assignment expressions | `FirAssignExpressionAltererExtension` | assign-plugin |
| Refine call return types | `FirFunctionCallRefinementExtension` | kotlin-dataframe |
| Inject implicit receivers | `FirExpressionResolutionExtension` | kotlin-dataframe |

## Multi-Version Support Architecture

Two architectural patterns for supporting multiple Kotlin versions from a single JAR.
For step-by-step add/remove instructions, see Step 6 of `SKILL.md`.

### Versioning Strategy

| Strategy | Description | Examples |
|---|---|---|
| **Tandem release** | Plugin version matches Kotlin version; one JAR per Kotlin release | kotlinx.serialization, Jetpack Compose |
| **Independent release** | One JAR covers multiple Kotlin versions | Metro, Kondition |

### Pattern A: Compat Module Layer (Metro Style)

Absorbs IR API diffs across K2+ patch/minor versions. Selects the best implementation at runtime via `ServiceLoader`.

```
compiler-plugin/
+-- compat/         # Interface + Loader (apiVersion = oldest supported version)
+-- compat-k2000/   # Kotlin 2.0.0-2.0.1x IR impl (minVersion="2.0.0")
+-- compat-k2020/   # Kotlin 2.0.20-2.1.x IR impl (minVersion="2.0.20")
+-- compat-k23/     # Kotlin 2.2.0+ IR impl       (minVersion="2.2.0")
```

**Dispatch algorithm**: Selects the `Factory` with the highest `minVersion <= currentKotlinVersion`. Factories that fail with `NoClassDefFoundError` during loading can be skipped safely.

**Shadow JAR**: Use `mergeServiceFiles` to concatenate every compat module's `META-INF/services` entry into one JAR.

**When to use**: K2-only plugins that need to absorb patch-level IR API drift such as `IrCall.arguments[param]` vs `putValueArgument`.

**Precedent**: `compiler-compat` module in [ZacSweers/metro](https://github.com/ZacSweers/metro).

### Pattern B: Source Set Separation

Absorbs the large break between K1 (PSI/`ComponentRegistrar`) and K2 (FIR/`CompilerPluginRegistrar`). Gradle switches source directories at build time.

```
src/main/kotlin/        # Shared (IR transforms, etc.)
src/v2_0_0/kotlin/      # K2 (FIR + CompilerPluginRegistrar, supportsK2=true)
src/pre_2_0_0/kotlin/   # K1 (PSI + ComponentRegistrar)
```

- Define a common `VersionSpecificAPI` interface implemented in each source set.
- Dynamically switch `srcDir` using a `KOTLIN_VERSION` environment variable or Gradle property.
- K2 `CompilerPluginRegistrar` must set `supportsK2 = true`.

**When to use**: Supporting both K1 and K2, or cleanly separating FIR and PSI code.

**Precedents**: [kitakkun/multi-kotlin-support-example](https://github.com/kitakkun/multi-kotlin-support-example), [kitakkun/Kondition](https://github.com/kitakkun/Kondition).

### Combining Both

You can combine A and B: use source set separation for the K1/K2 split, and a compat module layer for K2 patch-level differences.

## IR Extension Point Selection Guide

| Goal | Approach | Precedents |
|---|---|---|
| Fill bodies for FIR-generated declarations | `IrGenerationExtension` + `IrElementTransformerVoid` | serialization, parcelize, noarg, metro, koin, back-in-time |
| Rewrite existing methods (`toString`, etc.) | `IrGenerationExtension` + `IrElementTransformerVoid` | redacted, kondition, aspectk |
| Insert code before/after calls | `IrGenerationExtension` + `IrElementTransformerVoid` | debuglog, power-assert, suspend-kontext |
| Platform-specific transforms | Abstract transformer + platform subclasses | atomicfu (JVM/JS/Native), compose (Native/JS lowerings) |
