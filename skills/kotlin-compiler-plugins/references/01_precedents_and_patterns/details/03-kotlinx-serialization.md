# kotlinx.serialization Details

## Contents

- [Registration Entry Point](#registration-entry-point)
- [FIR Extension Registration (K2)](#fir-extension-registration-k2)
- [Component Details](#component-details)
- [Module Layout Summary](#module-layout-summary)
- [Processing Flow Overview](#processing-flow-overview)

## kotlinx.serialization

### Registration Entry Point

- File: [SerializationComponentRegistrar.kt](https://github.com/JetBrains/kotlin/blob/master/plugins/kotlinx-serialization/kotlinx-serialization.cli/src/org/jetbrains/kotlinx/serialization/compiler/extensions/SerializationComponentRegistrar.kt)
- Registrations:
 - `DescriptorSerializerPlugin.registerExtension(SerializationDescriptorSerializerPlugin)` -- K1 metadata export
 - `SyntheticResolveExtension.registerExtension(SerializationResolveExtension(...))` -- K1 synthetic members
 - `IrGenerationExtension.registerExtension(SerializationLoweringExtension(...))` -- IR transform (shared K1/K2)
 - `StorageComponentContainerContributor.registerExtension(SerializationPluginComponentContainerContributor)` -- K1 declaration checker
 - `FirExtensionRegistrar.registerExtension(FirSerializationExtensionRegistrar)` -- K2 FIR extensions
- `supportsK2 = true`

### FIR Extension Registration (K2)

- File: [FirSerializationExtensionRegistrar.kt](https://github.com/JetBrains/kotlin/blob/master/plugins/kotlinx-serialization/kotlinx-serialization.k2/src/org/jetbrains/kotlinx/serialization/compiler/fir/FirSerializationExtensionRegistrar.kt)
- Registrations:
 - `SerializationFirResolveExtension` -- FIR member generation
 - `SerializationFirSupertypesExtension` -- FIR supertype injection
 - `FirSerializationCheckersComponent` -- FIR checkers
 - `FirSerializationMetadataSerializerPlugin` -- FIR metadata export
 - `DependencySerializationInfoProvider` (service) -- runtime dependency info
 - `FirSerializablePropertiesProvider` (service) -- serializable property collector
 - `FirVersionReader` (service) -- runtime version reader
 - `ContextualSerializersProvider` (service) -- contextual serializer lookup
 - `registerDiagnosticContainers(FirSerializationErrors)` -- diagnostics

---

### Component Details

#### SerializationFirResolveExtension (FIR / K2)

- **Base / interface**: `FirDeclarationGenerationExtension(session)`
- **Overridden methods**:
 - `getNestedClassifiersNames` -- returns `Companion` and `$serializer` names for `@Serializable` classes
 - `generateNestedClassLikeDeclaration` -- emits FIR declarations for `Companion` or `$serializer`
 - `getCallableNamesForClass` -- returns `serializer`/`generatedSerializer` on Companion, and `serialize`/`deserialize`/`descriptor` etc. on `$serializer`
 - `generateFunctions` -- generates `serializer`, `serialize`, `deserialize`, `childSerializers`, `typeParamsSerializers`
 - `generateProperties` -- generates `descriptor` on `$serializer`
 - `generateConstructors` -- generates private default constructor on `$serializer` (plus public constructor when type params exist)
 - `FirDeclarationPredicateRegistrar.registerPredicates` -- registers `@Serializable`, `@MetaSerializable`, `@KeepGeneratedSerializer`
- **Behavior**:
 - Generates `Companion` (if absent) and nested `$serializer` implementing `GeneratedSerializer<T>` (object or class if generic).
 - Generates `generateSerializerFactoryVararg` when `SerializerFactory` is required (non-JVM targets).
 - Marks generated functions/properties `@JsExportIgnore` on JS.
- File: [SerializationFirResolveExtension.kt](https://github.com/JetBrains/kotlin/blob/master/plugins/kotlinx-serialization/kotlinx-serialization.k2/src/org/jetbrains/kotlinx/serialization/compiler/fir/SerializationFirResolveExtension.kt)

---

#### SerializationFirSupertypesExtension (FIR / K2)

- **Base / interface**: `FirSupertypeGenerationExtension(session)`
- **Overridden methods**:
 - `needTransformSupertypes` -- `true` for `@Serializer(for=...)` classes and non-JVM `@Serializable` objects/Companions
 - `computeAdditionalSupertypes` -- returns added supertypes
 - `FirDeclarationPredicateRegistrar.registerPredicates` -- registers `serializerFor`
- **Behavior**:
 - Adds `KSerializer<SomeClass>` supertype to `@Serializer(for=SomeClass::class)`.
 - On non-JVM targets, adds `SerializerFactory` to `@Serializable` objects/Companions for `serializer` overload resolution (JVM uses access control instead).
- File: [SerializationFirSupertypesExtension.kt](https://github.com/JetBrains/kotlin/blob/master/plugins/kotlinx-serialization/kotlinx-serialization.k2/src/org/jetbrains/kotlinx/serialization/compiler/fir/SerializationFirSupertypesExtension.kt)

---

#### FirSerializationCheckersComponent (FIR / K2)

- **Base / interface**: `FirAdditionalCheckersExtension(session)`
- **Registrations**:
 - `declarationCheckers.classCheckers`: `FirSerializationPluginClassChecker`
 - `expressionCheckers.functionCallCheckers`: `FirSerializationPluginCallChecker`
- File: [FirSerializationCheckersComponent.kt](https://github.com/JetBrains/kotlin/blob/master/plugins/kotlinx-serialization/kotlinx-serialization.k2/src/org/jetbrains/kotlinx/serialization/compiler/fir/checkers/FirSerializationCheckersComponent.kt)

---

#### FirSerializationPluginClassChecker (FIR / K2)

- **Base / interface**: `FirClassChecker(MppCheckerKind.Common)`
- **Checks performed**:
 - `checkMetaSerializableApplicable` -- `@MetaSerializable` only on annotation classes
 - `checkInheritableSerialInfoNotRepeatable` -- forbid combining `@InheritableSerialInfo` and `@Repeatable`
 - `checkEnum` -- duplicate serial names on enum entries
 - `checkExternalSerializer` -- validity of `@Serializer(for=...)`
 - `checkKeepGeneratedSerializer` -- constraints on `@KeepGeneratedSerializer`
 - `buildSerializableProperties` -> `checkCorrectTransientAnnotationIsUsed`
 - `checkProtobufProperties` -- duplicate `@ProtoNumber`
 - `checkTransients` -- `@Transient` properties must have initializers
 - `analyzePropertiesSerializers` -- verify every property has a serializer
 - `checkInheritedAnnotations` -- consistency of inherited serial info annotations
 - `checkVersions` -- Kotlin and runtime version requirements
- File: [FirSerializationPluginClassChecker.kt](https://github.com/JetBrains/kotlin/blob/master/plugins/kotlinx-serialization/kotlinx-serialization.k2/src/org/jetbrains/kotlinx/serialization/compiler/fir/checkers/FirSerializationPluginClassChecker.kt)

---

#### FirSerializationPluginCallChecker (FIR / K2)

- **Base / interface**: `FirFunctionCallChecker(MppCheckerKind.Common)`
- **Behavior**: Warns on redundant `Json { }` / `Json(Json.Default) { }` builder calls (`JSON_FORMAT_REDUNDANT_DEFAULT`, `JSON_FORMAT_REDUNDANT`).
- File: [FirSerializationPluginCallChecker.kt](https://github.com/JetBrains/kotlin/blob/master/plugins/kotlinx-serialization/kotlinx-serialization.k2/src/org/jetbrains/kotlinx/serialization/compiler/fir/checkers/FirSerializationPluginCallChecker.kt)

---

#### FirSerializationMetadataSerializerPlugin (FIR / K2)

- **Base / interface**: `FirMetadataSerializerPlugin(session)` (`@OptIn(FirExtensionApiInternals::class)`)
- **Behavior**: Writes `propertiesNamesInProgramOrder` protobuf metadata extension for `open`/`abstract` `@Serializable` classes so subclasses can read parent serialization order.
- File: [FirSerializationMetadataSerializerPlugin.kt](https://github.com/JetBrains/kotlin/blob/master/plugins/kotlinx-serialization/kotlinx-serialization.k2/src/org/jetbrains/kotlinx/serialization/compiler/fir/FirSerializationMetadataSerializerPlugin.kt)

---

#### FirSerializationErrors (FIR Diagnostics / K2)

- **Base / interface**: `KtDiagnosticsContainer` (rendered by `KtDefaultErrorMessagesSerialization`)
- **Diagnostic summary**:

 | Name | Severity | Summary |
 |---|---|---|
 | `INLINE_CLASSES_NOT_SUPPORTED` | ERROR | Runtime version does not support inline classes |
 | `PLUGIN_IS_NOT_ENABLED` | WARNING | Plugin is not enabled |
 | `ANONYMOUS_OBJECTS_NOT_SUPPORTED` | ERROR | Anonymous objects are unsupported |
 | `INNER_CLASSES_NOT_SUPPORTED` | ERROR | Inner classes are unsupported |
 | `EXPLICIT_SERIALIZABLE_IS_REQUIRED` | WARNING | Explicit `@Serializable` required |
 | `COMPANION_OBJECT_AS_CUSTOM_SERIALIZER_DEPRECATED` | ERROR | Companion as custom serializer deprecated |
 | `COMPANION_OBJECT_SERIALIZER_INSIDE_OTHER_SERIALIZABLE_CLASS` | ERROR | Companion serializer inside another `@Serializable` class |
 | `COMPANION_OBJECT_SERIALIZER_INSIDE_NON_SERIALIZABLE_CLASS` | WARNING | Companion serializer inside non-`@Serializable` class |
 | `COMPANION_OBJECT_IS_SERIALIZABLE_INSIDE_SERIALIZABLE_CLASS` | ERROR | Companion inside `@Serializable` class is also `@Serializable` |
 | `SERIALIZABLE_ANNOTATION_IGNORED` | ERROR | `@Serializable` is ignored |
 | `NON_SERIALIZABLE_PARENT_MUST_HAVE_NOARG_CTOR` | ERROR | Non-serializable parent requires a no-arg constructor |
 | `PRIMARY_CONSTRUCTOR_PARAMETER_IS_NOT_A_PROPERTY` | ERROR | Primary constructor parameter is not a property |
 | `DUPLICATE_SERIAL_NAME` | ERROR | Duplicate serial name |
 | `DUPLICATE_SERIAL_NAME_ENUM` | ERROR | Duplicate serial name in enum |
 | `SERIALIZER_NOT_FOUND` | ERROR | Serializer not found |
 | `SERIALIZER_NULLABILITY_INCOMPATIBLE` | ERROR | Serializer nullability mismatch |
 | `SERIALIZER_TYPE_INCOMPATIBLE` | WARNING | Serializer type mismatch |
 | `ABSTRACT_SERIALIZER_TYPE` | ERROR | Abstract serializer type |
 | `LOCAL_SERIALIZER_USAGE` | ERROR | Local serializer usage |
 | `CUSTOM_SERIALIZER_PARAM_ILLEGAL_COUNT` | ERROR | Wrong param count on custom serializer |
 | `CUSTOM_SERIALIZER_PARAM_ILLEGAL_TYPE` | ERROR | Wrong param type on custom serializer |
 | `CUSTOM_SERIALIZER_MAY_BE_INACCESSIBLE` | WARNING | Custom serializer may be inaccessible |
 | `GENERIC_ARRAY_ELEMENT_NOT_SUPPORTED` | ERROR | Generic array element unsupported |
 | `TRANSIENT_MISSING_INITIALIZER` | ERROR | `@Transient` property lacks initializer |
 | `TRANSIENT_IS_REDUNDANT` | WARNING | Redundant `@Transient` |
 | `INCORRECT_TRANSIENT` | WARNING | Used `@kotlin.jvm.Transient` instead of `@kotlinx.serialization.Transient` |
 | `REQUIRED_KOTLIN_TOO_HIGH` | ERROR | Required Kotlin version too high |
 | `PROVIDED_RUNTIME_TOO_LOW` | ERROR | Provided runtime version too low |
 | `INCONSISTENT_INHERITABLE_SERIALINFO` | ERROR | Inconsistent inheritable serial info |
 | `META_SERIALIZABLE_NOT_APPLICABLE` | ERROR | Invalid `@MetaSerializable` usage |
 | `INHERITABLE_SERIALINFO_CANT_BE_REPEATABLE` | ERROR | `@InheritableSerialInfo` cannot be `@Repeatable` |
 | `EXTERNAL_SERIALIZER_USELESS` | WARNING | External serializer is useless |
 | `EXTERNAL_CLASS_NOT_SERIALIZABLE` | ERROR | External target class is not `@Serializable` |
 | `EXTERNAL_CLASS_IN_ANOTHER_MODULE` | ERROR | External target class is in another module |
 | `EXTERNAL_SERIALIZER_NO_SUITABLE_CONSTRUCTOR` | ERROR | External serializer lacks suitable constructor |
 | `KEEP_SERIALIZER_ANNOTATION_USELESS` | ERROR | `@KeepGeneratedSerializer` is useless |
 | `KEEP_SERIALIZER_ANNOTATION_ON_POLYMORPHIC` | ERROR | `@KeepGeneratedSerializer` on polymorphic class |
 | `PROTOBUF_PROTO_NUM_DUPLICATED` | WARNING | Duplicate `@ProtoNumber` |
 | `JSON_FORMAT_REDUNDANT_DEFAULT` | WARNING | `Json {}` equivalent to `Json.Default` |
 | `JSON_FORMAT_REDUNDANT` | WARNING | Redundant `Json {}` creation |

- File: [FirSerializationErrors.kt](https://github.com/JetBrains/kotlin/blob/master/plugins/kotlinx-serialization/kotlinx-serialization.k2/src/org/jetbrains/kotlinx/serialization/compiler/fir/checkers/FirSerializationErrors.kt)

---

#### FIR Session Services (K2)

- **`FirSerializablePropertiesProvider`** (`FirExtensionSessionComponent`): caches `getSerializablePropertiesForClass` via `FirCache`, filtering primary constructor properties, `@Transient`, visibility, and enums.
 - File: [FirSerializablePropertiesProvider.kt](https://github.com/JetBrains/kotlin/blob/master/plugins/kotlinx-serialization/kotlinx-serialization.k2/src/org/jetbrains/kotlinx/serialization/compiler/fir/services/FirSerializablePropertiesProvider.kt)
- **`DependencySerializationInfoProvider`** (`FirExtensionSessionComponent`): checks `useGeneratedEnumSerializer` and resolves cached class symbols from `kotlinx.serialization` and `kotlinx.serialization.internal`.
 - File: [DependencySerializationInfoProvider.kt](https://github.com/JetBrains/kotlin/blob/master/plugins/kotlinx-serialization/kotlinx-serialization.k2/src/org/jetbrains/kotlinx/serialization/compiler/fir/services/DependencySerializationInfoProvider.kt)
- **`FirVersionReader`** (`FirExtensionSessionComponent`): lazily reads runtime version info from `KSerializer` source metadata for `REQUIRED_KOTLIN_TOO_HIGH` / `PROVIDED_RUNTIME_TOO_LOW` checks.
 - File: [FirVersionReader.kt](https://github.com/JetBrains/kotlin/blob/master/plugins/kotlinx-serialization/kotlinx-serialization.k2/src/org/jetbrains/kotlinx/serialization/compiler/fir/services/FirVersionReader.kt)
- **`ContextualSerializersProvider`** (`FirExtensionSessionComponent`): caches file-level `@Contextual` / `@UseContextualSerialization` types and `@UseSerializers` mappings before reporting `SERIALIZER_NOT_FOUND`.
 - File: [ContextualSerializersProvider.kt](https://github.com/JetBrains/kotlin/blob/master/plugins/kotlinx-serialization/kotlinx-serialization.k2/src/org/jetbrains/kotlinx/serialization/compiler/fir/services/ContextualSerializersProvider.kt)
- **`FirSerializationPredicates`**: defines `serializerFor`, `hasMetaAnnotation`, `annotatedWithSerializableOrMeta`, and `annotatedWithKeepSerializer`.
 - File: [FirSerializationPredicates.kt](https://github.com/JetBrains/kotlin/blob/master/plugins/kotlinx-serialization/kotlinx-serialization.k2/src/org/jetbrains/kotlinx/serialization/compiler/fir/FirSerializationPredicates.kt)

---

#### SerializationLoweringExtension (IR / Shared K1 & K2)

- **Base / interface**: `IrGenerationExtension`
- **Behavior**: Two-pass IR pipeline plus optional JVM intrinsic:
 - **Pass 1 (`SerializerClassPreLowering`)**: `IrPreGenerator` emits signatures (no bodies) for `write$Self` and the deserialization constructor so later passes can reference them.
 - **Pass 2 (`SerializerClassLowering`)**:
 - `SerializableIrGenerator.generate` -- deserialization constructor body, `write$Self`, and cached child serializers on Companion.
 - `SerializerIrGenerator.generate` -- `serialize`, `deserialize`, `descriptor`, `childSerializers`, and `typeParamsSerializers`.
 - `SerializableCompanionIrGenerator.generate` -- Companion `serializer(...)` returning `$serializer` or constructing `$serializer(typeSerial0,...)`.
 - `SerialInfoImplJvmIrGenerator.generateImplementationFor` -- JVM-only `@SerialInfo` implementation class.
 - **Intrinsic optimization**: On JVM when `noCompiledSerializer` exists at runtime, rewrites `serializer<T>` to direct serializer lookup.
- Files:
 - [SerializationLoweringExtension.kt](https://github.com/JetBrains/kotlin/blob/master/plugins/kotlinx-serialization/kotlinx-serialization.backend/src/org/jetbrains/kotlinx/serialization/compiler/extensions/SerializationLoweringExtension.kt)
 - [SerializableIrGenerator.kt](https://github.com/JetBrains/kotlin/blob/master/plugins/kotlinx-serialization/kotlinx-serialization.backend/src/org/jetbrains/kotlinx/serialization/compiler/backend/ir/SerializableIrGenerator.kt)
 - [SerializerIrGenerator.kt](https://github.com/JetBrains/kotlin/blob/master/plugins/kotlinx-serialization/kotlinx-serialization.backend/src/org/jetbrains/kotlinx/serialization/compiler/backend/ir/SerializerIrGenerator.kt)
 - [SerializableCompanionIrGenerator.kt](https://github.com/JetBrains/kotlin/blob/master/plugins/kotlinx-serialization/kotlinx-serialization.backend/src/org/jetbrains/kotlinx/serialization/compiler/backend/ir/SerializableCompanionIrGenerator.kt)
 - [IrPreGenerator.kt](https://github.com/JetBrains/kotlin/blob/master/plugins/kotlinx-serialization/kotlinx-serialization.backend/src/org/jetbrains/kotlinx/serialization/compiler/backend/ir/IrPreGenerator.kt)

---

#### K1-Only Frontend Extensions

- **`SerializationResolveExtension`** (`SyntheticResolveExtension`): synthesizes `$serializer`, `Companion`, `GeneratedSerializer<T>` supertypes, secondary deserialization constructors, and serializer methods/properties at descriptor level.
 - File: [SerializationResolveExtension.kt](https://github.com/JetBrains/kotlin/blob/master/plugins/kotlinx-serialization/kotlinx-serialization.k1/src/org/jetbrains/kotlinx/serialization/compiler/extensions/SerializationResolveExtension.kt)
- **`SerializationDescriptorSerializerPlugin`** (`DescriptorSerializerPlugin`): writes `propertiesNamesInProgramOrder` protobuf metadata in `afterClass` (skipped in IDE to prevent memory leaks).
 - File: [SerializationDescriptorSerializerPlugin.kt](https://github.com/JetBrains/kotlin/blob/master/plugins/kotlinx-serialization/kotlinx-serialization.k1/src/org/jetbrains/kotlinx/serialization/compiler/extensions/SerializationDescriptorSerializerPlugin.kt)
- **`SerializationPluginDeclarationChecker`** (`DeclarationChecker`): K1 counterpart to `FirSerializationPluginClassChecker` using `ClassDescriptor`/`BindingTrace` (skips `VersionReader` in IDE).
 - File: [SerializationPluginDeclarationChecker.kt](https://github.com/JetBrains/kotlin/blob/master/plugins/kotlinx-serialization/kotlinx-serialization.k1/src/org/jetbrains/kotlinx/serialization/compiler/diagnostic/SerializationPluginDeclarationChecker.kt)
- **`SerializationErrors`** (Java `interface` using `DiagnosticFactory0/1/2/3`).
 - File: [SerializationErrors.java](https://github.com/JetBrains/kotlin/blob/master/plugins/kotlinx-serialization/kotlinx-serialization.k1/src/org/jetbrains/kotlinx/serialization/compiler/diagnostic/SerializationErrors.java)

---

## Module Layout Summary

| Module | Role |
|---|---|
| `kotlinx-serialization.cli` | `CompilerPluginRegistrar` entry point + CLI options |
| `kotlinx-serialization.k2` | K2/FIR extensions (declaration gen, supertypes, checkers) |
| `kotlinx-serialization.k1` | K1 extensions (synthetic descriptors, metadata export, checkers) |
| `kotlinx-serialization.backend` | Shared K1/K2 IR transforms generating serialize/deserialize bodies |
| `kotlinx-serialization.common` | Shared types (`ISerializableProperties`, `NamingConventions`, etc.) |
| `kotlinx-serialization.embeddable` | Embeddable packaging |

## Processing Flow Overview

```
Source Code
    |
    v FIR Phase (K2)
SerializationFirResolveExtension       --- adds Companion/$serializer classes and functions
SerializationFirSupertypesExtension    --- adds KSerializer<T>/SerializerFactory supertypes
FirSerializationCheckersComponent      --- validation (errors/warnings)
FirSerializationMetadataSerializerPlugin - writes property order metadata
    |
    v IR Phase (Shared K1/K2)
SerializationLoweringExtension
  +-- Pass 1: IrPreGenerator           --- pre-declares write$Self / deserialize ctor signatures
  +-- Pass 2: SerializerClassLowering
        +-- SerializableIrGenerator          --- deserialize ctor / write$Self bodies
        +-- SerializerIrGenerator            --- serialize / deserialize / descriptor bodies
        +-- SerializableCompanionIrGenerator --- serializer() body
        +-- SerialInfoImplJvmIrGenerator     --- JVM: @SerialInfo impl class
```
