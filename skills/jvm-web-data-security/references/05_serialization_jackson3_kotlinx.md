# Jackson 3.x and kotlinx.serialization Hardening

## Serialization and License Notes

## Jackson 3.x, kotlinx.serialization & Persistence Licensing

Source basis: (`FasterXML/jackson-databind @ a50af8a` [`3.x` -> `tools.jackson.databind`], `Kotlin/kotlinx.serialization @ 99172ab`, both `Apache-2.0`).

### Jackson 3.x Immutable `JsonMapper`

- Note the major-version package relocation in Jackson `3.x`: `tools.jackson.databind.json.JsonMapper`.
- Construct one shared immutable `JsonMapper` via `JsonMapper.builder...build` and reuse it across threads; never instantiate mappers per request.
- Disable `DeserializationFeature.FAIL_ON_UNKNOWN_PROPERTIES` only deliberately on forward-compatible external API clients, never blindly on strict write commands.
- **Polymorphic safety**: Register explicit `@JsonSubTypes` or a strict `BasicPolymorphicTypeValidator` allowlist.
- **Critical anti-pattern**: Never enable legacy `enableDefaultTyping` or unbounded class-name resolution on untrusted JSON payloads -- classic gadget-chain remote code execution (RCE) vector.

### kotlinx.serialization (Zero-Reflection Kotlin)

- Generates serializers at compile time with zero runtime reflection, making it ideal for Kotlin Multiplatform (KMP) and GraalVM Native Image builds.
- Models polymorphism via closed `sealed` hierarchies with explicit `classDiscriminator` (`"type"`) and `ClassDiscriminatorMode.POLYMORPHIC`.
- Keep `isLenient = false` and `coerceInputValues = false` on security-sensitive ingress boundaries so malformed JSON and mismatched types fail fast.
- Enable `ignoreUnknownKeys = true` only on forward-compatible external payloads.

### Choosing a Single Serializer Contract

| Criterion | `Jackson 3.x` | `kotlinx.serialization` |
| --- | --- | --- |
| Primary Ecosystem | Java / Spring Boot | Kotlin-first / KMP / AOT |
| Reflection | Runtime (metadata configurable) | Zero runtime reflection |
| Polymorphism | `@JsonSubTypes` / strict validator | Closed `sealed` hierarchies |
| Key Rule | Never mix both on the same DTO contract | Divergent null, date, and discriminator semantics |

### Persistence & Library License Boundaries

- All 12 upstream repositories inspected across and are **`Apache-2.0`**.
- **`Hibernate ORM` (`LGPL-2.1`)**: NOT cloned in this workspace; referenced strictly conceptually as a JPA provider contrasting `Spring Data JDBC`. Review dynamic-linking/redistribution obligations before bundling LGPL artifacts.
- **`jOOQ` (dual license)**: `Apache-2.0` OSS covers open-source SQL engines; commercial database dialects require a commercial Pro license (see ).
- Match persistence tools to bounded contexts rather than forcing one ORM across CRUD, DDD aggregates, and heavy OLAP queries.

## Jackson 3.x and kotlinx.serialization Details

## `Jackson 3.x` & `kotlinx.serialization`: Safe JSON Binding

Distilled from cross-source engineering best practices and official documentation.

### `Jackson 3.x` (`tools.jackson.databind`)

- Build one thread-safe immutable **`JsonMapper`** via `JsonMapper.builder` and share it; never instantiate a mapper per request.
- **Security ban**: never enable unrestricted legacy `ObjectMapper.enableDefaultTyping`. Use explicit `@JsonSubTypes` or a strict **`BasicPolymorphicTypeValidator`** allowlist for polymorphic JSON.

```java
JsonMapper mapper = JsonMapper.builder()
    .disable(DeserializationFeature.FAIL_ON_UNKNOWN_PROPERTIES) // Opt-in for external APIs
    .build();
```

### `kotlinx.serialization` (Zero-Reflection Kotlin)

- Generates serializers at compile time (ideal for KMP and GraalVM Native).
- Defaults are strict (`ignoreUnknownKeys = false`, `isLenient = false`, `coerceInputValues = false`, `explicitNulls = true`, `classDiscriminator = "type"`).
- Keep `isLenient = false` and `coerceInputValues = false` on security-sensitive write endpoints; enable `ignoreUnknownKeys = true` deliberately on forward-compatible external APIs.

### Serializer Selection

Standardize on `Jackson 3.x` for Java/Spring services or `kotlinx.serialization` for Kotlin-first / KMP / AOT services. **Do not mix both** on the same DTO contract (divergent null, date, and discriminator semantics).

### Kotlin + Jackson Wire-Contract Edge Cases

Distilled from `jackson-kotlin-serialization-specialist`:

- **Keep DTOs immutable (`val`)**: Rely on `jackson-module-kotlin` + `JavaTimeModule` rather than converting `val` to `var` or adding dummy no-arg constructors.
- **Tri-state `PATCH` semantics**: Missing JSON fields and explicit `null` are distinct; model partial-update DTOs with an explicit wrapper (`Optional` / `JsonNullable` / tri-state sealed type) instead of overloading nullable fields.
- **Default parameters & primitives**: Default constructor values can silently mask missing required fields; check `FAIL_ON_NULL_FOR_PRIMITIVES` and Kotlin non-null behavior explicitly.
- **Timezones & `@JvmInline value class`**: Keep `Instant`, `OffsetDateTime`, and `LocalDateTime` contracts explicit, and test `@JvmInline value class` scalar and map-key serialization against the project's pinned Jackson version.
- **Per-boundary mapper drift**: MVC, Kafka, Redis, and JSON-column mappers often diverge; prefer narrow boundary-specific configuration or document `copy` overrides instead of mutating the global mapper blindly.
