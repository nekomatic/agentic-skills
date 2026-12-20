# JVM Data, Persistence, Migrations & Serialization

- **Domain**: `jvm-ecosystem` (Doc 2/4 -- Stage 4 Skills pending classification)
- **Target Scope**: Java 21+ & Kotlin JVM (`Spring Data JPA`, `Spring Data JDBC`, `HikariCP`, `Flyway`, `Jackson 3.x`, `kotlinx.serialization`)
- **Side**: Server / Data Layer / API Serialization
- **Justification Rubric**: [`../methodology.md`](../../methodology.md)
- **Primary Evidence**: `INV-031/01`: INV-031 Slice 1: JVM Data, Migrations & Serialization (`P01`--`P14`)
- **Cross-References**: [`relational-orms-and-migrations.md`](../../xstack/databases-web-messaging-di/relational-orms-and-migrations.md) (`INV-026`); [`non-relational-databases.md`](../../xstack/databases-web-messaging-di/non-relational-databases.md) (`INV-027`); [`java-and-kotlin-jvm.md`](../idioms/java-and-kotlin.md) (Subject C)

---

## 1. Context & When to Apply

JVM persistence and serialization bugs dominate production incidents: hidden N+1 queries masked by Open-Session-in-View (`OSIV`), deep `OFFSET` scans, oversized `HikariCP` pools exhausting PostgreSQL under autoscaling, mutated `Flyway` checksums, and polymorphic JSON deserialization RCE (`enableDefaultTyping()`).

**License & Quarantine Note**: All six inspected upstream repos (`spring-data-jpa`, `spring-data-jdbc`, `flyway`, `HikariCP`, `jackson-databind` `3.x`, `kotlinx.serialization`) are **`Apache-2.0`**. **`Hibernate ORM` (`LGPL-2.1`) was NOT cloned** and is referenced strictly conceptually as a JPA provider contrasting `Spring Data JDBC`. Note also `FasterXML/jackson-databind @ a50af8a` (`3.x`) moved packages to `tools.jackson.databind`. All snippets below are minimal, **original**, license-clean illustrations.

---

## 2. Decision & Justification Matrix ([+] vs. [ ] vs. [-])

| ID | Status | Pattern / Decision | Evidence (`INV-031/01`) | 5-Pillar Rationale Summary |
|---|---|---|---|---|
| `BP-01` | `[+]` | Explicit `@EntityGraph` (`FETCH`) & immutable DTO projections (`Spring Data JPA`) | `P01`, `P09` | Eliminates hidden N+1 lazy loads, prevents recursive JSON cycles, and blocks mass-assignment field leaks. |
| `BP-02` | `[+]` | Keyset scrolling (`ScrollPosition` / `KeysetScrollSpecification`) over deep `OFFSET` | `P02` | Stable index-seek pagination on large ordered tables; aligns with `jOOQ` `.seek(...)` (`INV-026`). |
| `BP-03` | `[+]` | Aggregate-root persistence without lazy proxies (`Spring Data JDBC`) | `P03` | Eliminates `LazyInitializationException`, accidental dirty-check writes, and proxy overhead for clean DDD. |
| `BP-04` | `[+]` | Conservative `HikariCP` pool sizing, `maxLifetime` & leak detection | `P04` | Prevents DB connection exhaustion under replica autoscaling and catches unclosed borrows in staging/CI. |
| `BP-05` | `[+]` | Immutable versioned `Flyway` migrations, checksums & `cleanDisabled = true` | `P05` | Keeps schema history append-only, validates checksums, and blocks catastrophic prod wipes. |
| `BP-06` | `[+]` | Compile-time zero-reflection serialization (`kotlinx.serialization`) | `P06` | Zero reflection for KMP/GraalVM Native with closed `sealed` polymorphism and strict defaults. |
| `BP-07` | `[+]` | Immutable `JsonMapper` (`Jackson 3.x`) & strict polymorphic allowlisting | `P07` | Thread-safe shared `tools.jackson.databind.json.JsonMapper`; blocks gadget-chain RCE via explicit subtypes. |
| `BP-08` | `[+]` | Strict deserialization defaults (`isLenient = false`, `coerceInputValues = false`) | `P08` | Rejects malformed JSON, unexpected types, and unknown fields at write ingress (mirrors Pydantic `strict=True`). |
| `BP-09` | `[+]` | Disable Open-Session-in-View (`spring.jpa.open-in-view=false`) | `P01`, `P13` | Releases DB connections before slow HTTP/JSON serialization and surfaces accidental lazy loads early. |
| `CP-01` | `[ ]` | Persistence choice (`Spring Data JPA` vs `JDBC` vs `jOOQ`/`Exposed`) | `P10`, Sec 1 | Match ORM complexity to bounded context; respect `Hibernate` `LGPL-2.1` and `jOOQ` Pro license boundaries. |
| `CP-02` | `[ ]` | Serializer choice (`Jackson 3.x` vs `kotlinx.serialization`) | `P11` | Do not mix both serializers on the same DTO contract (divergent null, date, and discriminator semantics). |
| `AP-01` | `[-]` | Unrestricted `enableDefaultTyping()` / unbounded polymorphic JSON | `P12` | Classic gadget-chain remote code execution (RCE) on untrusted payloads. |
| `AP-02` | `[-]` | Open-Session-in-View (`OSIV`) & unbounded `HikariCP` pools | `P13` | Pins DB connections during slow writes, hides N+1 loops, and saturates DB `max_connections`. |
| `AP-03` | `[-]` | Editing applied `Flyway` migrations or running `flyway clean` in prod | `P14` | Breaks cross-environment checksums and risks total schema wipe on misconfiguration. |

---

## 3. Recommended Best Practices ([+]) & Conditional Patterns ([ ])

### `BP-01`: Explicit `@EntityGraph` (`FETCH`) & DTO Projections `[+]`
- **Evidence**: `INV-031/01` `P01`, `P09` (`spring-projects/spring-data-jpa @ f3ddf89`).
- **Why Best Practice**: Declare required associations explicitly via `@EntityGraph(attributePaths = ...)` (defaults to `FETCH`) so read queries load in one predictable graph. For API responses, project straight into immutable Java `record` / Kotlin `data class` DTOs to prevent accidental internal-field leaks and bidirectional JSON recursion.
- **Why Not Alternatives**: Returning managed JPA entities directly triggers lazy-load N+1 storms and risks mass assignment.

```java
// Original illustrative example: explicit EntityGraph + immutable record projection
public record OrderSummary(String id, String status, String customerEmail) {}

@EntityGraph(attributePaths = {"customer"})
Optional<Order> findWithCustomerById(String id);
```

### `BP-02`: Keyset Scrolling Over Deep `OFFSET` `[+]`
- **Evidence**: `INV-031/01` `P02` (`spring-projects/spring-data-jpa @ f3ddf89`).
- **Why Best Practice**: Use `ScrollPosition.keyset()` (`KeysetScrollSpecification`) over indexed sort columns so page latency stays O(log N) regardless of depth, matching `jOOQ` `.seek(...)` (`INV-026`).
- **Why Not Alternatives**: Deep `OFFSET` scans and discards thousands of preceding rows on every page request.

### `BP-03`: Aggregate-Root Persistence Without Lazy Proxies (`Spring Data JDBC`) `[+]`
- **Evidence**: `INV-031/01` `P03` (`spring-projects/spring-data-jdbc @ 8e6dbd4`).
- **Why Best Practice**: `JdbcAggregateTemplate` loads/saves complete aggregates explicitly and links across aggregate boundaries via typed `AggregateReference` IDs. Zero runtime proxies, zero `LazyInitializationException`, and zero hidden dirty-checking updates.
- **Why Not Alternatives**: Heavy JPA persistence contexts add unnecessary complexity when bounded contexts map cleanly to simple aggregate roots.

### `BP-04`: Conservative `HikariCP` Pool Sizing & Leak Detection `[+]`
- **Evidence**: `INV-031/01` `P04` (`brettwooldridge/HikariCP @ a4d93f4`).
- **Why Best Practice**: Keep `maximumPoolSize` small and bounded so `maximumPoolSize * max_replicas < DB max_connections` (start near `HikariConfig`'s `10` default, tuned by benchmark). Set `maxLifetime` shorter than DB/proxy idle kill timers, keep `connectionTimeout` tight (`<= 30s`), and enable `leakDetectionThreshold` in staging/CI.
- **Why Not Alternatives**: Oversized pools per pod amplify lock contention and crash databases during autoscaling spikes (see `AP-02`).

### `BP-05`: Immutable Versioned `Flyway` Migrations & `cleanDisabled = true` `[+]`
- **Evidence**: `INV-031/01` `P05` (`flyway/flyway @ 97a7cee`).
- **Why Best Practice**: Treat applied SQL migrations as immutable append-only history (`validateOnMigrate = true`), keep `cleanDisabled = true` in production, avoid casual `outOfOrder = true`, and execute migrations as a locked pre-deploy job using Expand-Contract (`INV-026`).
- **Why Not Alternatives**: Editing applied migrations breaks checksums; leaving `clean` enabled risks wiping production databases (see `AP-03`).

### `BP-06`: Compile-Time Zero-Reflection Serialization (`kotlinx.serialization`) `[+]`
- **Evidence**: `INV-031/01` `P06` (`Kotlin/kotlinx.serialization @ 99172ab`).
- **Why Best Practice**: Generates serializers at compile time with zero runtime reflection (ideal for KMP and GraalVM Native). Uses closed `sealed` hierarchies with explicit `classDiscriminator` (`"type"`) and `ClassDiscriminatorMode.POLYMORPHIC`. Enable `ignoreUnknownKeys = true` deliberately only on forward-compatible external APIs.
- **Why Not Alternatives**: Reflection-heavy mappers bloat native-image config and widen runtime deserialization risk.

### `BP-07`: Immutable `JsonMapper` (`Jackson 3.x`) & Safe Polymorphic Allowlisting `[+]`
- **Evidence**: `INV-031/01` `P07` (`FasterXML/jackson-databind @ a50af8a`, `3.x` -> `tools.jackson.databind`).
- **Why Best Practice**: Construct one shared immutable `JsonMapper` via `JsonMapper.builder()` (never per request). For polymorphic JSON, register explicit `@JsonSubTypes` or a strict `BasicPolymorphicTypeValidator` allowlist.
- **Why Not Alternatives**: Legacy mutable `ObjectMapper` invites thread-safety bugs; unrestricted default typing enables RCE (see `AP-01`).

```java
// Original illustrative example: shared immutable Jackson 3.x JsonMapper
JsonMapper mapper = JsonMapper.builder()
    .disable(DeserializationFeature.FAIL_ON_UNKNOWN_PROPERTIES) // Opt-in for external APIs
    .build();
```

### `BP-08`: Strict Deserialization Defaults at Ingress `[+]`
- **Evidence**: `INV-031/01` `P08` (`JsonConfiguration.kt`).
- **Why Best Practice**: Keep `isLenient = false` and `coerceInputValues = false` on security-sensitive write endpoints so malformed JSON and unexpected types fail fast at the boundary.
- **Why Not Alternatives**: Lenient coercion silently turns invalid payloads into default enum values or partial writes.

### `BP-09`: Disable Open-Session-in-View (`OSIV`) `[+]`
- **Evidence**: `INV-031/01` `P01`, `P13`.
- **Why Best Practice**: Always set `spring.jpa.open-in-view=false` so DB connections return to `HikariCP` as soon as the service transaction commits -- before slow HTTP serialization starts -- and missing fetches fail loudly during testing.
- **Why Not Alternatives**: Leaving OSIV enabled masks N+1 bugs and starves pools under slow clients (see `AP-02`).

### `CP-01`: Persistence Layer Choice (`JPA` vs `JDBC` vs `jOOQ`/`Exposed`) `[ ]`
- **Evidence**: `INV-031/01` `P10`, Sec 1.
- **Apply Only When**: Choose `Spring Data JPA` for rich graph domain models (with `OSIV=false` + `@EntityGraph`), `Spring Data JDBC` for lean DDD aggregates, `jOOQ` for SQL-heavy analytics (verify OSS vs commercial Pro DB licensing), and `Exposed` for Kotlin DSL services. Note `Hibernate ORM` (`LGPL-2.1`) licensing obligations when bundling/distributing.
- **Do NOT Apply When**: Mandating a single ORM blindly across OLAP, aggregate-root, and simple CRUD bounded contexts.
- **Why Conditional**: Trades object-graph convenience against predictability, reflection/AOT cost, and license terms.

### `CP-02`: Serializer Choice (`Jackson 3.x` vs `kotlinx.serialization`) `[ ]`
- **Evidence**: `INV-031/01` `P11`.
- **Apply Only When**: Standardize on `Jackson 3.x` for Java/Spring ecosystems or `kotlinx.serialization` for Kotlin-first / KMP / AOT services.
- **Do NOT Apply When**: Mixing both serializers on the same DTO contract (divergent nullability, date, and discriminator behavior).
- **Why Conditional**: Trades ecosystem breadth against zero-reflection compile-time safety.

---

## 4. Non-Best-Practices & Anti-Patterns ([-])

### `AP-01`: Unrestricted `enableDefaultTyping()` / Unbounded Polymorphic JSON `[-]`
- **Evidence**: `INV-031/01` `P12`.
- **What It Looks Like**: Enabling legacy `ObjectMapper.enableDefaultTyping()` or accepting arbitrary class names during deserialization.
- **Why It Is a Bad Practice**: Permits gadget-chain **remote code execution (RCE)** on untrusted JSON input.
- **Replace With**: Closed `sealed` hierarchies (`BP-06`) or explicit `@JsonSubTypes` / strict `BasicPolymorphicTypeValidator` allowlists (`BP-07`).

### `AP-02`: Open-Session-in-View (`OSIV`) & Unbounded `HikariCP` Pools `[-]`
- **Evidence**: `INV-031/01` `P13`.
- **What It Looks Like**: Default `spring.jpa.open-in-view=true` combined with `maximumPoolSize=100+` per replica.
- **Why It Is a Bad Practice**: Pins scarce DB connections during slow HTTP writes, hides N+1 loops in controllers, and crashes databases during horizontal autoscaling.
- **Replace With**: `spring.jpa.open-in-view=false` (`BP-09`), `@EntityGraph`/DTO projections (`BP-01`), and conservative pool sizing (`BP-04`).

### `AP-03`: Editing Applied `Flyway` Migrations or Enabling `clean` in Prod `[-]`
- **Evidence**: `INV-031/01` `P14`.
- **What It Looks Like**: Modifying an already-deployed `V1__init.sql` file or leaving `cleanDisabled = false` in production config.
- **Why It Is a Bad Practice**: Breaks checksum validation across environments and risks instant catastrophic schema deletion.
- **Replace With**: Append-only forward migrations, `validateOnMigrate = true`, and `cleanDisabled = true` (`BP-05`).

---

## 5. Production Hardening & Review Checklist

- [ ] `spring.jpa.open-in-view=false` is explicitly set (`BP-09`, `AP-02`).
- [ ] JPA reads use `@EntityGraph` or immutable DTO projections; pagination uses `ScrollPosition.keyset()` (`BP-01`, `BP-02`).
- [ ] `HikariCP` `maximumPoolSize * max_replicas < DB max_connections`, `maxLifetime` sits below proxy timeouts, and leak detection runs in staging (`BP-04`).
- [ ] `Flyway` keeps applied scripts immutable, `validateOnMigrate = true`, and `cleanDisabled = true` (`BP-05`, `AP-03`).
- [ ] `Jackson 3.x` uses one immutable shared `JsonMapper`; `enableDefaultTyping()` is banned (`BP-07`, `AP-01`).
- [ ] `kotlinx.serialization` keeps `isLenient = false` and `coerceInputValues = false` on write boundaries (`BP-06`, `BP-08`).
- [ ] `Hibernate ORM` (`LGPL-2.1`) and `jOOQ` Pro license obligations are documented where applicable (`CP-01`).

---

## 6. Source Citations

- [`../methodology.md`](../../methodology.md) -- Stage 3 5-Pillar Justification Rubric, classification criteria, and layout.
- `INV-031/01` (`01-data-migrations-and-serialization.md`) -- Attributed patterns `P01`--`P14` (`spring-data-jpa`, `spring-data-jdbc`, `flyway`, `HikariCP`, `jackson-databind 3.x`, `kotlinx.serialization`).
- [`../databases-web-messaging-and-di/relational-orms-and-migrations.md`](../../xstack/databases-web-messaging-di/relational-orms-and-migrations.md) & [`../databases-web-messaging-and-di/non-relational-databases.md`](../../xstack/databases-web-messaging-di/non-relational-databases.md) -- Subject I persistence baselines.
- [`../multi-language-engineering/java-and-kotlin-jvm.md`](../idioms/java-and-kotlin.md) -- Subject C JVM idioms.
