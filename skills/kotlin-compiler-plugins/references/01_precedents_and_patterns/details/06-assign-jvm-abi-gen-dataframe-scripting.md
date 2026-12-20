# assign-plugin / jvm-abi-gen / kotlin-dataframe / scripting Details

## Contents

- [assign-plugin](#assign-plugin)
- [jvm-abi-gen](#jvm-abi-gen)
- [kotlin-dataframe](#kotlin-dataframe)
- [scripting](#scripting)

## assign-plugin

### Registration Entry Point

- File: https://github.com/JetBrains/kotlin/blob/master/plugins/assign-plugin/assign-plugin.cli/src/org/jetbrains/kotlin/assignment/plugin/ValueContainerAssignmentPlugin.kt
- Registrations:
 - `AssignmentCommandLineProcessor`: appends CLI `annotation` option values to `ASSIGNMENT_ANNOTATION`.
 - `AssignmentComponentRegistrar` (`CompilerPluginRegistrar`, `supportsK2 = true`):
 - K1: `AssignResolutionAltererExtension` (`CliAssignPluginResolutionAltererExtension`), `StorageComponentContainerContributor` (`AssignmentPluginDeclarationChecker`).
 - K2: `FirExtensionRegistrar` (`FirAssignmentPluginExtensionRegistrar`).

### Component Details

- **`FirAssignmentPluginExtensionRegistrar`** (`FirExtensionRegistrar`): registers `FirAssignmentPluginAssignAltererExtension`, `FirAssignmentPluginCheckersExtension`, `FirAssignAnnotationMatchingService.getFactory(annotations)`, and `FirErrorsAssignmentPlugin`.
- **`FirAssignmentPluginAssignAltererExtension`** (`FirAssignExpressionAltererExtension`):
 - Rewrites `a = b` into `a.assign(b)` when LHS is a `val` property whose type matches `FirAssignAnnotationMatchingService`.
 - Tags `source` with `KtFakeSourceElementKind.AssignmentPluginAltered` so checkers recognize synthetic calls.
- **`FirAssignAnnotationMatchingService`** (`FirExtensionSessionComponent`): caches recursive supertype annotation checks in `FirCache<FirRegularClassSymbol, Boolean>`.
- **`FirAssignmentPluginCheckersExtension`** (`FirAdditionalCheckersExtension`):
 - `FirAssignmentPluginFunctionChecker`: checks `assign(value)` on annotated receivers returns `Unit` (`DECLARATION_ERROR_ASSIGN_METHOD_SHOULD_RETURN_UNIT`).
 - `FirAssignmentPluginFunctionCallChecker`: checks `AssignmentPluginAltered` calls resolve (`NO_APPLICABLE_ASSIGN_METHOD`) and return `Unit` (`CALL_ERROR_ASSIGN_METHOD_SHOULD_RETURN_UNIT`).
- **`AbstractAssignPluginResolutionAltererExtension`** (K1, internal/unstable API): `needOverloadAssign` + `resolveAssign` using a temporary trace and `CallResolver`.

---

## jvm-abi-gen

### Registration Entry Point

- File: https://github.com/JetBrains/kotlin/blob/master/plugins/jvm-abi-gen/src/org/jetbrains/kotlin/jvm/abi/JvmAbiComponentRegistrar.kt
- `JvmAbiComponentRegistrar` (`CompilerPluginRegistrar`, `supportsK2 = true`):
 - `ClassGeneratorExtension` -> `JvmAbiClassBuilderInterceptor` (IR pass)
 - `ClassFileFactoryFinalizerExtension` -> `JvmAbiOutputExtension` (final output pass)

### CLI Options (`JvmAbiCommandLineProcessor`)

- File: https://github.com/JetBrains/kotlin/blob/master/plugins/jvm-abi-gen/src/org/jetbrains/kotlin/jvm/abi/JvmAbiCommandLineProcessor.kt
- Options: `outputDir` (required), `removeDebugInfo` (default `false`), `removeDataClassCopyIfConstructorIsPrivate` (default `false`), `preserveDeclarationOrder` (default `false`), `removePrivateClasses` (default `false`), `treatInternalAsPrivate` (default `false`).

### Component Details

- **`JvmAbiClassBuilderInterceptor`** (`ClassGeneratorExtension`):
 - Wraps each class generator with `AbiInfoClassGenerator` to classify classes as `AbiClassInfo.Public` (annotation classes, `METADATA_PUBLIC_ABI_FLAG`), `AbiClassInfo.Stripped(memberInfo)`, or `AbiClassInfo.Deleted` (private/local/anonymous/`$WhenMappings`).
 - Fields: private removed, others `KEEP`.
 - Methods: `<clinit>`, `access$`, and private removed; inline and `$$forInline` suspend `KEEP`; others `STRIP`.
- **`JvmAbiOutputExtension`** (`ClassFileFactoryFinalizerExtension`):
 - Processes each class via ASM: skips `Deleted`, copies `Public`, and transforms `Stripped` (drops non-`KEEP` fields, replaces `STRIP` bodies with `ACONST_NULL; ATHROW` via `BodyStrippingMethodVisitor`, prunes unused `InnerClasses`, strips private entries from `@Metadata` via `JvmAbiMetadataProcessor`).
 - Sorts fields/methods alphabetically unless `preserveDeclarationOrder = true`.

---

## kotlin-dataframe

### Registration Entry Point

- File: https://github.com/JetBrains/kotlin/blob/master/plugins/kotlin-dataframe/kotlin-dataframe.cli/src/org/jetbrains/kotlinx/dataframe/plugin/FirDataFrameComponentRegistrar.kt
- `FirDataFrameComponentRegistrar` (`CompilerPluginRegistrar`, `supportsK2 = true`):
 - `FirExtensionRegistrar` -> `FirDataFrameExtensionRegistrar`
 - `IrGenerationExtension` -> `IrBodyFiller`

### `FirDataFrameExtensionRegistrar`

Registers `TopLevelExtensionsGenerator`, `ReturnTypeBasedReceiverInjector`, `FunctionCallTransformer`, `TokenContentGenerator`, `DataRowSchemaSupertype`, `ExpressionAnalysisAdditionalChecker`, optional imported-schema components (`ImportedSchemasGenerator`, `ImportedSchemasCompanionGenerator`, `ImportedSchemasCheckers`, `ImportedSchemasService`), and diagnostics (`FirDataFrameErrors`, `ImportedSchemasDiagnostics`, `SchemaInfoDiagnostics`).

### Component Details

- **`FunctionCallTransformer`** (`FirFunctionCallRefinementExtension`, `KotlinTypeFacade`):
 - Targets `@Refine`-annotated calls (excluding `@DisableInterpretation`, inline functions, and property accessors).
 - Internal transformers: `DataFrameCallTransformer`, `DataRowCallTransformer`, `ColumnGroupCallTransformer`, `GroupByCallTransformer`.
 - `intercept`: emits local token class symbol (`DataFrameType_XXXX`) as `CallReturnType`.
 - `transform`: infers schema with `analyzeRefinedCallShape`, materializes the FIR class, and rewrites the call to `let { localClasses; originalCall(it) }`.
- **`TokenContentGenerator`** (`FirDeclarationGenerationExtension`): generates properties/constructors on local classes (`Schema` -> `@Order` properties, `RefinedType` -> scope reference, `Scope` -> `DataRow<T>`/`ColumnsScope<T>` extensions).
- **`TopLevelExtensionsGenerator`** (`FirDeclarationGenerationExtension`): emits top-level `DataRow<T>` and `ColumnsContainer<T>` extension properties for `@DataSchema` classes (`LookupPredicate` filtered).
- **`IrBodyFiller`** (`IrGenerationExtension`): runs `DataFrameFileLowering` (fills constructor bodies, `@JvmName` column-access getters, injects `Scope`) and `IrImportedSchemaGenerator` (`@DataSchemaSource`).

---

## scripting

### Registration Entry Point

- File: https://github.com/JetBrains/kotlin/blob/master/plugins/scripting/scripting-compiler/src/org/jetbrains/kotlin/scripting/compiler/plugin/pluginRegisrar.kt
- `ScriptingK2CompilerPluginRegistrar` (`CompilerPluginRegistrar`, `supportsK2 = true`):
 - `FirScriptingCompilerExtensionRegistrar`
 - `FirScriptingSamWithReceiverExtensionRegistrar`
 - `CollectAdditionalScriptSourcesExtension`
- `ScriptingCompilerConfigurationComponentRegistrar` (legacy `ComponentRegistrar` kept for K1 compatibility): configuration/source extensions, `JvmCliScriptEvaluationExtension`, `ScriptLoweringExtension`, `ReplLoweringExtension`.

### `FirScriptingCompilerExtensionRegistrar`

- File: https://github.com/JetBrains/kotlin/blob/master/plugins/scripting/scripting-compiler/src/org/jetbrains/kotlin/scripting/compiler/plugin/FirScriptingCompilerExtensionRegistrar.kt
- Registers `FirScriptDefinitionProviderService`, `FirScriptConfiguratorExtensionImpl`, `FirScriptResolutionConfigurationExtensionImpl`, and `Fir2IrScriptConfiguratorExtensionImpl` (skipped when `DISABLE_SCRIPTING_PLUGIN_OPTION = true`).

### Component Details

- **`FirScriptConfiguratorExtensionImpl`** (`FirScriptConfiguratorExtension`): configures `FirScriptBuilder` from `ScriptCompilationConfiguration` (`baseClass`, `implicitReceivers`, `providedProperties`, `resultField`, `annotationsForSamWithReceivers`), inserting an error `FirAnonymousInitializer` if loading fails.
- **`ScriptsToClassesLowering`** (`ModuleLoweringPass`): converts each `IrScript` into `IrClass` (`IrDeclarationOrigin.SCRIPT_CLASS`), moving `IrVariable`s to properties, declarations to members, expressions to `IrAnonymousInitializer`, implicit receivers to `$$implicitReceiver_TypeName`, earlier scripts to `$$earlierScripts`, generating `main` calling `RunnerKt.runCompiledScript` if absent, and topologically sorting script dependencies.
- **`AbstractScriptEvaluationExtension`** (`ScriptEvaluationExtension`): handles `-script` and `-expression` modes; concrete JVM implementation is `JvmCliScriptEvaluationExtension`.
