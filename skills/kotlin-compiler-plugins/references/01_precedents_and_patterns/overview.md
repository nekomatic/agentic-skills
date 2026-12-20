# Overview

## Contents

- [Legend](#legend)
- [Plugin Index Table](#plugin-index-table)
- [Notes](#notes)

Survey of Kotlin compiler plugins indexed at extension-point granularity.

For source-level details (base classes, overridden methods, concrete behavior, and diagnostic messages), see the files under `details/`.

## Legend

- **FIR**: Runs in the K2 compiler frontend (FIR = Frontend IR) phase.
- **IR**: Runs in the backend IR (Intermediate Representation) phase.
- **Analysis (K1)**: Runs in the K1 compiler frontend (Analysis) phase (predecessor to FIR).
- **K2**: Supports the K2 compiler.
- **K1**: Supports the legacy K1 compiler.
- **both**: Supports both K1 and K2.

## Plugin Index Table

| Plugin | Implemented Feature | FIR or IR | K2 or K1 | Source code URL |
|---|---|---|---|---|
| noarg | FirNoArgPredicateMatcher - matches annotated classes (AbstractSimpleClassPredicateMatchingService) | FIR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/noarg/noarg.k2/src/org/jetbrains/kotlin/noarg/fir/NoArgAnnotationNameProvider.kt |
| noarg | FirNoArgConstructorGenerator - generates no-arg constructor declarations (FirDeclarationGenerationExtension) | FIR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/noarg/noarg.k2/src/org/jetbrains/kotlin/noarg/fir/FirNoArgConstructorGenerator.kt |
| noarg | FirNoArgCheckers - noarg diagnostic checkers (FirAdditionalCheckersExtension) | FIR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/noarg/noarg.k2/src/org/jetbrains/kotlin/noarg/fir/FirNoArgCheckersComponent.kt |
| noarg | NoArgConstructorBodyIrGenerationExtension - generates no-arg constructor IR body (IrGenerationExtension, K2) | IR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/noarg/noarg.backend/src/org/jetbrains/kotlin/noarg/NoArgConstructorBodyIrGenerationExtension.kt |
| noarg | NoArgFullConstructorIrGenerationExtension - generates full no-arg constructor in IR (IrGenerationExtension, K1) | IR | K1 | https://github.com/JetBrains/kotlin/blob/master/plugins/noarg/noarg.backend/src/org/jetbrains/kotlin/noarg/NoArgFullConstructorIrGenerationExtension.kt |
| noarg | CliNoArgDeclarationChecker - K1 declaration checker (StorageComponentContainerContributor) | Analysis (K1) | K1 | https://github.com/JetBrains/kotlin/blob/master/plugins/noarg/noarg.k1/src/org/jetbrains/kotlin/noarg/diagnostic/CliNoArgDeclarationChecker.kt |
| allopen | FirAllOpenPredicateMatcher - matches annotated classes (AbstractSimpleClassPredicateMatchingService) | FIR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/allopen/allopen.k2/src/org/jetbrains/kotlin/allopen/fir/FirAllOpenStatusTransformer.kt |
| allopen | FirAllOpenStatusTransformer - marks classes/members open (FirStatusTransformerExtension) | FIR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/allopen/allopen.k2/src/org/jetbrains/kotlin/allopen/fir/FirAllOpenStatusTransformer.kt |
| allopen | CliAllOpenDeclarationAttributeAltererExtension - K1 open modifier alterer (DeclarationAttributeAltererExtension) | Analysis (K1) | K1 | https://github.com/JetBrains/kotlin/blob/master/plugins/allopen/allopen.k1/src/org/jetbrains/kotlin/allopen/AllOpenDeclarationAttributeAltererExtension.kt |
| kotlinx-serialization | SerializationFirResolveExtension - generates synthetic `$serializer`, Companion object, `serializer` functions (FirDeclarationGenerationExtension) | FIR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/kotlinx-serialization/kotlinx-serialization.k2/src/org/jetbrains/kotlinx/serialization/compiler/fir/SerializationFirResolveExtension.kt |
| kotlinx-serialization | SerializationFirSupertypesExtension - adds `GeneratedSerializer<T>` supertypes to `$serializer` (FirSupertypeGenerationExtension) | FIR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/kotlinx-serialization/kotlinx-serialization.k2/src/org/jetbrains/kotlinx/serialization/compiler/fir/SerializationFirSupertypesExtension.kt |
| kotlinx-serialization | FirSerializationCheckersComponent - 30+ diagnostic checks (FirAdditionalCheckersExtension) | FIR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/kotlinx-serialization/kotlinx-serialization.k2/src/org/jetbrains/kotlinx/serialization/compiler/fir/checkers/FirSerializationCheckersComponent.kt |
| kotlinx-serialization | FirSerializationMetadataSerializerPlugin - saves property order to metadata (FirMetadataSerializerPlugin) | FIR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/kotlinx-serialization/kotlinx-serialization.k2/src/org/jetbrains/kotlinx/serialization/compiler/fir/FirSerializationMetadataSerializerPlugin.kt |
| kotlinx-serialization | SerializationLoweringExtension - generates IR code for serializer classes (IrGenerationExtension) | IR | both | https://github.com/JetBrains/kotlin/blob/master/plugins/kotlinx-serialization/kotlinx-serialization.backend/src/org/jetbrains/kotlinx/serialization/compiler/extensions/SerializationLoweringExtension.kt |
| kotlinx-serialization | SerializationJvmIrIntrinsicSupport - optimizes `serializer<T>` at compile time on JVM (IrIntrinsicExtension) | IR (JVM) | both | https://github.com/JetBrains/kotlin/blob/master/plugins/kotlinx-serialization/kotlinx-serialization.backend/src/org/jetbrains/kotlinx/serialization/compiler/backend/ir/SerializationJvmIrIntrinsicSupport.kt |
| kotlinx-serialization | SerializationResolveExtension - K1 synthetic member resolution (SyntheticResolveExtension) | Analysis (K1) | K1 | https://github.com/JetBrains/kotlin/blob/master/plugins/kotlinx-serialization/kotlinx-serialization.k1/src/org/jetbrains/kotlinx/serialization/compiler/extensions/SerializationResolveExtension.kt |
| kotlinx-serialization | SerializationDescriptorSerializerPlugin - K1 descriptor serialization (DescriptorSerializerPlugin) | Analysis (K1) | K1 | https://github.com/JetBrains/kotlin/blob/master/plugins/kotlinx-serialization/kotlinx-serialization.k1/src/org/jetbrains/kotlinx/serialization/compiler/extensions/SerializationDescriptorSerializerPlugin.kt |
| kotlinx-serialization | SerializationPluginDeclarationChecker - K1 diagnostic checker (StorageComponentContainerContributor) | Analysis (K1) | K1 | https://github.com/JetBrains/kotlin/blob/master/plugins/kotlinx-serialization/kotlinx-serialization.k1/src/org/jetbrains/kotlinx/serialization/compiler/diagnostic/SerializationPluginDeclarationChecker.kt |
| parcelize | FirParcelizeDeclarationGenerator - generates Parcelable member declarations (FirDeclarationGenerationExtension) | FIR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/parcelize/parcelize-compiler/parcelize.k2/src/org/jetbrains/kotlin/parcelize/fir/FirParcelizeDeclarationGenerator.kt |
| parcelize | FirParcelizeCheckersExtension - Parcelize diagnostic checkers (FirAdditionalCheckersExtension) | FIR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/parcelize/parcelize-compiler/parcelize.k2/src/org/jetbrains/kotlin/parcelize/fir/FirParcelizeCheckersExtension.kt |
| parcelize | ParcelizeFirIrGeneratorExtension - generates K2 Parcelable IR code (IrGenerationExtension) | IR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/parcelize/parcelize-compiler/parcelize.backend/src/org/jetbrains/kotlin/parcelize/ParcelizeFirIrGeneratorExtension.kt |
| parcelize | ParcelizeIrGeneratorExtension - generates K1 Parcelable IR code (IrGenerationExtension) | IR | K1 | https://github.com/JetBrains/kotlin/blob/master/plugins/parcelize/parcelize-compiler/parcelize.backend/src/org/jetbrains/kotlin/parcelize/ParcelizeIrGeneratorExtension.kt |
| parcelize | ParcelizeResolveExtension - K1 synthetic member resolution (SyntheticResolveExtension) | Analysis (K1) | K1 | https://github.com/JetBrains/kotlin/blob/master/plugins/parcelize/parcelize-compiler/parcelize.k1/src/org/jetbrains/kotlin/parcelize/ParcelizeResolveExtension.kt |
| parcelize | ParcelizeDeclarationChecker - K1 declaration checker (StorageComponentContainerContributor) | Analysis (K1) | K1 | https://github.com/JetBrains/kotlin/blob/master/plugins/parcelize/parcelize-compiler/parcelize.k1/src/org/jetbrains/kotlin/parcelize/ParcelizeDeclarationChecker.kt |
| power-assert | PowerAssertCheckersExtension - diagnostic checkers at power-assert call sites (FirAdditionalCheckersExtension) | FIR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/power-assert/power-assert-compiler/power-assert.frontend/src/org/jetbrains/kotlin/powerassert/PowerAssertCheckersExtension.kt |
| power-assert | PowerAssertIrGenerationExtension - IR transform rewriting assert expressions with diagrams (IrGenerationExtension) | IR | both | https://github.com/JetBrains/kotlin/blob/master/plugins/power-assert/power-assert-compiler/power-assert.backend/src/org/jetbrains/kotlin/powerassert/PowerAssertIrGenerationExtension.kt |
| sam-with-receiver | FirSamWithReceiverConventionTransformer - converts first SAM interface param into receiver (FirSamConversionTransformerExtension) | FIR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/sam-with-receiver/sam-with-receiver.k2/src/org/jetbrains/kotlin/samWithReceiver/k2/FirSamWithReceiverConventionTransformer.kt |
| sam-with-receiver | SamWithReceiverResolverExtension - K1 SAM receiver conversion (StorageComponentContainerContributor) | Analysis (K1) | K1 | https://github.com/JetBrains/kotlin/blob/master/plugins/sam-with-receiver/sam-with-receiver.k1/src/org/jetbrains/kotlin/samWithReceiver/SamWithReceiverResolverExtension.kt |
| lombok | LombokService - parses lombok.config and provides session service (FirSessionComponent) | FIR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/lombok/lombok.k2/src/org/jetbrains/kotlin/lombok/k2/config/LombokService.kt |
| lombok | AccessorGenerator - generates `@Getter`/`@Setter` accessors (FirDeclarationGenerationExtension) | FIR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/lombok/lombok.k2/src/org/jetbrains/kotlin/lombok/k2/generators/AccessorGenerator.kt |
| lombok | WithGenerator - generates `@With` methods (FirDeclarationGenerationExtension) | FIR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/lombok/lombok.k2/src/org/jetbrains/kotlin/lombok/k2/generators/WithGenerator.kt |
| lombok | LombokConstructorsGenerator - generates `@NoArgsConstructor`/`@AllArgsConstructor` etc. (FirDeclarationGenerationExtension) | FIR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/lombok/lombok.k2/src/org/jetbrains/kotlin/lombok/k2/generators/LombokConstructorsGenerator.kt |
| lombok | BuilderGenerator - generates `@Builder` classes and methods (FirDeclarationGenerationExtension) | FIR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/lombok/lombok.k2/src/org/jetbrains/kotlin/lombok/k2/generators/BuilderGenerator.kt |
| lombok | SuperBuilderGenerator - generates `@SuperBuilder` super-builders (FirDeclarationGenerationExtension) | FIR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/lombok/lombok.k2/src/org/jetbrains/kotlin/lombok/k2/generators/SuperBuilderGenerator.kt |
| lombok | DeclarationWithValueAnnStatusTransformer - updates status of `@Value`-annotated classes (FirStatusTransformerExtension) | FIR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/lombok/lombok.k2/src/org/jetbrains/kotlin/lombok/k2/generators/DeclarationWithValueAnnStatusTransformer.kt |
| lombok | LombokResolveExtension - K1 synthetic Java resolution (SyntheticJavaResolveExtension) | Analysis (K1) | K1 | https://github.com/JetBrains/kotlin/blob/master/plugins/lombok/lombok.k1/src/org/jetbrains/kotlin/lombok/LombokResolveExtension.kt |
| kapt | FirKaptAnalysisHandlerExtension - FIR analysis handler for annotation processing (FirAnalysisHandlerExtension) | FIR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/kapt/kapt-compiler/src/org/jetbrains/kotlin/kapt/FirKaptAnalysisHandlerExtension.kt |
| compose | ComposableFunctionTypeKindExtension - registers `@Composable` function types (FirFunctionTypeKindExtension) | FIR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/compose/compiler-hosted/src/main/java/androidx/compose/compiler/plugins/kotlin/k2/ComposeFirExtensions.kt |
| compose | ComposeFirCheckersExtension - Composable diagnostic checkers (FirAdditionalCheckersExtension) | FIR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/compose/compiler-hosted/src/main/java/androidx/compose/compiler/plugins/kotlin/k2/ComposeFirExtensions.kt |
| compose | ComposableCallChecker - K1 `@Composable` call checker (StorageComponentContainerContributor) | Analysis (K1) | K1 | https://github.com/JetBrains/kotlin/blob/master/plugins/compose/compiler-hosted/src/main/java/androidx/compose/compiler/plugins/kotlin/k1/ComposableCallChecker.kt |
| compose | ComposableDeclarationChecker - K1 `@Composable` declaration checker (StorageComponentContainerContributor) | Analysis (K1) | K1 | https://github.com/JetBrains/kotlin/blob/master/plugins/compose/compiler-hosted/src/main/java/androidx/compose/compiler/plugins/kotlin/k1/ComposableDeclarationChecker.kt |
| compose | ComposableTargetChecker - K1 `@ComposableTarget` call checker (StorageComponentContainerContributor) | Analysis (K1) | K1 | https://github.com/JetBrains/kotlin/blob/master/plugins/compose/compiler-hosted/src/main/java/androidx/compose/compiler/plugins/kotlin/k1/ComposableTargetChecker.kt |
| compose | ComposableAnnotationChecker - K1 `@Composable` annotation checker (StorageComponentContainerContributor) | Analysis (K1) | K1 | https://github.com/JetBrains/kotlin/blob/master/plugins/compose/compiler-hosted/src/main/java/androidx/compose/compiler/plugins/kotlin/k1/ComposableAnnotationChecker.kt |
| compose | ComposeDiagnosticSuppressor - suppresses Compose diagnostics (DiagnosticSuppressor) | Analysis (K1) | K1 | https://github.com/JetBrains/kotlin/blob/master/plugins/compose/compiler-hosted/src/main/java/androidx/compose/compiler/plugins/kotlin/k1/ComposeDiagnosticSuppressor.kt |
| compose | ComposeTypeResolutionInterceptorExtension - intercepts type resolution for Compose (TypeResolutionInterceptor) | Analysis (K1) | K1 | https://github.com/JetBrains/kotlin/blob/master/plugins/compose/compiler-hosted/src/main/java/androidx/compose/compiler/plugins/kotlin/k1/ComposeTypeResolutionInterceptorExtension.kt |
| compose | ClassStabilityFieldSerializationPlugin - serializes stability info to metadata (DescriptorSerializerPlugin) | Analysis (K1) | both | https://github.com/JetBrains/kotlin/blob/master/plugins/compose/compiler-hosted/src/main/java/androidx/compose/compiler/plugins/kotlin/lower/ClassStabilityFieldSerializationPlugin.kt |
| compose | ComposeIrGenerationExtension - full Compose IR transform pipeline (IrGenerationExtension) | IR | both | https://github.com/JetBrains/kotlin/blob/master/plugins/compose/compiler-hosted/src/main/java/androidx/compose/compiler/plugins/kotlin/ComposeIrGenerationExtension.kt |
| compose | +-- ClassStabilityTransformer - attaches class stability field | IR | both | https://github.com/JetBrains/kotlin/blob/master/plugins/compose/compiler-hosted/src/main/java/androidx/compose/compiler/plugins/kotlin/lower/ClassStabilityTransformer.kt |
| compose | +-- ComposableFunInterfaceLowering - lowers Composable fun interfaces | IR | both | https://github.com/JetBrains/kotlin/blob/master/plugins/compose/compiler-hosted/src/main/java/androidx/compose/compiler/plugins/kotlin/lower/ComposableFunInterfaceLowering.kt |
| compose | +-- DurableFunctionKeyTransformer - generates durable function keys | IR | both | https://github.com/JetBrains/kotlin/blob/master/plugins/compose/compiler-hosted/src/main/java/androidx/compose/compiler/plugins/kotlin/lower/DurableFunctionKeyTransformer.kt |
| compose | +-- ComposableDefaultParamLowering - generates default parameter wrappers | IR | both | https://github.com/JetBrains/kotlin/blob/master/plugins/compose/compiler-hosted/src/main/java/androidx/compose/compiler/plugins/kotlin/lower/ComposableDefaultParamLowering.kt |
| compose | +-- ComposerLambdaMemoization - memoizes lambdas and wraps Composable lambdas | IR | both | https://github.com/JetBrains/kotlin/blob/master/plugins/compose/compiler-hosted/src/main/java/androidx/compose/compiler/plugins/kotlin/lower/ComposerLambdaMemoization.kt |
| compose | +-- ComposerParamTransformer - adds Composer parameter to Composable functions | IR | both | https://github.com/JetBrains/kotlin/blob/master/plugins/compose/compiler-hosted/src/main/java/androidx/compose/compiler/plugins/kotlin/lower/ComposerParamTransformer.kt |
| compose | +-- ComposableTargetAnnotationsTransformer - infers/applies `@ComposableTarget` annotations | IR | both | https://github.com/JetBrains/kotlin/blob/master/plugins/compose/compiler-hosted/src/main/java/androidx/compose/compiler/plugins/kotlin/lower/ComposableTargetAnnotationsTransformer.kt |
| compose | +-- ComposerIntrinsicTransformer - rewrites `currentComposer` to local parameter | IR | both | https://github.com/JetBrains/kotlin/blob/master/plugins/compose/compiler-hosted/src/main/java/androidx/compose/compiler/plugins/kotlin/lower/ComposerIntrinsicTransformer.kt |
| compose | +-- ComposableFunctionBodyTransformer - inserts group/skip handling in Composable bodies | IR | both | https://github.com/JetBrains/kotlin/blob/master/plugins/compose/compiler-hosted/src/main/java/androidx/compose/compiler/plugins/kotlin/lower/ComposableFunctionBodyTransformer.kt |
| compose | +-- LiveLiteralTransformer - generates Live Literal code | IR | both | https://github.com/JetBrains/kotlin/blob/master/plugins/compose/compiler-hosted/src/main/java/androidx/compose/compiler/plugins/kotlin/lower/LiveLiteralTransformer.kt |
| js-plain-objects | FirJsPlainObjectsCheckersComponent - validates `@JsPlainObject` (external interface only, no methods, supertype constraints; 5 diagnostics) (FirAdditionalCheckersExtension) | FIR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/js-plain-objects/compiler-plugin/js-plain-objects.k2/src/org/jetbrains/kotlinx/jso/compiler/fir/checkers/FirJsPlainObjectsCheckersComponent.kt |
| js-plain-objects | JsPlainObjectsFunctionsGenerator - synthesizes companion object, `invoke` factory, and `copy` functions (FirDeclarationGenerationExtension) | FIR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/js-plain-objects/compiler-plugin/js-plain-objects.k2/src/org/jetbrains/kotlinx/jso/compiler/fir/JsPlainObjectsFunctionsGenerator.kt |
| js-plain-objects | JsPlainObjectsPropertiesProvider - caches/provides `@JsPlainObject` interface properties (FirSessionComponent) | FIR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/js-plain-objects/compiler-plugin/js-plain-objects.k2/src/org/jetbrains/kotlinx/jso/compiler/fir/services/JsPlainObjectsPropertiesProvider.kt |
| js-plain-objects | JsObjectLoweringExtension - moves `invoke`/`copy` inline bodies to top-level functions and emits `js("...")` (IrGenerationExtension) | IR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/js-plain-objects/compiler-plugin/js-plain-objects.backend/src/org/jetbrains/kotlinx/jso/compiler/backend/JsObjectLoweringExtension.kt |
| KSP | ComponentRegistrar + AnalysisHandlerExtension (multi-round symbol processing on K1) | Analysis (K1) | K1 | https://github.com/google/ksp/blob/1.9.25-1.0.20/compiler-plugin/src/main/kotlin/com/google/devtools/ksp/KotlinSymbolProcessingExtension.kt |
| KSP | ResolverImpl (K1 symbol resolution engine: annotations, types, overrides) | Analysis (K1) | K1 | https://github.com/google/ksp/blob/1.9.25-1.0.20/compiler-plugin/src/main/kotlin/com/google/devtools/ksp/processing/impl/ResolverImpl.kt |
| KSP | IncrementalContext (K1 incremental change tracking) | Analysis (K1) | K1 | https://github.com/google/ksp/blob/1.9.25-1.0.20/compiler-plugin/src/main/kotlin/com/google/devtools/ksp/IncrementalContext.kt |
| KSP | KSP2 standalone processing engine (Analysis API-based, no CompilerPluginRegistrar, runs as Gradle task) | Analysis API | K2 | https://github.com/google/ksp/blob/main/kotlin-analysis-api/src/main/kotlin/com/google/devtools/ksp/impl/KotlinSymbolProcessing.kt |
| KSP | KSP2 ResolverAAImpl (Analysis API-based symbol resolution) | Analysis API | K2 | https://github.com/google/ksp/blob/main/kotlin-analysis-api/src/main/kotlin/com/google/devtools/ksp/impl/ResolverAAImpl.kt |
| atomicfu | AtomicfuPropertyChecker - checks visibility of atomicfu properties (FirAdditionalCheckersExtension) | FIR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/atomicfu/atomicfu-compiler/src/org/jetbrains/kotlinx/atomicfu/compiler/diagnostic/AtomicfuPropertyChecker.kt |
| atomicfu | AtomicfuAtomicRefToPrimitiveCallChecker - warns when passing primitive types to `AtomicRef` (FirAdditionalCheckersExtension) | FIR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/atomicfu/atomicfu-compiler/src/org/jetbrains/kotlinx/atomicfu/compiler/diagnostic/AtomicfuAtomicRefToPrimitiveCallChecker.kt |
| atomicfu | AtomicfuLoweringExtension - dispatches platform-specific IR transforms (IrGenerationExtension) | IR | both | https://github.com/JetBrains/kotlin/blob/master/plugins/atomicfu/atomicfu-compiler/src/org/jetbrains/kotlinx/atomicfu/compiler/extensions/AtomicfuLoweringExtension.kt |
| atomicfu | AtomicfuJvmIrTransformer - JVM atomic property transform | IR (JVM) | both | https://github.com/JetBrains/kotlin/blob/master/plugins/atomicfu/atomicfu-compiler/src/org/jetbrains/kotlinx/atomicfu/compiler/backend/jvm/AtomicfuJvmIrTransformer.kt |
| atomicfu | AtomicfuJsIrTransformer - JS atomic property transform | IR (JS) | both | https://github.com/JetBrains/kotlin/blob/master/plugins/atomicfu/atomicfu-compiler/src/org/jetbrains/kotlinx/atomicfu/compiler/backend/js/AtomicfuJsIrTransformer.kt |
| atomicfu | AtomicfuNativeIrTransformer - Native atomic property transform | IR (Native) | both | https://github.com/JetBrains/kotlin/blob/master/plugins/atomicfu/atomicfu-compiler/src/org/jetbrains/kotlinx/atomicfu/compiler/backend/native/AtomicfuNativeIrTransformer.kt |
| koin | FirDeclarationGenerationExtension - synthesizes module extension functions | FIR | K2 | https://github.com/InsertKoinIO/koin-compiler-plugin/tree/main/koin-compiler-plugin |
| koin | FirAdditionalCheckersExtension - records lookups for IC | FIR | K2 | https://github.com/InsertKoinIO/koin-compiler-plugin/tree/main/koin-compiler-plugin |
| koin | IrGenerationExtension - multi-phase IR transform (DSL `single<T>` -> constructor injection, annotations, `startKoin`, compile safety, `@Monitor` wrapping) | IR | K2 | https://github.com/InsertKoinIO/koin-compiler-plugin/tree/main/koin-compiler-plugin |
| anvil | AnalysisHandlerExtension - generates Dagger modules from `@ContributesTo` and restarts analysis | Analysis (K1) | K1 (supportsK2=true flag) | https://github.com/square/anvil/tree/main/compiler |
| anvil | IrGenerationExtension - merges `@MergeComponent` contributions | IR | K1 (supportsK2=true flag) | https://github.com/square/anvil/tree/main/compiler |
| metro | FirDeclarationGenerationExtension - registers 7 generators as a composite (DI declaration gen) | FIR | K2 | https://github.com/ZacSweers/metro/tree/main/compiler |
| metro | FirSupertypeGenerationExtension - 2 supertype generators | FIR | K2 | https://github.com/ZacSweers/metro/tree/main/compiler |
| metro | FirAdditionalCheckersExtension - DI checkers | FIR | K2 | https://github.com/ZacSweers/metro/tree/main/compiler |
| metro | FirStatusTransformerExtension - status transformations | FIR | K2 | https://github.com/ZacSweers/metro/tree/main/compiler |
| metro | FirExtensionSessionComponent - session component | FIR | K2 | https://github.com/ZacSweers/metro/tree/main/compiler |
| metro | IrGenerationExtension - 8 transformers generating DI graph implementations | IR | K2 | https://github.com/ZacSweers/metro/tree/main/compiler |
| moshi-ir | IrGenerationExtension - synthesizes `JsonAdapter` in IR for `@JsonClass` (including sealed adapters) | IR | K2 | https://github.com/ZacSweers/MoshiX/tree/main/moshi-ir |
| redacted | FirAdditionalCheckersExtension - validates `@Redacted` usage | FIR | K2 | https://github.com/ZacSweers/redacted-compiler-plugin/tree/main/redacted-compiler-plugin |
| redacted | FirExtensionSessionComponent - manages session config | FIR | K2 | https://github.com/ZacSweers/redacted-compiler-plugin/tree/main/redacted-compiler-plugin |
| redacted | IrGenerationExtension - rewrites `toString` | IR | K2 | https://github.com/ZacSweers/redacted-compiler-plugin/tree/main/redacted-compiler-plugin |
| debuglog | IrGenerationExtension + DebugLogTransformer - inserts entry/exit logging | IR | K1 (ComponentRegistrar) | https://github.com/bnorm/debuglog (note: BraisGabin/DebugLog does not exist; bnorm/debuglog is canonical) |
| zipline | IrGenerationExtension - bridge code generation (AdapterGenerator, AddAdapterArgumentRewriter, CallAdapterConstructorRewriter) | IR | K2 | https://github.com/cashapp/zipline/tree/trunk/zipline-kotlin-plugin |
| arrow-optics | FirDeclarationGenerationExtension - companion object generation (Optics codegen) | FIR | K2 | https://github.com/arrow-kt/arrow/tree/main/arrow-libs/optics/arrow-optics-compiler-plugin |
| back-in-time | FirSupertypeGenerationExtension - adds supertypes | FIR | K2 | https://github.com/kitakkun/back-in-time-plugin/tree/master/compiler |
| back-in-time | FirDeclarationGenerationExtension - generates member declarations | FIR | K2 | https://github.com/kitakkun/back-in-time-plugin/tree/master/compiler |
| back-in-time | FirAdditionalCheckersExtension - checkers | FIR | K2 | https://github.com/kitakkun/back-in-time-plugin/tree/master/compiler |
| back-in-time | IrGenerationExtension - 5 transformers for state recording and restoration | IR | K2 | https://github.com/kitakkun/back-in-time-plugin/tree/master/compiler |
| kondition | FirAdditionalCheckersExtension - 4 checkers validating annotation usage | FIR | K2 | https://github.com/kitakkun/Kondition/tree/master/compiler |
| kondition | IrGenerationExtension - 2 transformers inserting validation code | IR | K2 | https://github.com/kitakkun/Kondition/tree/master/compiler |
| suspend-kontext | FirAdditionalCheckersExtension - 3 checkers validating suspend context usage | FIR | K2 | https://github.com/kitakkun/suspend-kontext/tree/master/compiler |
| suspend-kontext | IrGenerationExtension - 1 transformer injecting coroutine context | IR | K2 | https://github.com/kitakkun/suspend-kontext/tree/master/compiler |
| aspectk | FirAdditionalCheckersExtension - 2 checkers validating aspect definitions | FIR | K2 | https://github.com/kitakkun/AspectK/tree/master/compiler |
| aspectk | IrGenerationExtension - 3 transformers for AOP weaving | IR | K2 | https://github.com/kitakkun/AspectK/tree/master/compiler |
| assign-plugin | FirAssignExpressionAltererExtension - rewrites `=` assignment on `val` to `assign` | FIR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/assign-plugin/assign-plugin.k2/src/org/jetbrains/kotlin/assignment/plugin/k2/FirAssignmentPluginAssignAltererExtension.kt |
| assign-plugin | FirAdditionalCheckersExtension - checks `assign` returns `Unit` and reports resolution errors | FIR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/assign-plugin/assign-plugin.k2/src/org/jetbrains/kotlin/assignment/plugin/k2/FirAssignmentPluginCheckersExtension.kt |
| assign-plugin | FirExtensionSessionComponent - annotation matching service (recursive supertype check) | FIR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/assign-plugin/assign-plugin.k2/src/org/jetbrains/kotlin/assignment/plugin/k2/FirAssignAnnotationMatchingService.kt |
| assign-plugin | AssignResolutionAltererExtension - K1 assignment alterer | Analysis (K1) | K1 | https://github.com/JetBrains/kotlin/blob/master/plugins/assign-plugin/assign-plugin.k1/src/org/jetbrains/kotlin/assignment/plugin/k1/ValueContainerAssignResolutionAltererExtension.kt |
| jvm-abi-gen | ClassGeneratorExtension - collects ABI info (visibility/inline) across compiled classes | IR (backend) | both | https://github.com/JetBrains/kotlin/blob/master/plugins/jvm-abi-gen/src/org/jetbrains/kotlin/jvm/abi/JvmAbiClassBuilderInterceptor.kt |
| jvm-abi-gen | ClassFileFactoryFinalizerExtension - emits ABI JAR (strips private members, replaces non-inline bodies with `throw null`, strips Kotlin Metadata) | IR (backend) | both | https://github.com/JetBrains/kotlin/blob/master/plugins/jvm-abi-gen/src/org/jetbrains/kotlin/jvm/abi/JvmAbiOutputExtension.kt |
| kotlin-dataframe | FirFunctionCallRefinementExtension - refines DataFrame call return types via compile-time schema inference | FIR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/kotlin-dataframe/kotlin-dataframe.k2/src/org/jetbrains/kotlinx/dataframe/plugin/extensions/FunctionCallTransformer.kt |
| kotlin-dataframe | FirExpressionResolutionExtension - injects implicit extension receivers for DataFrame/DataRow | FIR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/kotlin-dataframe/kotlin-dataframe.k2/src/org/jetbrains/kotlinx/dataframe/plugin/extensions/ReturnTypeBasedReceiverInjector.kt |
| kotlin-dataframe | FirDeclarationGenerationExtension - generates top-level extension properties from `@DataSchema` | FIR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/kotlin-dataframe/kotlin-dataframe.k2/src/org/jetbrains/kotlinx/dataframe/plugin/extensions/TopLevelExtensionsGenerator.kt |
| kotlin-dataframe | FirDeclarationGenerationExtension - generates members for local schema/scope classes | FIR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/kotlin-dataframe/kotlin-dataframe.k2/src/org/jetbrains/kotlinx/dataframe/plugin/extensions/TokenContentGenerator.kt |
| kotlin-dataframe | FirSupertypeGenerationExtension - adds `DataRowSchema` supertype to `@DataSchema` classes | FIR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/kotlin-dataframe/kotlin-dataframe.k2/src/org/jetbrains/kotlinx/dataframe/plugin/extensions/DataRowSchemaSupertype.kt |
| kotlin-dataframe | FirAdditionalCheckersExtension - validates casts, warns on inline DataFrame use, checks `@DataSchema` declarations | FIR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/kotlin-dataframe/kotlin-dataframe.k2/src/org/jetbrains/kotlinx/dataframe/plugin/extensions/ExpressionAnalysisAdditionalChecker.kt |
| kotlin-dataframe | IrGenerationExtension - fills getter bodies of FIR-generated properties (column access) | IR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/kotlin-dataframe/kotlin-dataframe.backend/src/org/jetbrains/kotlinx/dataframe/plugin/extensions/IrBodyFiller.kt |
| scripting | FirScriptConfiguratorExtension - configures FIR build from script definitions (implicit receivers, params, result property) | FIR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/scripting/scripting-compiler/src/org/jetbrains/kotlin/scripting/compiler/plugin/services/FirScriptConfigurationExtensionImpl.kt |
| scripting | FirExtensionSessionComponent - script definition provider service | FIR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/scripting/scripting-compiler/src/org/jetbrains/kotlin/scripting/compiler/plugin/services/FirScriptDefinitionProviderService.kt |
| scripting | FirSamConversionTransformerExtension - SAM-with-receiver conversion for script definitions | FIR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/scripting/scripting-compiler/src/org/jetbrains/kotlin/scripting/compiler/plugin/FirScriptingSamWithReceiverExtensionRegistrar.kt |
| scripting | CollectAdditionalSourceFilesExtension - collects imported scripts (recursive resolution, topological sort) | FIR | K2 | https://github.com/JetBrains/kotlin/blob/master/plugins/scripting/scripting-compiler/src/org/jetbrains/kotlin/scripting/compiler/plugin/fir/CollectAdditionalScriptSourcesExtension.kt |
| scripting | IrGenerationExtension - ScriptsToClassesLowering (lowers script IR to class-based IR) | IR | both | https://github.com/JetBrains/kotlin/blob/master/plugins/scripting/scripting-compiler/src/org/jetbrains/kotlin/scripting/compiler/plugin/extensions/ScriptLoweringExtension.kt |
| scripting | IrGenerationExtension - ReplSnippetsToClassesLowering (lowers REPL snippets to classes) | IR | both | https://github.com/JetBrains/kotlin/blob/master/plugins/scripting/scripting-compiler/src/org/jetbrains/kotlin/scripting/compiler/plugin/extensions/ReplLoweringExtension.kt |
| scripting | SyntheticResolveExtension - K1 script property resolution | Analysis (K1) | K1 | https://github.com/JetBrains/kotlin/blob/master/plugins/scripting/scripting-compiler/src/org/jetbrains/kotlin/scripting/compiler/plugin/extensions/ScriptingResolveExtension.kt |

## Notes

### Projects That Are Not Compiler Plugins (Confirmed via Survey)

| Name | Reality |
|---|---|
| no-copy (KopyKat) | A KSP processor, not a Kotlin compiler plugin |
| Molecule | Compose runtime library only; contains no compiler plugin |
| Arrow Analysis (`arrow-libs/core`) | `core` has no compiler plugin; `arrow-optics-compiler-plugin` is the Optics plugin |

### Common K2 Extension Points Summary

| Extension Point | Purpose | Plugins Using It |
|---|---|---|
| `FirAdditionalCheckersExtension` | Validation and diagnostics | serialization, parcelize, power-assert, atomicfu, compose, redacted, metro, kondition, suspend-kontext, aspectk, back-in-time, koin, noarg, js-plain-objects, assign-plugin, kotlin-dataframe |
| `FirDeclarationGenerationExtension` | Synthesizing member/class declarations | serialization, parcelize, noarg, lombok, metro, koin, arrow-optics, back-in-time, js-plain-objects, kotlin-dataframe |
| `IrGenerationExtension` | Generating or transforming IR bodies | almost all plugins |
| `FirStatusTransformerExtension` | Modifying class/member status (e.g., `open`) | allopen, lombok, metro |
| `FirSupertypeGenerationExtension` | Adding supertypes | serialization, metro, back-in-time, kotlin-dataframe |
| `FirExtensionSessionComponent` | Session-scoped services/state | redacted, metro, lombok, js-plain-objects, assign-plugin, compose, scripting |
| `FirSamConversionTransformerExtension` | Customizing SAM conversions | sam-with-receiver, scripting |
| `FirFunctionTypeKindExtension` | Registering custom function types | compose |
| `FirMetadataSerializerPlugin` | Persisting custom metadata | serialization |
| `FirAssignExpressionAltererExtension` | Rewriting assignment expressions | assign-plugin |
| `FirFunctionCallRefinementExtension` | Refining call return types | kotlin-dataframe |
| `FirExpressionResolutionExtension` | Injecting implicit receivers | kotlin-dataframe |
| `FirScriptConfiguratorExtension` | Configuring script FIR builds | scripting |
| `FirAnalysisHandlerExtension` | Full interception of the analysis phase | kapt |
| `ClassGeneratorExtension` | Intercepting JVM backend class generation | jvm-abi-gen |
| `ClassFileFactoryFinalizerExtension` | Post-processing class files after compilation | jvm-abi-gen |
