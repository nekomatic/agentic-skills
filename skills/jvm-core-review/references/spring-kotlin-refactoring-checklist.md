# Spring-Aware Kotlin Refactoring Checklist (Pass 2)

Distilled from `kotlin-idiomatic-refactorer-spring-aware` for Pass 2 reviews of Kotlin + Spring Boot PRs.

## Proxy, Persistence & Binding Traps

- **CGLIB proxy openness**: Do not strip `open` (or `kotlin-spring` `all-open` coverage) from `@Configuration`, `@Service`, `@Transactional`, or `@Async` beans.
- **JPA entities are NOT `data class`es**: Keep JPA `@Entity` classes as regular classes with explicit `equals`/`hashCode` (based on business/natural ID or proxy-safe ID check); reserve `data class` for DTOs and immutable value objects.
- **Constructor binding & Jackson**: Changing primary constructor parameter names, defaults, or `value class` wrappers on DTOs / `@ConfigurationProperties` requires checking Jackson and Spring binder compatibility.

## Refactoring & Domain Safety Checks

- **`copy` invariant bypass**: Flag `data class.copy(...)` calls that mutate state-machine fields directly instead of routing through explicit domain transition methods.
- **Lazy `Sequence` around JPA**: Flag `asSequence` on small or JPA-backed lists where eager collection operations are clearer and avoid deferred-session traps.
- **Binary compatibility**: In shared library modules, review new default arguments, `@JvmOverloads`, and `public inline` changes for ABI impact.

## Mixed Java/Kotlin Migration & Interop Checks

Distilled from `java-kotlin-migration-assistant`:

- **Safe migration order**: Convert tests and stateless helpers first, then services/controllers, then DTOs, and leave JPA entities and heavily proxied beans for last.
- **Lombok replacement discipline**: Do not blindly map `@Data` to Kotlin `data class` on entities; map `@Builder` to named/default args (or keep an explicit builder for Java callers) and `@Slf4j` to an explicit logger.
- **Platform-type & nullability defense**: Treat unannotated Java return types as nullable until proven; enforce explicit boundary checks instead of `!!`.
- **Java-caller bytecode interop**: Check `@JvmStatic`, `@JvmOverloads`, `@JvmField`, `internal` visibility leakage, and Kotlin use-site annotation targets (`@get:`, `@field:`, `@param:`) before shipping mixed-module changes.
