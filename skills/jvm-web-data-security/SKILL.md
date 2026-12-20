---
name: jvm-web-data-security
description: >-
  Hardened JVM web, networking, security, persistence, migrations, and serialization
  across Spring Security OAuth2/OIDC/CSRF, Spring Cloud Gateway, Micronaut, gRPC-
  Java mTLS and deadlines, Netty 4.2 ByteBuf ref-counting, OkHttp pooling, Spring
  Data JPA/JDBC, Exposed ORM, HikariCP sizing, Flyway immutable migrations, Jackson
  3.x JsonMapper allowlisting, and kotlinx.serialization. USE FOR:
  EnableMethodSecurity, TlsChannelCredentials, CompositeByteBuf release,
  denyEmptyKey, ScrollPosition keyset, open-in-view=false, HikariCP maxLifetime,
  Flyway cleanDisabled, and polymorphic JSON hardening. DO NOT USE FOR:
  Kafka/Temporal/Agrona/KSP/Compose/Spring AI stacks, Gradle audits, or standalone
  IDE plugin development.
license: MIT
compatibility: Java 21+ and Kotlin 2.x on JVM; static reference and original examples (LGPL Hibernate ORM referenced conceptually only).
metadata:
  style: tech
---

# JVM Web, Networking, Security, Persistence & Serialization

This skill unifies production JVM service edge, transport, persistence, migration, and
serialization patterns across Spring Security, Spring Cloud Gateway, Micronaut,
gRPC-Java, Netty 4.2, OkHttp, Spring Data JPA/JDBC, JetBrains Exposed, HikariCP,
Flyway, Jackson 3.x (`tools.jackson.databind`), and `kotlinx.serialization`, alongside
supporting Spring Boot, Ktor, and Arrow-kt web patterns.

## How to use this skill

1. Identify the active boundary: auth/gateway edge, RPC/HTTP transport, database access,
   connection pool, schema migration, or JSON contract.
2. Check the **License and security boundaries** and **Core invariants** below before
   adding dependencies or changing filter chains, TLS, DDL, or serializer configuration.
3. Open only the single matching reference file from the **Capability index**.
4. Inspect the paired folder under `examples/` for minimal end-to-end wiring.
5. Complete the **Pre-flight checklist** before declaring work ready.

## License and security boundaries

- **Static-only examples**: Files under `examples/` are minimal original integration
  skeletons, not standalone buildable services. Do not claim compilation, DB execution,
  or TLS handshake verification without running the target project's own checks.
- **License hygiene**: `Hibernate ORM` is `LGPL-2.1` and is referenced conceptually only
  (zero direct source dependency or copied code). Evaluate `jOOQ` commercial licensing
  separately from permissive OSS (`Spring Data JDBC`, `Exposed`, `Flyway`, `HikariCP`,
  `Jackson 3.x`, `kotlinx.serialization`).
- **One serializer per DTO contract**: Do not mix `Jackson` and `kotlinx.serialization`
  annotations on the same wire DTO schema.

## Mental model -- six invariants you must hold

1. **Fail-closed auth and edge rate limiting.** Validate OAuth2 JWT issuer and audience
   explicitly, order `@EnableMethodSecurity` cleanly relative to `@Transactional`, never
   self-invoke `@PreAuthorize` methods (bypasses Spring proxy advice), keep CSRF enabled
   for cookie-based BFF sessions, and set Spring Cloud Gateway `denyEmptyKey = true`.
2. **Encrypted, deadline-bounded RPC and HTTP.** Every `grpc-java` call must carry an
   explicit `withDeadlineAfter(...)`, channels use `TlsChannelCredentials` (never
   `InsecureChannelCredentials` or `.overrideAuthority(...)`), and bearer tokens ride in
   `CallCredentials`. Reuse one singleton `OkHttpClient` and derive variants via
   `.newBuilder()`.
3. **Deterministic Netty buffer and TLS cleanup.** Release every `ByteBuf` via
   `ReferenceCountUtil.release` inside `try/finally`, bound `CompositeByteBuf` sizes,
   close `SslContextBuilder` `InputStream`s, restrict protocols to `TLSv1.3`/`TLSv1.2`,
   and test under `-Dio.netty.leakDetection.level=PARANOID`.
4. **No hidden N+1 queries or pinned connections.** Set `spring.jpa.open-in-view=false`,
   fetch associations explicitly via `@EntityGraph` or immutable DTO projections, use
   `ScrollPosition.keyset()` instead of deep `OFFSET`, and prefer `Spring Data JDBC` or
   `Exposed` when lazy JPA proxies add no value.
5. **Bounded pools and immutable DDL history.** Size `HikariCP` so `maximumPoolSize *
   max_replicas < DB max_connections`, set `maxLifetime` below DB/proxy idle timeouts,
   and enable `leakDetectionThreshold` in staging/CI. Keep applied `Flyway` migrations
   immutable (`validateOnMigrate = true`) and lock `cleanDisabled = true` in production.
6. **Zero gadget-chain JSON deserialization.** Build immutable `Jackson 3.x`
   `JsonMapper` instances with explicit subtype allowlisting (`BasicPolymorphicTypeValidator`)
   -- never `enableDefaultTyping`. On Kotlin/KMP, use strict `kotlinx.serialization`
   (`isLenient = false`, `coerceInputValues = false`, closed `sealed` hierarchies).

## Capability index

### Security, Edge, and Transport

- [01_security_oauth2_oidc_csrf.md](references/01_security_oauth2_oidc_csrf.md):
  OAuth2 JWT Resource Server validation, BFF Authorization Code login, CSRF boundaries,
  and `@EnableMethodSecurity` ordering and proxy-bypass pitfalls.
- [02_grpc_netty_okhttp_gateway.md](references/02_grpc_netty_okhttp_gateway.md):
  `grpc-java` deadlines, mTLS, `CallCredentials`, bounded `StreamObserver`, Netty 4.2
  `ByteBuf` ref-counting and TLS 1.3/1.2, singleton `OkHttpClient`, Spring Cloud Gateway
  `denyEmptyKey` / `TokenRelay`, and Micronaut compile-time DI.

### Persistence, Pooling, Migrations, and Serialization

- [03_persistence_jpa_jdbc_exposed.md](references/03_persistence_jpa_jdbc_exposed.md):
  Spring Data JPA `@EntityGraph`, immutable DTO projections, `ScrollPosition.keyset`,
  `OSIV=false`, Spring Data JDBC aggregate roots, ORM selection trade-offs, and
  JetBrains Exposed DSL/DAO/transactions.
- [04_hikaricp_flyway_migrations.md](references/04_hikaricp_flyway_migrations.md):
  `HikariCP` sizing formula, `maxLifetime`, `connectionTimeout`, leak detection, and
  immutable `Flyway` Expand-Contract migrations with `cleanDisabled = true`.
- [05_serialization_jackson3_kotlinx.md](references/05_serialization_jackson3_kotlinx.md):
  `Jackson 3.x` (`tools.jackson.databind`) immutable `JsonMapper`, polymorphic RCE
  prevention, `kotlinx.serialization` strict configs, and license boundaries.

### Web Framework Support, Decisions, and Checklists

- [06_springboot_ktor_arrow_web.md](references/06_springboot_ktor_arrow_web.md):
  Spring Boot auto-config and Actuator hardening, Error Prone/NullAway/BigDecimal web
  checks, Ktor plugins/routing/auth/Koin/testing, Arrow `Raise`/`Resource`/`parMap`,
  concurrency model comparisons, and Kotlin coroutines/`Flow`.
- [07_architecture_and_checklists.md](references/07_architecture_and_checklists.md):
  Architecture decision matrix, RFC 2119 style rules, and 6-phase delivery checklists.

## Common replacement table

| Preferred baseline | Avoid |
| --- | --- |
| `TlsChannelCredentials` + `CallCredentials` + deadline | `InsecureChannelCredentials` / `.overrideAuthority` |
| Singleton `OkHttpClient` + `.newBuilder()` + timeouts | Per-request `new OkHttpClient()` / unbounded waits |
| `ReferenceCountUtil.release` in `try/finally` | Unreleased Netty `ByteBuf` / open TLS `InputStream` |
| Gateway `denyEmptyKey = true` (`403` fail-closed) | `denyEmptyKey = false` (fail-open) |
| `open-in-view=false` + `@EntityGraph` + `ScrollPosition` | `OSIV=true` / lazy N+1 / deep `OFFSET` |
| `JdbcAggregateTemplate` / `AggregateReference` | Heavy JPA proxies for simple aggregate roots |
| Bounded `HikariCP` + `leakDetectionThreshold` | Oversized pools exhausting DB `max_connections` |
| Immutable `Flyway` + `cleanDisabled = true` | Editing applied scripts / `flyway clean` in prod |
| `Jackson 3.x` `JsonMapper` + subtype allowlist | Unrestricted `enableDefaultTyping` (RCE) |

## Pre-flight checklist before declaring work done

- [ ] OAuth2 JWT checks issuer and audience; cookie routes keep CSRF enabled;
      `@PreAuthorize` annotations sit on externally invoked beans.
- [ ] Spring Cloud Gateway rate limiter sets `denyEmptyKey = true`.
- [ ] Every gRPC channel uses `TlsChannelCredentials` (no insecure/override flags),
      sends secrets via `CallCredentials`, and sets per-call `withDeadlineAfter`.
- [ ] Every Netty handler releases `ByteBuf` in `try/finally`, bounds
      `CompositeByteBuf`, closes TLS streams, and allows only TLS 1.3/1.2.
- [ ] `OkHttpClient` is a shared singleton with explicit connect/read/write/call
      timeouts and per-call overrides via `.newBuilder()`.
- [ ] `spring.jpa.open-in-view=false` is set; hot queries use `@EntityGraph` or DTO
      projections and `ScrollPosition.keyset()` pagination.
- [ ] `HikariCP` `maximumPoolSize * max_replicas < DB max_connections` and staging/CI
      enables `leakDetectionThreshold`.
- [ ] `Flyway` migrations are append-only (`validateOnMigrate = true`), follow
      Expand-Contract, and lock `cleanDisabled = true` in production.
- [ ] `Jackson 3.x` uses immutable `JsonMapper` with explicit subtype allowlisting;
      zero `enableDefaultTyping` anywhere in the codebase.
- [ ] Architecture intakes use [assets/adr-template.md](assets/adr-template.md);
      automated scans and reviews hand off to the companion gate scanner and read-only
      review workflow.

## Conventions used across this skill

- "OSIV" = Open Session in View (`spring.jpa.open-in-view`).
- "BFF" = Backend-for-Frontend server-side OAuth2/OIDC session host.
- "mTLS" = mutual TLS using `TlsChannelCredentials`.
- "Expand-Contract" = backward-compatible additive schema change, deploy, backfill,
  then later removal of deprecated columns.
- Default visibility to package-private (Java) or `internal` (Kotlin).

## Where to look inside this skill

- `references/` -- seven capability-indexed deep dives covering security, transport,
  persistence, pooling, migrations, serialization, web frameworks, and checklists.
- `assets/adr-template.md` -- 1-page MADR ADR + EARS intake template.
- `examples/spring_security_oauth2_gateway/` -- JWT Resource Server, BFF CSRF boundary,
  and fail-closed Gateway rate limiter configuration.
- `examples/grpc_netty_okhttp_client/` -- mTLS gRPC stub helper with deadlines,
  ref-counted Netty handler, and singleton `OkHttpClient` factory.
- `examples/jpa_flyway_jackson3/` -- JPA `@EntityGraph` + `ScrollPosition.keyset`,
  append-only Flyway SQL migration, and hardened `Jackson 3.x` `JsonMapper`.
