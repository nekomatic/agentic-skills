# debuglog / zipline / arrow / back-in-time / kondition / suspend-kontext / AspectK Details

## Contents

- [debuglog](#debuglog)
- [zipline](#zipline)
- [arrow (Arrow Optics Compiler Plugin)](#arrow-arrow-optics-compiler-plugin)
- [back-in-time-plugin](#back-in-time-plugin)
- [kondition](#kondition)
- [suspend-kontext](#suspend-kontext)
- [AspectK](#aspectk)

## debuglog

### Registration Entry Point

- File: `https://github.com/bnorm/debuglog/blob/main/debuglog-plugin/src/main/kotlin/com/bnorm/debug/log/DebugLogComponentRegistrar.kt`
- Class: `DebugLogComponentRegistrar` (legacy K1 `ComponentRegistrar`)
- Registrations: `IrGenerationExtension` -> `DebugLogIrGenerationExtension` (skipped when `enabled` is `false`).
- CLI options via `DebugLogCommandLineProcessor` (`@AutoService(CommandLineProcessor::class)`): `enabled` (bool).

### Component Details

- **`DebugLogCommandLineProcessor`** (`CommandLineProcessor`): stores `enabled` in `CompilerConfiguration`.
- **`DebugLogIrGenerationExtension`** (`IrGenerationExtension`):
 - File: `https://github.com/bnorm/debuglog/blob/main/debuglog-plugin/src/main/kotlin/com/bnorm/debug/log/DebugLogIrGenerationExtension.kt`
 - Looks up `@DebugLog` and single-arg `kotlin.io.println`, then applies `DebugLogTransformer`.
- **`DebugLogTransformer`** (`IrElementTransformerVoidWithContext`):
 - File: `https://github.com/bnorm/debuglog/blob/main/debuglog-plugin/src/main/kotlin/com/bnorm/debug/log/DebugLogTransformer.kt`
 - Inserts entry `println` (`-> functionName(param1=..., param2=...)`), marks `TimeSource.Monotonic.markNow`, wraps the body in `try/catch`, rewrites returns via `DebugLogReturnTransformer` to log exit + elapsed + result (`<- functionName [elapsed] = result`), and logs elapsed before rethrowing on exception. (Upstream uses Unicode dashed-arrow glyphs.)

---

## zipline

### Registration Entry Point

- File: `https://github.com/cashapp/zipline/blob/main/zipline-kotlin-plugin/src/main/kotlin/app/cash/zipline/kotlin/ZiplineCompilerPluginRegistrar.kt`
- Class: `ZiplineCompilerPluginRegistrar` (`CompilerPluginRegistrar`, `supportsK2 = true`)
- Registrations: `IrGenerationExtension` -> `ZiplineIrGenerationExtension`.
- CLI options: `ZiplineCommandLineProcessor` (none).

### Component Details

- **`ZiplineIrGenerationExtension`** (`IrGenerationExtension`):
 - File: `https://github.com/cashapp/zipline/blob/main/zipline-kotlin-plugin/src/main/kotlin/app/cash/zipline/kotlin/ZiplineIrGenerationExtension.kt`
 - `visitClassNew`: detects `ZiplineService` interfaces and calls `AdapterGenerator.generateAdapterIfAbsent` on their companion object (errors if implementing `ZiplineScoped`).
 - `visitCall`: rewrites `Zipline.take` / `Zipline.bind` via `AddAdapterArgumentRewriter` and `ziplineServiceSerializer` via `CallAdapterConstructorRewriter`.
- **`AdapterGenerator`**:
 - File: `https://github.com/cashapp/zipline/blob/main/zipline-kotlin-plugin/src/main/kotlin/app/cash/zipline/kotlin/AdapterGenerator.kt`
 - Generates `internal class Adapter` inside the companion object, overriding `serialName`, `simpleName`, `serializers`, `ziplineFunctions`, and `outboundService`, plus per-method `ZiplineFunctionN` classes and `GeneratedOutboundService`.

---

## arrow (Arrow Optics Compiler Plugin)

### Registration Entry Point

- File: `https://github.com/arrow-kt/arrow/blob/main/arrow-libs/optics/arrow-optics-compiler-plugin/src/main/kotlin/arrow/optics/plugin/fir/OpticsPluginWrappers.kt`
- Class: `OpticsPluginComponentRegistrar` (`CompilerPluginRegistrar`, `supportsK2 = true`)
- Registrations: `FirExtensionRegistrarAdapter` -> `OpticsPluginRegistrar` -> `OpticsCompanionGenerator`.
- CLI options: `OpticsCommandLineProcessor` (none).

### Component Details

- **`OpticsCompanionGenerator`** (`FirDeclarationGenerationExtension`):
 - File: `https://github.com/arrow-kt/arrow/blob/main/arrow-libs/optics/arrow-optics-compiler-plugin/src/main/kotlin/arrow/optics/plugin/fir/OpticsCompanionGenerator.kt`
 - Filters `@optics` classes via predicate, creates a missing `companion object` (`createCompanionObject`) and its private default constructor (`createDefaultPrivateConstructor`).
 - Note: K2 FIR only; actual Lens/Prism/Optional generation is handled separately (e.g., KSP).

---

## back-in-time-plugin

### Registration Entry Point

- File: `https://github.com/kitakkun/back-in-time-plugin/blob/main/compiler/cli/src/main/kotlin/com/kitakkun/backintime/compiler/cli/BackInTimeCompilerRegistrar.kt`
- Class: `BackInTimeCompilerRegistrar` (`CompilerPluginRegistrar`, `supportsK2 = true`)
- Registrations:
 - `BackInTimeFirExtensionRegistrar`: `BackInTimeYamlConfigurationProvider` (session component), `BackInTimeFirSupertypeGenerationExtension`, `BackInTimeFirDeclarationGenerationExtension`, `BackInTimeFirAdditionalCheckersExtension`.
 - `BackInTimeIrGenerationExtension`.
- Config: YAML file defining trackable state holders.

### Component Details

- **`BackInTimeFirSupertypeGenerationExtension`** (`FirSupertypeGenerationExtension`):
 - File: `https://github.com/kitakkun/back-in-time-plugin/blob/main/compiler/k2/src/main/kotlin/com/kitakkun/backintime/compiler/k2/extension/BackInTimeFirSupertypeGenerationExtension.kt`
 - Adds `BackInTimeDebuggable` supertype to classes matching `BackInTimePredicate`.
- **`BackInTimeFirDeclarationGenerationExtension`** (`FirDeclarationGenerationExtension`):
 - File: `https://github.com/kitakkun/back-in-time-plugin/blob/main/compiler/k2/src/main/kotlin/com/kitakkun/backintime/compiler/k2/extension/BackInTimeFirDeclarationGenerationExtension.kt`
 - Declares `forceSetValue`, `backInTimeInstanceUUID`, and `backInTimeInitializedPropertyMap` cloned from `BackInTimeDebuggable`.
- **`BackInTimeFirAdditionalCheckersExtension`** (`FirAdditionalCheckersExtension`):
 - File: `https://github.com/kitakkun/back-in-time-plugin/blob/main/compiler/k2/src/main/kotlin/com/kitakkun/backintime/compiler/k2/checkers/BackInTimeFirAdditionalCheckersExtension.kt`
 - Registers `TrackableStateHolderDefinitionChecker` and `BackInTimeTargetClassPropertyChecker`.
 - Warnings in `FirBackInTimeErrors`: `MULTIPLE_PROPERTY_SETTER`, `MULTIPLE_PROPERTY_GETTER`, `MISSING_CAPTURE_CALL`, `MISSING_PROPERTY_SETTER`, `MISSING_PROPERTY_GETTER`, `VALUE_CONTAINER_MORE_THAN_TWO_TYPE_ARGUMENTS`, `PROPERTY_VALUE_MUST_BE_SERIALIZABLE`.
- **`BackInTimeIrGenerationExtension`** (`IrGenerationExtension`):
 - File: `https://github.com/kitakkun/back-in-time-plugin/blob/main/compiler/backend/src/main/kotlin/com/kitakkun/backintime/compiler/backend/BackInTimeIrGenerationExtension.kt`
 - Runs 5 transformers in order: `BackInTimeEntryPointTransformer`, `BackInTimeDebuggableConstructorTransformer`, `BackInTimeDebuggableCapturePropertyChangesTransformer`, `BackInTimeDebuggableImplementTransformer`, `BackInTimeDebuggableCaptureLazyDebuggablePropertyAccessTransformer`.
- **`BackInTimeDebuggableImplementTransformer`** (`IrElementTransformerVoid`):
 - File: `https://github.com/kitakkun/back-in-time-plugin/blob/main/compiler/backend/src/main/kotlin/com/kitakkun/backintime/compiler/backend/transformer/implement/BackInTimeDebuggableImplementTransformer.kt`
 - Implements `forceSetValue` (`when (propertySignature)` + fallback `super.forceSetValue`), `backInTimeInstanceUUID` (`uuid`), and `backInTimeInitializedPropertyMap` (`mutableMapOf<String, Boolean>`).
- **`BackInTimeDebuggableCapturePropertyChangesTransformer`** (`IrElementTransformerVoidWithContext`):
 - File: `https://github.com/kitakkun/back-in-time-plugin/blob/main/compiler/backend/src/main/kotlin/com/kitakkun/backintime/compiler/backend/transformer/capture/BackInTimeDebuggableCapturePropertyChangesTransformer.kt`
 - Injects UUID locals, `reportMethodInvocation`, initial property captures in constructors, and setter/state-holder change captures in `visitCall`.

---

## kondition

### Registration Entry Point

- File: `https://github.com/kitakkun/Kondition/blob/main/compiler/cli/src/main/kotlin/com/kitakkun/kondition/compiler/cli/KonditionCompilerPluginRegistrar.kt`
- Class: `KonditionCompilerPluginRegistrar` (`CompilerPluginRegistrar`, `supportsK2 = true`)
- Registrations: `KonditionFirExtensionRegistrar` (`KonditionFirCheckersExtension`) + `KonditionIrGenerationExtension`.

### Component Details

- **`KonditionFirCheckersExtension`** (`FirAdditionalCheckersExtension`):
 - File: `https://github.com/kitakkun/Kondition/blob/main/compiler/k2/src/main/kotlin/com/kitakkun/kondition/compiler/k2/extensions/KonditionFirCheckersExtension.kt`
 - Declaration checkers: `AbortStrategyChecker`, `NonApplicableAnnotationUsageChecker`.
 - Expression checkers: `OutOfRangeValueChecker`, `InvalidRangeChecker`.
 - Errors in `KonditionErrors`: `RETURN_IMPOSSIBLE_FOR_NON_UNIT_TYPE`, `OUT_OF_RANGE`, `KONDITION_ANNOTATION_USED_AGAINST_NON_APPLICABLE_TYPE`, `INVALID_RANGE`.
- **`KonditionIrGenerationExtension`** (`IrGenerationExtension`):
 - File: `https://github.com/kitakkun/Kondition/blob/main/compiler/backend/src/main/kotlin/com/kitakkun/kondition/compiler/backend/KonditionIrGenerationExtension.kt`
 - Runs `ValueParameterCheckStatementsProducer` and `LocalVariablesCheckProducer` built from `RequirementProvider` and `ValueFitter` lists.
- **`ValueParameterCheckStatementsProducer`** (`IrElementTransformerVoid`):
 - File: `https://github.com/kitakkun/Kondition/blob/main/compiler/backend/src/main/kotlin/com/kitakkun/kondition/compiler/backend/transformer/ValueParameterCheckStatementsProducer.kt`
 - Prepends `require(condition) {... }` checks and fitted temporary variables in `visitFunction`, and wraps `INITIALIZE_PROPERTY_FROM_PARAMETER` initializers in `visitField`.
 - Requirement providers include `NonEmpty`, `NonBlank`, `MatchRegex`, `Alphabetic`, `Numeric`, `Length`/`MinLength`/`MaxLength`, `Prefixed`/`Suffixed`, `UpperCased`/`LowerCased`, `RangedLong`/`RangedDecimal`, comparison checks, sign checks, and `NonZero`.
 - Value fitters include `CoerceAtLeast`/`CoerceAtMost`/`CoerceIn`, prefix/suffix add/remove, `Trim*`, `Take*`/`Drop*`, and case conversion.

---

## suspend-kontext

### Registration Entry Point

- File: `https://github.com/kitakkun/suspend-kontext/blob/main/compiler/cli/src/main/core/com/kitakkun/suspendkontext/compiler/cli/SuspendKontextCompilerPluginRegistrar.kt`
- Class: `SuspendKontextCompilerPluginRegistrar` (`CompilerPluginRegistrar`, `supportsK2 = true`)
- Registrations: `SuspendKontextFirExtensionRegistrar` (`SuspendKontextFirCheckersExtension`) + `SuspendKontextIrGenerationExtension`.
- Note: Uses source-set separation (`VersionSpecificApi` / `VersionSpecificApiImpl` across `core`, `latest`, and `pre_2_0_21`).

### Component Details

- **`SuspendKontextFirCheckersExtension`** (`FirAdditionalCheckersExtension`):
 - File: `https://github.com/kitakkun/suspend-kontext/blob/main/compiler/k2/src/main/core/com/kitakkun/suspendkontext/compiler/k2/extension/SuspendKontextFirCheckersExtension.kt`
 - Checkers: `AnnotationUseSiteChecker`, `MultipleContextApplicationChecker`, `CustomContextDefinitionChecker`.
 - Errors in `SuspendKontextErrors`: `NON_SUSPEND_FUNCTION`, `NON_DISPATCHER_CLASS`, `MULTIPLE_CONTEXT_APPLICATION`.
- **`SuspendKontextIrGenerationExtension`** / **`CoroutineContextTransformer`**:
 - Files: `SuspendKontextIrGenerationExtension.kt`, `CoroutineContextTransformer.kt` under `compiler/backend/src/main/core/com/kitakkun/suspendkontext/compiler/backend/`.
 - Wraps bodies of `@IoContext`, `@DefaultContext`, `@UnconfinedContext`, `@MainContext`, and `@CustomContext` suspend functions in `withContext(dispatcher) {... }` (instantiating object or primary-constructor dispatcher for `@CustomContext`).

---

## AspectK

### Registration Entry Point

- File: `https://github.com/kitakkun/AspectK/blob/main/aspectk-compiler/src/main/kotlin/com/github/kitakkun/aspectk/compiler/AspectKCompilerPluginRegistrar.kt`
- Class: `AspectKCompilerPluginRegistrar` (`CompilerPluginRegistrar`, `supportsK2 = true`, `@AutoService`)
- Registrations: `AspectKFirExtensionRegistrar` (`AspectKFirCheckerExtension`) + `AspectKIrGenerationExtension` (no-op when `enabled` is `false`).

### Component Details

- **`AspectKFirCheckerExtension`** (`FirAdditionalCheckersExtension`):
 - File: `https://github.com/kitakkun/AspectK/blob/main/aspectk-compiler/src/main/kotlin/com/github/kitakkun/aspectk/compiler/fir/checker/AspectKFirCheckerExtension.kt`
 - Checkers: `AdviceOrPointcutFunctionChecker`, `AspectClassChecker`.
 - Diagnostics in `AspectKErrors`: `POINTCUT_FUNCTION_DECLARATION_SCOPE_VIOLATION` (error), `ADVICE_FUNCTION_DECLARATION_SCOPE_VIOLATION` (error), `EMPTY_POINTCUT_EXPRESSION` (warning), `ASPECT_CLASS_WITH_NO_POINTCUT_OR_ADVICE_ENTRIES` (warning), `INVALID_POINTCUT_EXPRESSION` (error).
- **`AspectKIrGenerationExtension`** / **`AspectAnalyzer`** / **`AspectKTransformer`** / **`ApplyAdviceTransformer`**:
 - Collects `@Aspect` classes and parses `@Pointcut`/`@Before`/`@After`/`@Around` with `PointcutExpressionParser`.
 - Matches non-aspect functions via `FunctionSpec` and weaves advice using `context(AspectKIrPluginContext)`.
 - `ApplyAdviceTransformer` creates the aspect instance and `JoinPoint(this, listOf(args...))`, then applies `BeforeAdviceTransformer` (`BEFORE`), `AfterAdviceFunctionBodyTransformer` (`AFTER`), or both (`AROUND`, full around TODO).
