# lombok / compose Details

## Contents

- [lombok](#lombok)
- [compose](#compose)
- [K1 / K2 Comparison Table](#k1--k2-comparison-table)

## lombok

### Registration Entry Points

- **K1**: https://github.com/JetBrains/kotlin/blob/master/plugins/lombok/lombok.k1/src/org/jetbrains/kotlin/lombok/LombokResolveExtension.kt (`SyntheticJavaResolveExtension` returning `LombokSyntheticJavaPartsProvider` parsed from `lombok.config`).
- **K2**: Registers FIR extensions directly: `LombokConstructorsGenerator`, `BuilderGenerator` / `SuperBuilderGenerator` (`FirDeclarationGenerationExtension`), and `DeclarationWithValueAnnStatusTransformer` (`FirStatusTransformerExtension`).

### Component Details (K1)

- **`LombokSyntheticJavaPartsProvider`** (`SyntheticJavaPartsProvider`): coordinates `GetterProcessor`, `SetterProcessor`, `WithProcessor`, `NoArgsConstructorProcessor`, `AllArgsConstructorProcessor`, `RequiredArgsConstructorProcessor`, and `BuilderProcessor`, caches `SyntheticParts` per class, delegates `@Value` fields to `ValueFieldModifier`, and deduplicates by arity.
- **`GetterProcessor`**: emits `fieldName` (`@Accessors(fluent=true)`), `getXxx`, or `isXxx` unless access level is `NONE`.
- **`BuilderProcessor`**: generates nested builder class (`SyntheticJavaClassDescriptor`), `static builder`, optional `toBuilder`, field setters, `build`, and 3 methods per `@Singular` field (singular add, plural add, `clearXxx`).
- **`ValueFieldModifier`**: narrows package-private fields of `@Value` classes to `private`.

### Component Details (K2 / FIR)

- **`annotationConfig.kt`**: defines `ConeLombokAnnotations`, merging `lombok.config` and annotation arguments via `ConeAnnotationCompanion` / `ConeAnnotationAndConfigCompanion`.
 - File: https://github.com/JetBrains/kotlin/blob/master/plugins/lombok/lombok.k2/src/org/jetbrains/kotlin/lombok/k2/config/annotationConfig.kt
- **`DeclarationWithValueAnnStatusTransformer`** (`FirStatusTransformerExtension`): handles `FirJavaField` / `FirJavaClass` only; narrows package-private `@Value` fields to `private` and forces `@Value` classes to `FINAL`.
 - File: https://github.com/JetBrains/kotlin/blob/master/plugins/lombok/lombok.k2/src/org/jetbrains/kotlin/lombok/k2/generators/DeclarationWithValueAnnStatusTransformer.kt
- **`LombokConstructorsGenerator`** (`FirDeclarationGenerationExtension`): unifies `AllArgs`, `NoArgs`, and `RequiredArgs` parts with `FirCache`; emits `FirJavaMethod` when `staticName` is set, otherwise `FirJavaConstructor`.
 - File: https://github.com/JetBrains/kotlin/blob/master/plugins/lombok/lombok.k2/src/org/jetbrains/kotlin/lombok/k2/generators/LombokConstructorsGenerator.kt
- **`AbstractConstructorGeneratorPart`**: remaps generic type parameters with `JavaTypeSubstitutor` and skips when an explicit constructor already exists.
 - File: https://github.com/JetBrains/kotlin/blob/master/plugins/lombok/lombok.k2/src/org/jetbrains/kotlin/lombok/k2/generators/AbstractConstructorGeneratorPart.kt
- **`AbstractBuilderGenerator` / `BuilderGenerator` / `SuperBuilderGenerator`**: 3-layer cache (`builderClassesCache`, `builderWithDeclarationsCache`, `functionsCache`), supports `@Singular` (Collection/Map/Guava Table) and `addIfNonClashing`. `BuilderGenerator` uses `FINAL`; `SuperBuilderGenerator` uses `ABSTRACT` with type parameters `C` and `B`, `self`, and `build`.
 - Files: `AbstractBuilderGenerator.kt`, `BuilderGenerator.kt`, `SuperBuilderGenerator.kt` under `plugins/lombok/lombok.k2/src/org/jetbrains/kotlin/lombok/k2/generators/`.

---

## compose

### Registration Entry Point

- File: https://github.com/JetBrains/compose-multiplatform-core/blob/jb-main/compose/compiler/compiler-hosted/src/main/java/androidx/compose/compiler/plugins/kotlin/ComposePlugin.kt
- `ComposePluginRegistrar` (`CompilerPluginRegistrar`, `supportsK2 = true`) registers:
 - K1 checkers (`ComposableCallChecker`, `ComposableDeclarationChecker`, `ComposableTargetChecker`, `ComposableAnnotationChecker`)
 - `ComposeDiagnosticSuppressor`, `ComposeTypeResolutionInterceptorExtension`, `ClassStabilityFieldSerializationPlugin`
 - `ComposeFirExtensionRegistrar` (K2)
 - `ComposeIrGenerationExtension` (shared K1/K2 IR pipeline)
 - K1-only: `AddHiddenFromObjCSerializationPlugin`

### `FeatureFlag` System

- `StrongSkipping` (default `true`), `IntrinsicRemember` (default `true`), `OptimizeNonSkippingGroups` (default `true`), `PausableComposition` (default `true`).
- Disable with `-FeatureName` prefix; emits deprecation warnings for legacy individual options.

### Component Details

- **`ComposeFirExtensionRegistrar`**: registers `ComposableFunctionTypeKindExtension`, `ComposeFirCheckersExtension`, `ComposableTargetSessionStorage`, and `ComposeErrors`.
 - File: https://github.com/JetBrains/compose-multiplatform-core/blob/jb-main/compose/compiler/compiler-hosted/src/main/java/androidx/compose/compiler/plugins/kotlin/ComposeFirExtensions.kt
- **`ComposableFunctionTypeKindExtension`** (`FirFunctionTypeKindExtension`): registers `ComposableFunction` and `KComposableFunction` (`androidx.compose.runtime.internal`), serialized as annotated function types until K1/K2 stability (`serializeAsFunctionWithAnnotationUntil`).
- **`ComposeFirCheckersExtension`** (`FirAdditionalCheckersExtension`): registers `ComposableFunctionChecker`, `ComposablePropertyChecker`, `ComposableAnnotationChecker`, `ComposableFunctionCallChecker`, `ComposableTargetChecker`, `ComposablePropertyAccessExpressionChecker`, and `ComposablePropertyReferenceChecker`.
- **`ComposableFunctionChecker`**: checks `@Composable` override mismatches, applier scheme compatibility, `expect`/`actual` mismatch, `suspend` + `@Composable`, and `@Composable fun main`.
- **`ComposeErrors`** (`KtDiagnosticsContainer`): defines 21 diagnostics including `COMPOSABLE_INVOCATION`, `COMPOSABLE_EXPECTED`, `NONREADONLY_CALL_IN_READONLY_COMPOSABLE`, `CAPTURED_COMPOSABLE_INVOCATION`, `ILLEGAL_TRY_CATCH_AROUND_COMPOSABLE`, `ILLEGAL_RUN_CATCHING_AROUND_COMPOSABLE`, `COMPOSABLE_SUSPEND_FUN`, `COMPOSABLE_FUN_MAIN`, `COMPOSABLE_PROPERTY_REFERENCE`, `COMPOSABLE_PROPERTY_BACKING_FIELD`, `COMPOSABLE_VAR`, `COMPOSE_INVALID_DELEGATE`, `MISMATCHED_COMPOSABLE_IN_EXPECT_ACTUAL`, `COMPOSE_APPLIER_*` (warnings), `COMPOSABLE_INAPPLICABLE_TYPE`, `OPEN_/ABSTRACT_COMPOSABLE_DEFAULT_PARAMETER_VALUE`, and `KEY_CALL_WITH_NO_ARGUMENTS`.
- **`ComposeIrGenerationExtension`** (18-step ordered IR pipeline):
 1. `VersionChecker`
 2. `ComposableLambdaAnnotator` (K2 only)
 3. `AddHiddenFromObjCLowering` (Native only)
 4. `ClassStabilityTransformer` (`@StabilityInferred`, `$$stable`, `StabilityBits`)
 5. `LiveLiteralTransformer` (optional)
 6. `ComposableFunInterfaceLowering`
 7. `DurableFunctionKeyTransformer` (`@FunctionKeyMeta`)
 8. `CopyDefaultValuesFromExpectLowering` (K1 only)
 9. `ComposableVersionOverloadsLowering`
 10. `ComposableDefaultParamLowering`
 11. `ComposerLambdaMemoization`
 12. `ComposerParamTransformer` (`$composer` param + `ComposableTypeRemapper`)
 13. `ComposableTargetAnnotationsTransformer`
 14. `ComposerIntrinsicTransformer`
 15. `ComposableFunctionBodyTransformer` (restartable/skippable groups, `$changed`/`$default` bitmasks, source info, trace markers)
 16. `KlibAssignableParamTransformer` (klib targets)
 17. `WrapJsComposableLambdaLowering` (JS/Wasm)
 18. Metrics/reports output
- **`AbstractComposeLowering`**: base class providing `ComposeCompilerKey`, `FeatureFlag.enabled`, and built-in lookup helpers.

---

## K1 / K2 Comparison Table

| Feature | K1 Implementation | K2 Implementation |
|---|---|---|
| lombok constructor gen | `LombokSyntheticJavaPartsProvider` + `AbstractConstructorProcessor` | `LombokConstructorsGenerator` (`FirDeclarationGenerationExtension`) |
| lombok Builder gen | `BuilderProcessor` | `BuilderGenerator` / `SuperBuilderGenerator` (`AbstractBuilderGenerator`) |
| lombok field modifiers | `ValueFieldModifier` + `modifyField` | `DeclarationWithValueAnnStatusTransformer` (`FirStatusTransformerExtension`) |
| Compose type checks | `ComposableCallChecker` etc. (`StorageComponentContainerContributor`) | `ComposeFirCheckersExtension` (`FirAdditionalCheckersExtension`) |
| Composable function types | `TypeResolutionInterceptor` | `ComposableFunctionTypeKindExtension` (`FirFunctionTypeKindExtension`) |
| IR transformation | `ComposeIrGenerationExtension` (shared) | `ComposeIrGenerationExtension` (shared) |
