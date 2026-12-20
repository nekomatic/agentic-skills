# noarg / allopen / sam-with-receiver Details

## Contents

- [noarg](#noarg)
- [allopen](#allopen)
- [sam-with-receiver](#sam-with-receiver)
- [Common Pattern Summary](#common-pattern-summary)

> Surveyed directly from the implementation of these three plugins in the official Kotlin repository (`JetBrains/kotlin`).

---

## noarg

### Registration Entry Point

- File: `https://github.com/JetBrains/kotlin/blob/master/plugins/noarg/noarg-cli/src/NoArgPlugin.kt`
- Class: `NoArgComponentRegistrar` (`CompilerPluginRegistrar`)
- `supportsK2 = true`
- Registrations:
 - `StorageComponentContainerContributor` -> `CliNoArgComponentContainerContributor` (registers `CliNoArgDeclarationChecker` on JVM only)
 - `FirExtensionRegistrar` -> `FirNoArgExtensionRegistrar`
 - `IrGenerationExtension` -> `NoArgConstructorBodyIrGenerationExtension` on K2, `NoArgFullConstructorIrGenerationExtension` on K1

### Command-Line Options (`NoArgCommandLineProcessor`)

| Option Name | Type | Description |
|---|---|---|
| `annotation` | `List<String>` | FQNs of annotations triggering no-arg generation |
| `preset` | `List<String>` | Preset name (currently `jpa` only) |
| `invokeInitializers` | `Boolean` | Whether the generated constructor runs instance initializers |

**`jpa` preset**: `javax.persistence.Entity`, `javax.persistence.Embeddable`, `javax.persistence.MappedSuperclass`, and the matching 3 `jakarta.persistence.*` annotations (6 total).

### Component Details

#### `FirNoArgExtensionRegistrar` (FIR / K2)

- File: `https://github.com/JetBrains/kotlin/blob/master/plugins/noarg/noarg-k2/src/FirNoArgExtensionRegistrar.kt`
- **Base / interface**: `FirExtensionRegistrar`
- **Overridden method**: `ExtensionRegistrarContext.configurePlugin`
- **Registrations**:
 - `FirNoArgPredicateMatcher.getFactory(...)` -- annotation matching service
 - `::FirNoArgConstructorGenerator` -- constructor generator
 - `::FirNoArgCheckers` -- diagnostic checkers
 - `registerDiagnosticContainers(KtErrorsNoArg)` -- diagnostic container

#### `FirNoArgPredicateMatcher` (FIR / K2)

- File: `https://github.com/JetBrains/kotlin/blob/master/plugins/noarg/noarg-k2/src/FirNoArgPredicateMatcher.kt`
- **Base / interface**: `AbstractSimpleClassPredicateMatchingService`
- **Behavior**:
 - Builds a `DeclarationPredicate` with `annotated(fqNames) or metaAnnotated(fqNames, includeItself = true)`.
 - Matches both direct annotations and meta-annotations.
 - Exposed via the `FirSession.noArgPredicateMatcher` extension property.

#### `FirNoArgConstructorGenerator` (FIR / K2)

- File: `https://github.com/JetBrains/kotlin/blob/master/plugins/noarg/noarg-k2/src/FirNoArgConstructorGenerator.kt`
- **Base / interface**: `FirDeclarationGenerationExtension`
- **Overridden methods**:
 - `getCallableNamesForClass(classSymbol, context)` -- returns `{<init>}` for `FirRegularClassSymbol`
 - `generateConstructors(context)` -- constructor generation body
- **Behavior**:
 1. Guards with `shouldGenerateNoArgConstructor`:
 - `FirRegularClassSymbol` with `classKind == CLASS`
 - Annotated with a NoArg annotation
 - Not an `inner` or `local` class
 - Does not already have a zero-arg constructor (including all-default-arg or `@JvmOverloads` constructors)
 - Superclass either has a zero-arg constructor or is itself annotated with NoArg
 2. Creates constructor via `createConstructor(isPrimary = false, generateDelegatedNoArgConstructorCall = false)`.
 3. Controls visibility via `configureDeprecation`:
 - Adds `@kotlin.Deprecated(level = HIDDEN)` -> prevents direct calls from Kotlin code.
 - Adds `@java.lang.Deprecated` (when available) -> keeps the constructor callable from Java without JVM synthetic marker.
 - This dual-annotation strategy addresses KT-80633 / KT-80649.

#### `FirNoArgCheckers` / `FirNoArgDeclarationChecker` (FIR / K2)

- File: `https://github.com/JetBrains/kotlin/blob/master/plugins/noarg/noarg-k2/src/FirNoArgCheckersComponent.kt`
 / `https://github.com/JetBrains/kotlin/blob/master/plugins/noarg/noarg-k2/src/FirNoArgDeclarationChecker.kt`
- **Base / interface**:
 - `FirNoArgCheckers`: `FirAdditionalCheckersExtension`
 - `FirNoArgDeclarationChecker`: `FirRegularClassChecker(MppCheckerKind.Common)`
- **Overridden method**: `check(declaration: FirRegularClass)`
- **Behavior**:
 - Returns early if `classKind != CLASS`.
 - For annotated classes:
 - `isInner` -> reports `NOARG_ON_INNER_CLASS_ERROR`
 - `isLocal` -> reports `NOARG_ON_LOCAL_CLASS_ERROR`
 - Superclass has no zero-arg constructor and no NoArg annotation -> reports `NO_NOARG_CONSTRUCTOR_IN_SUPERCLASS`
- **Diagnostics** (`KtErrorsNoArg` / `DefaultErrorMessagesNoArg`):
 | Diagnostic | Severity | Message |
 |---|---|---|
 | `NO_NOARG_CONSTRUCTOR_IN_SUPERCLASS` | ERROR | `Zero-argument constructor was not found in the superclass` |
 | `NOARG_ON_INNER_CLASS_ERROR` | ERROR | `Noarg constructor generation is not possible for inner classes` |
 | `NOARG_ON_LOCAL_CLASS_ERROR` | ERROR | `Noarg constructor generation is not possible for local classes` |

#### `CliNoArgDeclarationChecker` / `AbstractNoArgDeclarationChecker` (K1)

- File: `https://github.com/JetBrains/kotlin/blob/master/plugins/noarg/noarg-cli/src/CliNoArgDeclarationChecker.kt`
- **Base / interface**: `DeclarationChecker`, `AnnotationBasedExtension`
- **Behavior**: Mirrors K2 logic on `DeclarationDescriptor`. Reports matching diagnostics from `ErrorsNoArg` (Java interface).

#### `NoArgConstructorBodyIrGenerationExtension` (IR / K2)

- File: `https://github.com/JetBrains/kotlin/blob/master/plugins/noarg/noarg-backend/src/NoArgConstructorBodyIrGenerationExtension.kt`
- **Base / interface**: `IrGenerationExtension`
- **Overridden method**: `generate(moduleFragment, pluginContext)`
- **Behavior**:
 - Traverses the module with `NoArgConstructorBodyIrGenerationTransformer` (`IrVisitorVoid`).
 - Processes only constructors with `origin == NO_ARG_CONSTRUCTOR_ORIGIN` (`IrDeclarationOrigin.GeneratedByPlugin(NoArgPluginKey)`).
 - Finds the superclass zero-arg constructor and fills the body via `generateNoArgConstructorBody`.
 - Overrides `visitBody` as a no-op to avoid touching local declarations.

#### `NoArgFullConstructorIrGenerationExtension` (IR / K1)

- File: `https://github.com/JetBrains/kotlin/blob/master/plugins/noarg/noarg-backend/src/NoArgFullConstructorIrGenerationExtension.kt`
- **Base / interface**: `IrGenerationExtension`
- **Behavior**:
 - Checks `needsNoargConstructor` in `visitClass`.
 - Because K1 does not pre-generate constructors in FIR, builds the constructor itself with `irFactory.buildConstructor {}` and adds it to `declarations`.
 - Uses a `noArgConstructors` cache map to avoid duplicate generation.

#### `generateNoArgConstructorBody` (IR Utility)

- File: `https://github.com/JetBrains/kotlin/blob/master/plugins/noarg/noarg-backend/src/noArgIrUtils.kt`
- **Behavior**:
 - Emits `IrDelegatingConstructorCallImpl` calling the super constructor.
 - Also appends `IrInstanceInitializerCallImpl` when `invokeInitializers = true`.

#### `NoArgPluginKey`

- File: `https://github.com/JetBrains/kotlin/blob/master/plugins/noarg/noarg-backend/src/NoArgPluginKey.kt`
- **Base / interface**: `GeneratedDeclarationKey`
- **Purpose**: Identifies FIR-generated constructors via `origin` during the IR pass (`toString = "KotlinNoArgPlugin"`).

---

## allopen

### Registration Entry Point

- File: `https://github.com/JetBrains/kotlin/blob/master/plugins/allopen/allopen-cli/src/AllOpenPlugin.kt`
- Class: `AllOpenComponentRegistrar` (`CompilerPluginRegistrar`)
- `supportsK2 = true`
- Registrations:
 - `DeclarationAttributeAltererExtension` -> `CliAllOpenDeclarationAttributeAltererExtension` (K1)
 - `FirExtensionRegistrar` -> `FirAllOpenExtensionRegistrar` (K2)

### Command-Line Options (`AllOpenCommandLineProcessor`)

| Option Name | Type | Description |
|---|---|---|
| `annotation` | `List<String>` | Target annotation FQNs |
| `preset` | `List<String>` | Preset names |

**Presets**:
- `spring`: `@Component`, `@Transactional`, `@Async`, `@Cacheable`, `@SpringBootTest`, `@Validated`
- `quarkus`: `@ApplicationScoped`, `@RequestScoped`
- `micronaut`: `@Around`, `@Introduction`, `@InterceptorBinding`, `@InterceptorBindingDefinitions`
- `jpa`: `@Entity`, `@Embeddable`, `@MappedSuperclass` (both `javax` and `jakarta`)

### Component Details

#### `FirAllOpenExtensionRegistrar` (FIR / K2)

- File: `https://github.com/JetBrains/kotlin/blob/master/plugins/allopen/allopen-k2/src/FirAllOpenExtensionRegistrar.kt`
- **Base / interface**: `FirExtensionRegistrar`
- **Overridden method**: `ExtensionRegistrarContext.configurePlugin`
- **Registrations**:
 - `::FirAllOpenStatusTransformer`
 - `FirAllOpenPredicateMatcher.getFactory(...)` -- annotation matching service

#### `FirAllOpenStatusTransformer` (FIR / K2)

- File: `https://github.com/JetBrains/kotlin/blob/master/plugins/allopen/allopen-k2/src/FirAllOpenStatusTransformer.kt`
- **Base / interface**: `FirStatusTransformerExtension`
- **Overridden methods**:
 - `needTransformStatus(declaration)` -- determines if declaration should be transformed
 - `transformStatus(status, declaration)` -- updates modality
- **Behavior**:
 - Skips Java/enhancement declarations (`declaration.isJavaOrEnhancement`).
 - `FirRegularClass`: `classKind == CLASS` and annotated.
 - `FirCallableDeclaration`: containing class matches and declaration is not local.
 - `transformStatus`:
 - `status.modality == null` -> sets `modality = OPEN, defaultModality = OPEN`.
 - `status.modality != null` -> sets only `defaultModality = OPEN` (preserves explicit `final`).

#### `FirAllOpenPredicateMatcher` (FIR / K2)

- File: `https://github.com/JetBrains/kotlin/blob/master/plugins/allopen/allopen-k2/src/FirAllOpenStatusTransformer.kt` (same file)
- **Base / interface**: `AbstractSimpleClassPredicateMatchingService`
- **Behavior**: Same `annotated(fqNames) or metaAnnotated(fqNames, includeItself = true)` predicate as `noarg`.

#### `CliAllOpenDeclarationAttributeAltererExtension` / `AbstractAllOpenDeclarationAttributeAltererExtension` (K1)

- File: `https://github.com/JetBrains/kotlin/blob/master/plugins/allopen/allopen-cli/src/AllOpenDeclarationAttributeAltererExtension.kt`
- **Base / interface**: `DeclarationAttributeAltererExtension`, `AnnotationBasedExtension`
- **Overridden method**: `refineDeclarationModality(...)`
- **Behavior**:
 - Returns `null` if `currentModality != FINAL`.
 - If the class (or containing class) carries a target annotation:
 - Keeps `Modality.FINAL` if an explicit `final` keyword is present.
 - Otherwise returns `Modality.OPEN`.
 - Test annotation constant: `ANNOTATIONS_FOR_TESTS = ["AllOpen", "AllOpen2", "test.AllOpen"]`.

---

## sam-with-receiver

### Registration Entry Point

- File: `https://github.com/JetBrains/kotlin/blob/master/plugins/sam-with-receiver/sam-with-receiver-cli/src/SamWithReceiverPlugin.kt`
- Class: `SamWithReceiverComponentRegistrar` (`CompilerPluginRegistrar`)
- `supportsK2 = true`
- Registrations:
 - `StorageComponentContainerContributor` -> `CliSamWithReceiverComponentContributor` (JVM only, registers `SamWithReceiverResolverExtension` for K1)
 - `FirExtensionRegistrar` -> `FirSamWithReceiverExtensionRegistrar` (K2)

### Command-Line Options (`SamWithReceiverCommandLineProcessor`)

| Option Name | Type | Description |
|---|---|---|
| `annotation` | `List<String>` | Target annotation FQNs |
| `preset` | `List<String>` | Preset names (currently empty: `emptyMap`) |

### Component Details

#### `FirSamWithReceiverExtensionRegistrar` (FIR / K2)

- File: `https://github.com/JetBrains/kotlin/blob/master/plugins/sam-with-receiver/sam-with-receiver-k2/src/FirSamWithReceiverExtensionRegistrar.kt`
- **Base / interface**: `FirExtensionRegistrar`
- **Overridden method**: `ExtensionRegistrarContext.configurePlugin`
- **Registrations**:
 - `::FirSamWithReceiverConventionTransformer.bind(annotations)` -- binds annotation list up front

#### `FirSamWithReceiverConventionTransformer` (FIR / K2)

- File: `https://github.com/JetBrains/kotlin/blob/master/plugins/sam-with-receiver/sam-with-receiver-k2/src/FirSamWithReceiverConventionTransformer.kt`
- **Base / interface**: `FirSamConversionTransformerExtension`
- **Overridden method**: `getCustomFunctionTypeForSamConversion(function: FirNamedFunction)`
- **Behavior**:
 1. Looks up the containing class symbol.
 2. Checks whether the class carries a target annotation.
 3. Returns `null` if the function has zero value parameters.
 4. Moves the first parameter to `receiverType` and keeps the rest as `parameters` via `createFunctionType`.
 - Example: `(A, B, C) -> R` becomes `A.(B, C) -> R`.

#### `SamWithReceiverResolverExtension` (K1)

- File: `https://github.com/JetBrains/kotlin/blob/master/plugins/sam-with-receiver/sam-with-receiver-cli/src/SamWithReceiverResolverExtension.kt`
- **Base / interface**: `SamWithReceiverResolver`, `AnnotationBasedExtension`
- **Overridden method**: `shouldConvertFirstSamParameterToReceiver(function: FunctionDescriptor)`
- **Behavior**:
 - Returns `true` if `containingDeclaration as? ClassDescriptor` carries a target annotation.
 - Plugs into K1 SAM conversion routing to convert the first parameter into a receiver.

---

## Common Pattern Summary

| Aspect | noarg | allopen | sam-with-receiver |
|---|---|---|---|
| `CompilerPluginRegistrar` | `NoArgComponentRegistrar` | `AllOpenComponentRegistrar` | `SamWithReceiverComponentRegistrar` |
| `supportsK2` | `true` | `true` | `true` |
| K2: FIR Registrar | `FirNoArgExtensionRegistrar` | `FirAllOpenExtensionRegistrar` | `FirSamWithReceiverExtensionRegistrar` |
| K2: Primary Extension | `FirDeclarationGenerationExtension` | `FirStatusTransformerExtension` | `FirSamConversionTransformerExtension` |
| K1: Extension | `StorageComponentContainerContributor` + `IrGenerationExtension` | `DeclarationAttributeAltererExtension` | `StorageComponentContainerContributor` |
| Annotation matching | `annotated or metaAnnotated` | `annotated or metaAnnotated` | Direct check on `resolvedAnnotationClassIds` |
| Diagnostics | Yes (3 ERRORs) | None | None |
| Presets | `jpa` | `spring`, `quarkus`, `micronaut`, `jpa` | None |

### Two Annotation Matching Patterns

**FIR PredicateMatcher approach** (`noarg` / `allopen`):

```kotlin
DeclarationPredicate.create {
    annotated(fqNames) or metaAnnotated(fqNames, includeItself = true)
}
```

- Subclasses `AbstractSimpleClassPredicateMatchingService`.
- Accessed via `FirSession.sessionComponentAccessor`.

**Direct check approach** (`sam-with-receiver` K2):

```kotlin
containingClassSymbol.resolvedAnnotationClassIds.any { it.asSingleFqName().asString() in annotations }
```

- No `PredicateMatcher`; checks annotations directly per function.

### Identifying FIR-Generated Constructors in IR (`noarg`)

```
FIR: createConstructor(key = NoArgPluginKey, ...)
         |
         v
IR: declaration.origin == IrDeclarationOrigin.GeneratedByPlugin(NoArgPluginKey)
         |
         v
    visitConstructor() fills the constructor body
```

In K1 (`NoArgFullConstructorIrGenerationExtension`), this mechanism does not exist, so IR both creates the constructor and emits its body.
