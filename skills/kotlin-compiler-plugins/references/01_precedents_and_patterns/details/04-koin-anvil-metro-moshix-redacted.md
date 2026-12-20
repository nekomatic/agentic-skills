# koin / anvil / metro / MoshiX / redacted Details

## Contents

- [koin](#koin)
- [anvil](#anvil)
- [metro](#metro)
- [MoshiX](#moshix)
- [redacted](#redacted)

## koin

### Registration Entry Point

- File: `https://github.com/InsertKoinIO/koin-annotations/blob/main/koin-compiler-plugin/koin-compiler-plugin/src/org/koin/compiler/plugin/KoinPluginComponentRegistrar.kt`
- Registrations:
 - `FirExtensionRegistrarAdapter.registerExtension(KoinPluginRegistrar)` -- FIR extensions
 - `IrGenerationExtension.registerExtension(KoinIrExtension(...))` -- IR extensions
 - Initializes global `KoinPluginLogger` (`userLogs`, `debugLogs`, `unsafeDslChecks`, `skipDefaultValues`, `compileSafety`, `lookupTracker`).
- `KoinCommandLineProcessor` handles `koin.userLogs`, `koin.debugLogs`, `koin.unsafeDslChecks`, `koin.skipDefaultValues`, `koin.compileSafety`.
- `KoinPluginRegistrar` (`FirExtensionRegistrar`) registers `+::KoinModuleFirGenerator` and `+::FirKoinLookupRecorder`.

### Component Details

#### `KoinModuleFirGenerator` (FIR / K2)
- **Base / interface**: `FirDeclarationGenerationExtension`
- **Overridden methods**: `registerPredicates`, `getTopLevelFunctionIds(packageFqName)`, `generateTopLevelFunctions(callableId)`.
- **Behavior**:
 - Generates top-level `fun MyModule.module: Module` FIR symbols for `@Module` classes (bodies filled in IR).
 - For `@Configuration` classes, also emits hint functions under `org.koin.plugin.hints` for cross-module discovery.
 - KMP: on Kotlin 2.3.20+, synthetic file names support top-level FIR generation on all platforms.

#### `FirKoinLookupRecorder` (FIR / K2)
- **Base / interface**: `FirAdditionalCheckersExtension`
- **Behavior**: Registers `KoinApplicationLookupChecker` (`regularClassCheckers`). For `@KoinApplication` classes, records IC dependencies via `LookupTracker` (`ScopeKind.PACKAGE`) from the `@KoinApplication` file to each discovered `@Configuration` module class.

#### `KoinIrExtension` (IR / K2)
- **Base / interface**: `IrGenerationExtension`
- **IR phases (in order)**:
 - **Phase 0**: `KoinHintTransformer` -- fills bodies of FIR-generated hint functions.
 - **Phase 1**: `KoinAnnotationProcessor` -- lowers `@Module`/`@ComponentScan`/`@Singleton`/`@Factory` into `module { single<A>; factory<B> }`.
 - **Phase 2**: `KoinDSLTransformer` -- rewrites `single<T>` to `single(T::class, null) { T(get, get) }` and collects DSL definitions/call sites.
 - **Phase 2.5**: `DslHintGenerator` -- emits hint functions for cross-module DSL discovery.
 - **Phase 3**: `KoinStartTransformer` -- rewrites `startKoin<T> { }` to load discovered modules.
 - **Phase 3.1**: DSL-only A3 graph validation.
 - **Phase 3.5**: Validates collected call sites.
 - **Phase 3.6**: Validates call-site hints from dependency modules.
 - **Phase 4**: `KoinMonitorTransformer` -- wraps `@Monitor` functions with Kotzilla trace calls.

---

## anvil

### Registration Entry Point

- File: `https://github.com/square/anvil/blob/main/compiler/src/main/java/com/squareup/anvil/compiler/AnvilComponentRegistrar.kt`
- Registrations:
 - `IrGenerationExtension.registerExtension(IrContributionMerger(...))` -- when merging is enabled.
 - `AnalysisHandlerExtension.registerExtensionFirst(CodeGenerationExtension(...))` -- runs first.
 - Auto-loads external `CodeGenerator` implementations via `ServiceLoader`.
 - Special-cases `ContributesSubcomponentHandlerGenerator` (needs `ClassScanner`).
- CLI options via `AnvilCommandLineProcessor`: `gradle-project-dir`, `gradle-build-dir`, `src-gen-dir`, `anvil-cache-dir`, `ir-merges-file`, `generate-dagger-factories`, `generate-dagger-factories-only`, `disable-component-merging`, `track-source-files`, `will-have-dagger-factories`.
- **Note**: Uses legacy `ComponentRegistrar` (with `supportsK2 = true`) rather than `CompilerPluginRegistrar`.

### Component Details

#### `CodeGenerationExtension` (Analysis Phase / K1+K2)
- **Base / interface**: `AnalysisHandlerExtension`
- **Behavior**: Runs all `CodeGenerator`s into `generatedDir`, returns `RetryWithAdditionalRoots` to restart analysis with generated sources, and manages incremental caches (`FileCacheOperations`/`GeneratedFileCache`) when `trackSourceFiles` is enabled.

#### `IrContributionMerger` (IR / K1+K2)
- **Base / interface**: `IrGenerationExtension`
- **Behavior**:
 - **Module merging**: Finds `@MergeComponent`/`@MergeSubcomponent`/`@MergeModules` classes, gathers `@ContributesTo` modules from classpath, and appends them to Dagger `modules` arguments.
 - **Interface merging**: Adds `@ContributesTo` interfaces as supertypes of `@MergeComponent`/`@MergeSubcomponent`/`@MergeInterfaces` interfaces.
 - Persists merge metadata to `irMergesFile` when `trackSourceFiles` is enabled.
 - Sets `shouldAlsoBeAppliedInKaptStubGenerationMode = true`.

#### `CodeGenerator` (K1+K2)
- Implementations (`ContributesBindingCodeGen`, `ContributesToCodeGen`, `ContributesSubcomponentCodeGen`, `ContributesMultibindingCodeGen`, `InjectConstructorFactoryCodeGen`, `AssistedInjectCodeGen`, `AssistedFactoryCodeGen`, `MembersInjectorCodeGen`, `ProvidesMethodFactoryCodeGen`) emit KotlinPoet sources via `generateCode(codeGenDir, anvilModule, projectFiles)`.

---

## metro

### Registration Entry Point

- File: `https://github.com/ZacSweers/metro/blob/main/compiler/src/main/kotlin/dev/zacsweers/metro/compiler/MetroCompilerPluginRegistrar.kt`
- Registrations:
 - `registerFirExtensionCompat(MetroFirExtensionRegistrar(...))` -- enabled in both CLI and IDE.
 - `registerIrExtensionCompat(MetroIrGenerationExtension(...))` -- CLI only.
 - Detects IDE via reflection on `LLFirSession`.
- `MetroCommandLineProcessor` registers all options automatically from `MetroOption.entries`.
- `MetroFirExtensionRegistrar` registers `MetroFirBuiltIns`, `::MetroFirCheckers`, two `FirSupertypeGenerationExtension`s (`GraphFactoryFirSupertypeGenerator`, `ContributedInterfaceSupertypeGenerator`), `FirAccessorOverrideStatusTransformer` (non-IDE only), and `compositeDeclarationGenerator`.

### Component Details

#### `MetroFirCheckers` (FIR / K2)
- **Base / interface**: `FirAdditionalCheckersExtension`
- Registers checkers for `InjectConstructor`, `DependencyGraph`, `DependencyGraphCreator`, `AssistedInject`, `Multibinds`, `MapKey`, `Aggregation`, `MergedContribution`, `BindingContainerClass`, `BindingContainerCallable`, `FunctionInjection`, and `MembersInject`.

#### `InjectedClassFirGenerator` (FIR / K2)
- **Base / interface**: `FirDeclarationGenerationExtension`
- Generates Factory/Provider nested classes and `inject` members in FIR for `@Inject` and assisted-inject classes (bodies filled in IR).

#### `DependencyGraphFirGenerator` (FIR / K2)
- **Base / interface**: `FirDeclarationGenerationExtension`
- Generates `$$Impl` implementation classes, `companion object`, `create` factories, and abstract provider method signatures for `@DependencyGraph` interfaces/abstract classes.

#### `ContributionHintFirGenerator` (FIR / K2)
- **Base / interface**: `FirDeclarationGenerationExtension`
- Generates marker hint functions in FIR for `@Inject` and contributed classes, consumed by IR scope discovery.

#### `GraphFactoryFirSupertypeGenerator` / `ContributedInterfaceSupertypeGenerator` (FIR / K2)
- **Base / interface**: `FirSupertypeGenerationExtension`
- Adds factory interface supertypes to `@DependencyGraph.Factory` and contributed interfaces to scoped graphs.

#### `MetroIrGenerationExtension` (IR / K2)
- **Base / interface**: `IrGenerationExtension`
- Runs `CoreTransformers` in one pass (`ContributionTransformer`, `MembersInjectorTransformer`, `InjectedClassTransformer`, `AssistedFactoryTransformer`, `BindingContainerTransformer`, `ContributionHintIrTransformer`, `CreateGraphTransformer`, `DefaultBindingMirrorTransformer`), optionally parallelized on `ForkJoinPool` when `options.parallelThreads > 0`, followed by `DependencyGraphTransformer`. Supports Perfetto tracing (`options.traceEnabled`).

---

## MoshiX

### Registration Entry Point

- File: `https://github.com/ZacSweers/MoshiX/blob/main/moshi-ir/moshi-compiler-plugin/src/main/kotlin/dev/zacsweers/moshix/ir/compiler/MoshiComponentRegistrar.kt`
- Registrations: IR-only (`MoshiIrGenerationExtension`); no FIR extensions. Skips registration if `KEY_ENABLED` is `false`.
- CLI options via `MoshiCommandLineProcessor`: `enabled`, `debug`, `enableSealed`, `generatedAnnotation`.

### Component Details

#### `MoshiIrGenerationExtension` (IR / K2)
- Runs `MoshiIrVisitor` across `moduleFragment`, then appends generated adapter classes from `deferred` to their owning `IrFile.declarations`.

#### `MoshiIrVisitor` (IR / K2)
- **Base / interface**: `IrElementTransformerVoidWithContext`
- Handles `@JsonClass(generateAdapter = true)`: empty `generator` -> `MoshiAdapterGenerator`; `"sealed:labelKey"` with `enableSealed = true` -> `SealedAdapterGenerator`.

#### `MoshiAdapterGenerator` / `SealedAdapterGenerator` (IR / K2)
- `MoshiAdapterGenerator`: inspects constructor params/properties into `TargetType`, emits `JsonAdapter<T>` subclass with `fromJson` / `toJson`.
- `SealedAdapterGenerator`: emits polymorphic JSON adapter keyed on the label property across sealed subtypes.

---

## redacted

### Registration Entry Point

- File: `https://github.com/ZacSweers/redacted-compiler-plugin/blob/main/redacted-compiler-plugin/src/main/kotlin/dev/zacsweers/redacted/compiler/RedactedCompilerPluginRegistrar.kt`
- Registrations: `RedactedFirExtensionRegistrar` + `RedactedIrGenerationExtension` (no-op when `KEY_ENABLED` is `false`).
- CLI options: `enabled`, `replacementString`, `redactedAnnotations`, `unRedactedAnnotation`.

### Component Details

#### `RedactedFirBuiltIns` (FIR / K2)
- **Base / interface**: `FirExtensionSessionComponent`
- Stores `redactedAnnotations` and `unRedactedAnnotations` (`Set<ClassId>`) exposed via `FirSession` extension properties.

#### `FirRedactedCheckers` / `FirRedactedDeclarationChecker` (FIR / K2)
- **Base / interface**: `FirAdditionalCheckersExtension` / `FirClassChecker`
- Rejects custom `toString`, enum classes/entries, non-data/non-value classes, `object` (unless supertype is redacted), annotating both class and property with `@Redacted`, and `@Unredacted` without a redacted supertype.
- Diagnostic: `RedactedDiagnostics.REDACTED_ERROR` (reflectively resolves `PsiElement` to work in both IDE and CLI).

#### `RedactedIrGenerationExtension` / `RedactedIrVisitor` (IR / K2)
- **Base / interface**: `IrGenerationExtension` / `IrElementTransformerVoidWithContext`
- Rewrites `Any.toString` overrides: `@Redacted` properties emit `replacementString` (default `"**"` redacted token; upstream uses solid block glyphs), unannotated properties format normally, `@Unredacted` opts properties back in when the class or supertype is redacted, and arrays use `contentToString` / `contentDeepToString`.
