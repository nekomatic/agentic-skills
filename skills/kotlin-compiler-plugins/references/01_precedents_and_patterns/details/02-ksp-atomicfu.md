# KSP / atomicfu Details

## Contents

- [KSP](#ksp)
 - [KSP K1 (compiler-plugin)](#ksp-k1-compiler-plugin)
 - [KSP K2 (kotlin-analysis-api)](#ksp-k2-kotlin-analysis-api)
- [atomicfu](#atomicfu)
 - [Registration Entry Point](#registration-entry-point-2)
 - [Component Details](#component-details-2)

## KSP

### KSP K1 (compiler-plugin)

#### Registration Entry Point
- File: `https://github.com/google/ksp/blob/main/compiler-plugin/src/main/kotlin/com/google/devtools/ksp/KotlinSymbolProcessingPlugin.kt`
- Registrations:
 - `KotlinSymbolProcessingCommandLineProcessor`: CLI option handling.
 - `KotlinSymbolProcessingComponentRegistrar`: implements `ComponentRegistrar`, registers `KotlinSymbolProcessingExtension` as an `AnalysisHandlerExtension`, and registers `DualLookupTracker`.
 - Skips registration on K2 (`languageVersion >= 2.0`) since this path is K1-only, while returning `supportsK2 = true` to suppress compiler errors.

### Component Details

#### `KotlinSymbolProcessingCommandLineProcessor` (K1)
- **Base / interface**: `CommandLineProcessor`
- **Overridden members**:
 - `pluginId`: `"com.google.devtools.ksp.symbol-processing"`
 - `pluginOptions`: all entries from `KspCliOption.values`
 - `processOption`: accumulates options into `KspOptions.Builder` and stores in `configuration[KSP_OPTIONS]`
- **Behavior**: Converts compiler CLI arguments into `KspOptions`.

#### `KotlinSymbolProcessingComponentRegistrar` (K1)
- **Base / interface**: `ComponentRegistrar` (deprecated API)
- **Overridden members**:
 - `registerProjectComponents(project, configuration)`: skipped on K2. Registers `KotlinSymbolProcessingExtension` via `AnalysisHandlerExtension.registerExtension` and sets `DualLookupTracker` on `CommonConfigurationKeys.LOOKUP_TRACKER`.
 - `supportsK2`: `true` (suppresses K2 compiler errors).
- **Behavior**: Hooks into the type-analysis phase via the IntelliJ DI container.

#### `AbstractKotlinSymbolProcessingExtension` / `KotlinSymbolProcessingExtension` (K1 / AnalysisHandler)
- **File**: `https://github.com/google/ksp/blob/main/compiler-plugin/src/main/kotlin/com/google/devtools/ksp/KotlinSymbolProcessingExtension.kt`
- **Base / interface**: `AnalysisHandlerExtension`
- **Overridden method**:
 - `doAnalysis(project, module, projectContext, files, bindingTrace, componentProvider): AnalysisResult?`
- **Behavior**:
 1. Distinguishes round 1 from subsequent rounds via an `initialized` flag.
 2. Collects Kotlin (`KtFile`) and Java (`PsiJavaFile`) sources into `KSFile` lists.
 3. Computes dirty files with `IncrementalContext.calcDirtyFiles`.
 4. On round 1 only, constructs `CodeGeneratorImpl` and creates `SymbolProcessor` instances via `SymbolProcessorProvider.create`.
 5. Calls `processor.process(resolver)` each round and accumulates deferred symbols.
 6. Marks `finished = true` when no new files are generated.
 7. Calls `processor.onError` on error or `processor.finish` on completion.
 8. When `withCompilation=false`: returns `AnalysisResult.success(shouldGenerateCode=false)`. When `withCompilation=true`: returns `AnalysisResult.RetryWithAdditionalRoots` to feed generated sources back to the compiler.
 9. `loadProviders` loads `SymbolProcessorProvider` implementations dynamically with `URLClassLoader` + `ServiceLoaderLite`.
- **Note**: Java files are staged in a shadow directory `byRounds/<n>/` and copied into the final output directory via `updateFromShadow` after the last round.

---

### KSP K2 (kotlin-analysis-api)

#### Registration Entry Point
- File: `https://github.com/google/ksp/blob/main/kotlin-analysis-api/src/main/kotlin/com/google/devtools/ksp/impl/KSPLoader.kt`
- Registrations:
 - `KSPLoader.loadAndRunKSP`: JVM static method called by the Gradle task (`KspAATask`). Deserializes `KSPConfig` and executes `KotlinSymbolProcessing`.
 - KSP2 runs as a **standalone Analysis API session**, not as a compiler plugin; it does not use `AnalysisHandlerExtension`.

#### `KotlinSymbolProcessing` (K2)
- **File**: `https://github.com/google/ksp/blob/main/kotlin-analysis-api/src/main/kotlin/com/google/devtools/ksp/impl/KotlinSymbolProcessing.kt`
- **Base / interface**: none (standalone class)
- **Key methods**:
 - `execute: ExitCode` -- main processing loop.
 - `createAASession` -- builds `StandaloneAnalysisAPISession` with `KtModuleProviderBuilder` for each platform (JVM/JS/Native/Common), dependencies, and JDK.
 - `registerProjectServices` -- registers Analysis API services (`KotlinDeclarationProviderFactory`, `KotlinPackageProviderFactory`, `KotlinDirectInheritorsProvider`, etc.).
 - `prepareAllKSFiles` -- converts source module `psiRoots` into `KSFileImpl` / `KSFileJavaImpl`.
 - `prepareNewKSFiles` -- adds generated files to `IncrementalGlobalSearchScope` and `IncrementalKotlinDeclarationProviderFactory` before wrapping them as `KSFile`.
- **Behavior**:
 1. Enables headless mode via `setupIdeaStandaloneExecution`.
 2. Creates the Analysis API session with `createAASession`.
 3. Initializes `KSPCoreEnvironment` and `IncrementalJavaFileManager` (JVM only).
 4. Sets `ResolverAAImpl.ktModule` to the single `KaSourceModule`.
 5. Computes dirty files with `IncrementalContextAA.calcDirtyFiles`.
 6. Builds `SymbolProcessorEnvironment` and instantiates processors.
 7. Round loop: create `ResolverAAImpl` -> `processor.process` -> `prepareNewKSFiles` -> `dropCaches` -> terminate when no new files or on error.
 8. Calls `onError` / `finish`.
 9. Releases resources via `Disposer.dispose` in `finally`.

#### `ResolverAAImpl` (K2 / Resolver Implementation)
- **File**: `https://github.com/google/ksp/blob/main/kotlin-analysis-api/src/main/kotlin/com/google/devtools/ksp/impl/ResolverAAImpl.kt`
- **Base / interface**: `Resolver`
- **Notes**:
 - Manages `instance` and `ktModule` via `ThreadLocal`.
 - Accesses Analysis API FIR symbols via `KaFirSymbol` / `KaFirType`.
 - Clears thread-locals in `tearDown`.

#### `KspGradleSubplugin` (K2 / Gradle Plugin)
- **File**: `https://github.com/google/ksp/blob/main/gradle-plugin/src/main/kotlin/com/google/devtools/ksp/gradle/KspSubplugin.kt`
- **Base / interface**: `KotlinCompilerPluginSupportPlugin`
- **Overridden methods**:
 - `apply(target)`: creates `KspExtension` (defaults `useKsp2=true`). Initializes variant cache when AGP is detected.
 - `isApplicable(kotlinCompilation)`: throws if KSP1 is selected (deprecated/removed); otherwise returns `true`.
 - `applyToCompilation(kotlinCompilation)`: registers `KspAATask` and attaches generated Kotlin/Java dirs to `kotlinCompilation.defaultSourceSet`.
 - `getCompilerPluginId`: `"com.google.devtools.ksp.symbol-processing"`
 - `getPluginArtifact`: `symbol-processing-api`
- **Behavior**: In K2 mode, `KspAATask` does the real work by calling `KSPLoader.loadAndRunKSP`; the `KotlinCompilerPluginSupportPlugin` artifact registration is nominal. Outputs live under `build/generated/ksp/<target>/<sourceSet>/`.

---

## atomicfu

### Registration Entry Point
- Path in Kotlin repo: `plugins/atomicfu/atomicfu-compiler/`
- Service file: `resources/META-INF/services/org.jetbrains.kotlin.compiler.plugin.CompilerPluginRegistrar`
 - Class: `org.jetbrains.kotlinx.atomicfu.compiler.extensions.AtomicfuComponentRegistrar`

### Component Details

#### `AtomicfuComponentRegistrar` (K2 / CompilerPluginRegistrar)
- **File**: `https://github.com/JetBrains/kotlin/blob/master/plugins/atomicfu/atomicfu-compiler/src/org/jetbrains/kotlinx/atomicfu/compiler/extensions/AtomicfuComponentRegistrar.kt`
- **Base / interface**: `CompilerPluginRegistrar`
- **Overridden members**:
 - `registerExtensions(configuration)`: delegates to `registerExtensions(this)`
 - `pluginId`: `"org.jetbrains.kotlinx.atomicfu"`
 - `supportsK2`: `true`
- **Registrations**:
 - `FirExtensionRegistrar.registerExtension(AtomicfuFirExtensionRegistrar)` -- FIR checkers
 - `IrGenerationExtension.registerExtension(AtomicfuLoweringExtension)` -- IR transform

#### `AtomicfuFirExtensionRegistrar` (FIR / K2)
- **Base / interface**: `FirExtensionRegistrar`
- **Overridden method**: `configurePlugin` registers `+::AtomicfuFirCheckers` and `registerDiagnosticContainers(AtomicfuErrors)`.

#### `AtomicfuFirCheckers` (FIR / K2)
- **File**: `https://github.com/JetBrains/kotlin/blob/master/plugins/atomicfu/atomicfu-compiler/src/org/jetbrains/kotlinx/atomicfu/compiler/extensions/AtomicfuFirCheckers.kt`
- **Base / interface**: `FirAdditionalCheckersExtension(session)`
- **Registrations**:
 - `declarationCheckers.propertyCheckers`: `AtomicfuPropertyChecker`
 - `expressionCheckers.functionCallCheckers`: `AtomicfuAtomicRefToPrimitiveCallChecker`
 - `typeCheckers.resolvedTypeRefCheckers`: currently empty

#### `AtomicfuPropertyChecker` (FIR / K2 / Property Checker)
- **File**: `https://github.com/JetBrains/kotlin/blob/master/plugins/atomicfu/atomicfu-compiler/src/org/jetbrains/kotlinx/atomicfu/compiler/diagnostic/AtomicfuPropertyChecker.kt`
- **Base / interface**: `FirPropertyChecker(MppCheckerKind.Common)`
- **Overridden method**: `check(declaration: FirProperty)` (`context(CheckerContext, DiagnosticReporter)`)
- **Behavior**:
 1. Ignores types outside `kotlinx.atomicfu`.
 2. Reports `PUBLIC_ATOMICS_ARE_FORBIDDEN` or `PUBLISHED_API_ATOMICS_ARE_FORBIDDEN` on `public` or `@PublishedApi` properties (and containing classes).
 3. Reports `ATOMIC_PROPERTIES_SHOULD_BE_VAL` if declared as `var`.

#### `AtomicfuAtomicRefToPrimitiveCallChecker` (FIR / K2 / Call Checker)
- **File**: `https://github.com/JetBrains/kotlin/blob/master/plugins/atomicfu/atomicfu-compiler/src/org/jetbrains/kotlinx/atomicfu/compiler/diagnostic/AtomicfuAtomicRefToPrimitiveCallChecker.kt`
- **Base / interface**: `AbstractAtomicReferenceToPrimitiveCallChecker(atomicByPrimitive, MppCheckerKind.Platform,...)`
- **Behavior**: Flags `compareAndSet` / `compareAndExchange` calls on `AtomicRef<Boolean/Int/Long>` and recommends specialized types (`AtomicBoolean`, etc.).

#### `AtomicfuLoweringExtension` (IR / K2)
- **File**: `https://github.com/JetBrains/kotlin/blob/master/plugins/atomicfu/atomicfu-compiler/src/org/jetbrains/kotlinx/atomicfu/compiler/extensions/AtomicfuLoweringExtension.kt`
- **Base / interface**: `IrGenerationExtension`
- **Behavior**: Dispatches per platform:
 - JVM: `AtomicfuJvmIrTransformer(JvmAtomicSymbols(...), pluginContext).transform(moduleFragment)`
 - Native: `AtomicfuNativeIrTransformer(NativeAtomicSymbols(...), pluginContext).transform(moduleFragment)`
 - JS: runs `AtomicfuClassLowering.runOnFileInOrder(file)` -> `AtomicfuJsIrTransformer.transform(irFile)` (parent-before-child ordering via `runOnFileInOrder`).

#### `AbstractAtomicfuTransformer` (IR Base Class)
- **File**: `https://github.com/JetBrains/kotlin/blob/master/plugins/atomicfu/atomicfu-compiler/src/org/jetbrains/kotlinx/atomicfu/compiler/backend/common/AbstractAtomicfuTransformer.kt`
- **Subclasses**: `AtomicfuJvmIrTransformer`, `AtomicfuNativeIrTransformer`, `AtomicfuJsIrTransformer`
- **Abstract properties**: `atomicfuSymbols`, `atomicfuExtensionsTransformer`, `atomicfuPropertyTransformer`, `atomicfuFunctionCallTransformer`.
- **Pipeline (`transform(moduleFragment)`)**:
 1. `transformAtomicProperties` -- rewrites atomic properties to volatile fields or atomic field updaters
 2. `transformAtomicExtensions` -- transforms atomic extension functions
 3. `transformAtomicFunctions` -- rewrites atomic operation call sites
 4. `remapValueParameters` -- remaps value parameters
 5. `finalTransformationCheck` -- validates transformation invariants
 6. `patchDeclarationParents` -- repairs IR parent links
- **Internal maps**: `atomicfuPropertyToVolatile`, `atomicfuPropertyToAtomicHandler`.
- **Constants**: `VOLATILE = "\$volatile"`, `AFU_PKG = "kotlinx.atomicfu"`, `ATOMIC_TYPES`, `ATOMIC_ARRAY_TYPES`, `ATOMICFU_LOOP_FUNCTIONS`.

#### `AtomicfuJvmIrTransformer` (IR / JVM)
- **File**: `https://github.com/JetBrains/kotlin/blob/master/plugins/atomicfu/atomicfu-compiler/src/org/jetbrains/kotlinx/atomicfu/compiler/backend/jvm/AtomicfuJvmIrTransformer.kt`
- **Behavior**:
 - Duplicates extension functions for 3 handlers: `ATOMIC_FIELD_UPDATER`, `BOXED_ATOMIC`, `ATOMIC_ARRAY`.
 - Delegated properties delegate to the volatile accessor if present, otherwise `BoxedAtomic`.

#### `AtomicfuNativeIrTransformer` (IR / Native)
- **File**: `https://github.com/JetBrains/kotlin/blob/master/plugins/atomicfu/atomicfu-compiler/src/org/jetbrains/kotlinx/atomicfu/compiler/backend/native/AtomicfuNativeIrTransformer.kt`
- **Behavior**:
 - Duplicates extension functions for 2 handlers: `NATIVE_PROPERTY_REF`, `ATOMIC_ARRAY`.
 - Requires a backing volatile property for delegated properties (`requireNotNull`).

#### `AtomicfuKotlinGradleSubplugin` (Gradle Plugin)
- **File**: `https://github.com/JetBrains/kotlin/blob/master/libraries/tools/atomicfu/src/common/kotlin/org/jetbrains/kotlinx/atomicfu/gradle/AtomicfuKotlinGradleSubplugin.kt`
- **Base / interface**: `KotlinCompilerPluginSupportPlugin`
- **Behavior**: Gates target platforms with `isJsIrTransformationEnabled`, `isJvmIrTransformationEnabled`, and `isNativeIrTransformationEnabled` (all `false` by default). Artifact: `kotlin-atomicfu-compiler-plugin-embeddable`; plugin ID: `"org.jetbrains.kotlinx.atomicfu"`.

#### `AtomicfuErrors` (Diagnostic Definitions)
- **File**: `https://github.com/JetBrains/kotlin/blob/master/plugins/atomicfu/atomicfu-compiler/src/org/jetbrains/kotlinx/atomicfu/compiler/diagnostic/AtomicfuErrors.kt`
- **Base / interface**: `KtDiagnosticsContainer`
- **Errors**:
 - `PUBLIC_ATOMICS_ARE_FORBIDDEN`: `error1<KtProperty, String>` at `VISIBILITY_MODIFIER`
 - `PUBLISHED_API_ATOMICS_ARE_FORBIDDEN`: `error1<KtProperty, String>` at `VISIBILITY_MODIFIER`
 - `ATOMIC_PROPERTIES_SHOULD_BE_VAL`: `error1<KtProperty, String>` at `VAL_OR_VAR_NODE`
- **Renderer**: `AtomicfuErrorMessages`.

#### `AtomicfuStandardClassIds` (ClassId Definitions)
- **File**: `https://github.com/JetBrains/kotlin/blob/master/plugins/atomicfu/atomicfu-compiler/src/org/jetbrains/kotlinx/atomicfu/compiler/backend/AtomicfuStandardClassIds.kt`
- **Contents**: `BASE_ATOMICFU_PACKAGE`, `ClassId`s for `AtomicBoolean`/`AtomicInt`/`AtomicLong`/`AtomicRef`/arrays, `atomicByPrimitive` map, and `Callables` (`atomic`, `atomicRefCompareAndSet`, `atomicRefCompareAndExchange`).
