# parcelize / power-assert / kapt / js-plain-objects Details

## Contents

- [parcelize](#parcelize)
- [power-assert](#power-assert)
- [kapt](#kapt)
- [js-plain-objects](#js-plain-objects)
- [Cross-Plugin Summary](#cross-plugin-summary)

## parcelize

### Registration Entry Point
- File: https://github.com/JetBrains/kotlin/blob/master/plugins/parcelize/parcelize-compiler/parcelize.cli/src/org/jetbrains/kotlin/parcelize/ParcelizeComponentRegistrar.kt
- Registrations:
 - `IrGenerationExtension` -> `ParcelizeFirIrGeneratorExtension` (K2) / `ParcelizeIrGeneratorExtension` (K1)
 - `SyntheticResolveExtension` -> `ParcelizeResolveExtension` (K1)
 - `StorageComponentContainerContributor` -> `ParcelizeDeclarationCheckerComponentContainerContributor` (K1)
 - `FirExtensionRegistrar` -> `FirParcelizeExtensionRegistrar` (K2)

### Component Details
- **`FirParcelizeDeclarationGenerator`** (`FirDeclarationGenerationExtension`): generates `describeContents` and `writeToParcel(Parcel, Int)` on `@Parcelize` classes (skips abstract/sealed classes and existing declarations; uses `ParcelizePluginKey`).
 - File: https://github.com/JetBrains/kotlin/blob/master/plugins/parcelize/parcelize-compiler/parcelize.k2/src/org/jetbrains/kotlin/parcelize/fir/FirParcelizeDeclarationGenerator.kt
- **`FirParcelizeCheckersExtension`** (`FirAdditionalCheckersExtension`): registers `FirParcelizeAnnotationChecker`, `FirParcelizeClassChecker`, `FirParcelizePropertyChecker`, `FirParcelizeFunctionChecker`, and `FirParcelizeConstructorChecker`.
 - File: https://github.com/JetBrains/kotlin/blob/master/plugins/parcelize/parcelize-compiler/parcelize.k2/src/org/jetbrains/kotlin/parcelize/fir/FirParcelizeCheckersExtension.kt
- **`FirParcelizeClassChecker`**: verifies regular class (not interface/annotation/enum/inner/local/abstract), companion not named `"CREATOR"`, implements `Parcelable`, has non-empty primary constructor, flags deprecated `Parceler`.
- **`FirParcelizeAnnotationChecker`**: checks duplicate `@TypeParceler`, scope inside `@Parcelize`, `@WriteWith` object type & type-param match, deprecated annotations.
- **`ParcelizeFirIrTransformer`** (`ParcelizeIrTransformerBase` -> `IrVisitorVoid`): fills `describeContents` and `writeToParcel`, generates `CREATOR` (`Parcelable.Creator`), supports experimental inherited constructors, and lowers `parcelableCreatorOf<T>`.
- **K1 counterparts**: `ParcelizeResolveExtension` (`SyntheticResolveExtension`), `ParcelizeDeclarationChecker` (`DeclarationChecker`).
- **Diagnostics (`KtErrorsParcelize`, 26 definitions)**: `PARCELABLE_SHOULD_BE_CLASS`, `PARCELABLE_SHOULD_BE_INSTANTIABLE`, `PARCELABLE_CANT_BE_INNER_CLASS`, `PARCELABLE_CANT_BE_LOCAL_CLASS`, `NO_PARCELABLE_SUPERTYPE`, `PARCELABLE_SHOULD_HAVE_PRIMARY_CONSTRUCTOR`, `PARCELABLE_PRIMARY_CONSTRUCTOR_IS_EMPTY`, `PARCELABLE_CONSTRUCTOR_PARAMETER_SHOULD_BE_VAL_OR_VAR`, `PROPERTY_WONT_BE_SERIALIZED`, `OVERRIDING_WRITE_TO_PARCEL_IS_NOT_ALLOWED`, `CREATOR_DEFINITION_IS_NOT_ALLOWED`, `PARCELABLE_TYPE_NOT_SUPPORTED`, `PARCELABLE_TYPE_CONTAINS_NOT_SUPPORTED`, `PARCELABLE_DELEGATE_IS_NOT_ALLOWED`, `PARCELER_SHOULD_BE_OBJECT`, `PARCELER_TYPE_INCOMPATIBLE`, `DUPLICATING_TYPE_PARCELERS`, `REDUNDANT_TYPE_PARCELER`, `DEPRECATED_PARCELER`, `DEPRECATED_ANNOTATION`, `CLASS_SHOULD_BE_PARCELIZE`, `VALUE_PARAMETER_USED_IN_CLASS_BODY`, etc.

---

## power-assert

### Registration Entry Point
- File: https://github.com/JetBrains/kotlin/blob/master/plugins/power-assert/power-assert-compiler/power-assert.cli/src/org/jetbrains/kotlin/powerassert/PowerAssertCompilerPluginRegistrar.kt
- Registrations: `PowerAssertIrGenerationExtension` + `PowerAssertFirExtensionRegistrar` (`KEY_FUNCTIONS` supplies target FQNs).

### Component Details
- **`PowerAssertFirExtensionRegistrar`** (`FirExtensionRegistrar`): registers `PowerAssertCheckersExtension` and `PowerAssertDiagnostics` (checkers only; no FIR declaration generation).
- **`PowerAssertCheckersExtension`** (`FirAdditionalCheckersExtension`):
 - `PowerAssertAnnotationChecker`: rejects `@PowerAssert` on `override` (`POWER_ASSERT_ILLEGAL_OVERRIDE`) and `actual` (`POWER_ASSERT_ILLEGAL_ACTUAL`).
 - `PowerAssertRuntimeChecker`: warns `POWER_ASSERT_RUNTIME_UNAVAILABLE` if runtime missing.
 - `PowerAssertExplanationAccessChecker`: restricts `PowerAssert.explanation` to `@PowerAssert` functions (`POWER_ASSERT_ILLEGAL_EXPLANATION_ACCESS`).
- **`PowerAssertIrGenerationExtension`** (`IrGenerationExtension`): loads `PowerAssertBuiltIns`, runs `PowerAssertFunctionTransformer`, then `PowerAssertCallTransformer`.
- **`PowerAssertCallTransformer`** (`IrElementTransformerVoidWithContext`): transforms `@PowerAssert` calls using `CallExplanation` lambdas and `$powerassert` overloads, and transforms configured functions (`assert`, `require`, `check`) into formatted diagram strings (skips recursive and `super` calls).
- **`PowerAssertFunctionTransformer` / `PowerAssertFunctionFactory`**: deep-copies `@PowerAssert` functions into `@JvmSynthetic` `$powerassert` overloads taking `$explanation: -> CallExplanation`, updates overridden symbols and metadata, and replaces `PowerAssert.explanation` in the original body with `null`.
- **Diagnostics (`PowerAssertDiagnostics`)**: 3 errors (`POWER_ASSERT_ILLEGAL_EXPLANATION_ACCESS`, `POWER_ASSERT_ILLEGAL_OVERRIDE`, `POWER_ASSERT_ILLEGAL_ACTUAL`), 3 warnings (`POWER_ASSERT_RUNTIME_UNAVAILABLE`, `POWER_ASSERT_FUNCTION_NOT_TRANSFORMED`, `POWER_ASSERT_CAPABLE_OVERLOAD_MISSING`), 1 info (`POWER_ASSERT_CONSTANT`).

---

## kapt

### Registration Entry Point
- File: https://github.com/JetBrains/kotlin/blob/master/plugins/kapt/kapt-compiler/src/org/jetbrains/kotlin/kapt/KaptCompilerPluginRegistrar.kt
- Registrations: `FirAnalysisHandlerExtension` -> `FirKaptAnalysisHandlerExtension` (K2-only, `supportsK2 = true`; legacy K1 `KaptPlugin` lives separately).

### Component Details
- **`FirKaptAnalysisHandlerExtension`** (`FirAnalysisHandlerExtension`):
 - File: https://github.com/JetBrains/kotlin/blob/master/plugins/kapt/kapt-compiler/src/org/jetbrains/kotlin/kapt/FirKaptAnalysisHandlerExtension.kt
 - Unlike normal FIR/IR plugins, **re-runs the compiler pipeline internally**:
 1. **Stub generation** (`options.mode.generateStubs`): runs `JvmFrontendPipelinePhase` -> `JvmFir2IrPipelinePhase` -> `JvmBackendPipelinePhase` with `skipBodies = true`, intercepts bytecode via `OriginCollectingClassBuilderFactory(ClassBuilderMode.KAPT3)`, and emits Java stubs with `KaptStubConverter`.
 2. **Annotation processing** (`options.mode.runAnnotationProcessing`): loads `javax.annotation.processing.Processor`s via `ProcessorLoader` and executes `KaptContext.doAnnotationProcessing`.
 3. **Constraints**: `WITH_COMPILATION` is unsupported on K2; only syntax errors (`FirSyntaxErrors.SYNTAX`) are reported from internal collectors.

---

## js-plain-objects

### Registration Entry Point
- File: https://github.com/JetBrains/kotlin/blob/master/plugins/js-plain-objects/compiler-plugin/js-plain-objects.cli/src/org/jetbrains/kotlinx/jso/compiler/cli/JsPlainObjectsComponentRegistrar.kt
- Registrations: `JsPlainObjectsExtensionRegistrar` + `JsPlainObjectsLoweringExtension` (`pluginId = "org.jetbrains.kotlinx.jspo"`).

### Component Details
- **`JsPlainObjectsExtensionRegistrar`** (`FirExtensionRegistrar`): registers `FirJsPlainObjectsCheckersComponent`, `JsPlainObjectsFunctionsGenerator`, `JsPlainObjectsPropertiesProvider`, and `FirJsPlainObjectsErrors`.
- **`JsPlainObjectsFunctionsGenerator`** (`FirDeclarationGenerationExtension`): for `@JsPlainObject external interface`, generates `companion object` (if missing), inline `@JsNoDispatchReceiver` `invoke` factory (nullable properties default to `VOID`), and `copy` function honoring `@JsName` and type parameters.
- **`FirJsPlainObjectsPluginClassChecker`** (`FirClassChecker`): validates external interface only, no disallowed methods, extends only other `@JsPlainObject` interfaces, and cannot be implemented by classes.
- **`JsPlainObjectsPropertiesProvider`** (`FirExtensionSessionComponent`): resolves supertypes, substitutes type parameters, and caches `@JsName`-mapped properties.
- **`JsPlainObjectsLoweringExtension`** (`IrGenerationExtension`): runs `MoveExternalInlineFunctionsWithBodiesOutsideLowering`, moves `invoke`/`copy` bodies to top-level functions emitting `js("{... }")` with ES5-safe identifier sanitization, and replaces originals with proxy calls.
- **Diagnostics (`FirJsPlainObjectsErrors`)**: `NON_EXTERNAL_DECLARATIONS_NOT_SUPPORTED`, `ONLY_INTERFACES_ARE_SUPPORTED`, `IMPLEMENTING_OF_JS_PLAIN_OBJECT_IS_NOT_SUPPORTED`, `METHODS_ARE_NOT_ALLOWED_INSIDE_JS_PLAIN_OBJECT`, `JS_PLAIN_OBJECT_CAN_EXTEND_ONLY_OTHER_JS_PLAIN_OBJECTS`.

---

## Cross-Plugin Summary

### Extension Point Usage

| Extension Type | Purpose | Plugins |
|---|---|---|
| `FirExtensionRegistrar` | FIR extension registration entry point | parcelize, power-assert, js-plain-objects |
| `FirDeclarationGenerationExtension` | Synthesizing FIR declarations | parcelize, js-plain-objects |
| `FirAdditionalCheckersExtension` | Additional FIR validation | parcelize, power-assert, js-plain-objects |
| `FirAnalysisHandlerExtension` | Full analysis-phase pipeline hook | kapt |
| `IrGenerationExtension` | IR transformation/generation | parcelize, power-assert, js-plain-objects |
| `SyntheticResolveExtension` | K1 synthetic member resolution | parcelize (K1 only) |
| `StorageComponentContainerContributor` | K1 checker registration | parcelize (K1 only) |

### K1 vs K2 Support

| Plugin | K1 Support | K2 Support |
|---|---|---|
| parcelize | `SyntheticResolveExtension` + `DeclarationChecker` + IR | `FirDeclarationGenerator` + `FirCheckers` + IR |
| power-assert | IR only (no FIR checkers) | `FirCheckers` + IR |
| kapt | Legacy `AnalysisHandlerExtension` | `FirAnalysisHandlerExtension` |
| js-plain-objects | None | `FirDeclarationGenerator` + `FirCheckers` + IR |
