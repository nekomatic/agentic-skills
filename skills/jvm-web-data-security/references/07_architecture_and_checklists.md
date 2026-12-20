# Architecture Decisions, Style Rules, and Delivery Checklists

## Decision Matrix

## JVM Web, Data & Security Decision Matrix

Use after gathering answers to Questions 1--6.

| Option | Apply When | Do NOT Apply When | Key Risk | Trade-Off |
| --- | --- | --- | --- | --- |
| **Spring Security OAuth2 / `@EnableMethodSecurity`** | Enterprise JWT resource servers or BFF Auth Code apps | Disabling CSRF on cookie-backed browser sessions | Self-invoked `@PreAuthorize` bypasses Spring AOP proxy | Mature standards; keep CSRF on BFF cookies |
| **`grpc-java` (mTLS + Deadlines)** | Internal typed RPC & bounded bi-di streaming | Unbounded streams or missing per-call deadlines | `InsecureChannelCredentials` / `.overrideAuthority` in prod | Strict contracts; enforce `CallCredentials` |
| **`Netty 4.2` + `OkHttp` Singleton** | Low-level TCP/TLS protocols (`Netty`) or HTTP clients (`OkHttp`) | Instantiating `new OkHttpClient` per request | `ByteBuf` leaks / unclosed TLS `InputStream`s | High throughput; strict ref-counting & pooling |
| **`Spring Cloud Gateway` / `Micronaut 5.3.x`** | Edge routing/rate-limiting (`Gateway`) or fast-boot compile-time DI (`Micronaut`) | Fail-open `denyEmptyKey = false` rate limits | `TokenRelay` forwarding unintended tokens to untrusted upstreams | Clean edge/DI; validate routes & keys |
| **`Spring Data JDBC` vs. JPA (`OSIV=false`)** | Aggregate roots (`JDBC`) vs rich entity graphs (`@EntityGraph` + DTOs) | Relying on `open-in-view=true` lazy loading | N+1 query storms & deep `OFFSET` scans | Predictable SQL (`JDBC`) vs ORM flexibility |
| **`HikariCP` + Immutable `Flyway`** | Bounded production DB pools & versioned schema rollouts | Allowing `flyway.clean` in prod or editing applied SQL | Connection exhaustion or checksum drift outages | Safe rollouts; set `cleanDisabled = true` |
| **`Jackson 3.x` / `kotlinx.serialization`** | Immutable `JsonMapper` (`Jackson`) or zero-reflection Kotlin (`kotlinx`) | Polymorphic `enableDefaultTyping` on untrusted JSON | Deserialization RCE & reflection AOT/trim bloat | Explicit allowlisting & strict defaults |

### Anti-Patterns to Reject Explicitly in ADR

- `[-]` `InsecureChannelCredentials`, `.overrideAuthority`, or missing gRPC deadlines.
- `[-]` Per-request `OkHttpClient` instances or missing connect/read/write timeouts.
- `[-]` Unreleased Netty `ByteBuf`s, unbounded `CompositeByteBuf`, or unclosed TLS streams.
- `[-]` `Spring Cloud Gateway` `denyEmptyKey = false` or self-invoked `@PreAuthorize`.
- `[-]` `Jackson` `enableDefaultTyping` RCE, `open-in-view=true`, unbounded `HikariCP`, or `flyway.clean` in prod.

## Style Rules

## JVM Web, gRPC, Netty 4.2, Security & Data Style Rules

Companion reference for `jvm-web-data-and-security-style`. Original minimal
illustrations; zero verbatim copy from LGPL `Hibernate ORM`.

### Contents

- [1. Spring Security, Gateway & gRPC/Netty Transport](#1-spring-security-gateway--grpcnetty-transport)
- [2. OkHttp, Pooling & Persistence (`JPA` / `JDBC` / `HikariCP`)](#2-okhttp-pooling--persistence-jpa--jdbc--hikaricp)
- [3. `Flyway` Migrations & Safe JSON Serialization](#3-flyway-migrations--safe-json-serialization)
- [4. Review Checklist](#4-review-checklist)

---

### 1. Spring Security, Gateway & gRPC/Netty Transport

- Wire OAuth2 Resource Server JWT with explicit issuer/audience validation,
 stateless sessions, and `@EnableMethodSecurity` (`offset` ordering).
- Use Authorization Code login for server-side BFF cookie sessions; disable
 CSRF strictly on stateless bearer-token APIs.
- Keep Spring Cloud Gateway rate limiters fail-closed (`denyEmptyKey = true`).
- On `grpc-java`: configure `TlsChannelCredentials` (mTLS), pass bearer tokens
 in `CallCredentials`, and propagate `withDeadlineAfter(...)` per call.
- On `Netty 4.2`: always release `ByteBuf` in `try/finally`, bound
 `CompositeByteBuf`, close `SslContextBuilder` streams, and restrict TLS to
 `TLSv1.3` / `TLSv1.2`.

```java
ChannelCredentials creds = TlsChannelCredentials.newBuilder()
    .trustManager(caCertFile)
    .keyManager(clientCertFile, clientKeyFile)
    .build();
ManagedChannel channel = Grpc.newChannelBuilder("api.example.com:443", creds).build();
GreeterGrpc.GreeterBlockingStub stub = GreeterGrpc.newBlockingStub(channel)
    .withDeadlineAfter(1500, TimeUnit.MILLISECONDS);
```

---

### 2. OkHttp, Pooling & Persistence (`JPA` / `JDBC` / `HikariCP`)

- Share one singleton `OkHttpClient`; derive variants via `.newBuilder` with
 explicit read/write/call timeouts.
- Always set `spring.jpa.open-in-view=false`, load graphs explicitly with
 `@EntityGraph(attributePaths =...)`, project immutable `record` DTOs, and
 paginate via `ScrollPosition.keyset`.
- Consider `Spring Data JDBC` (`JdbcAggregateTemplate` + `AggregateReference`)
 to avoid lazy proxies in clean aggregate-root bounded contexts.
- Size `HikariCP` conservatively (`maxPool * maxReplicas < DB_max`), set
 `maxLifetime` below proxy idle timers, and enable `leakDetectionThreshold`
 in staging/CI.

```java
public record OrderSummary(String id, String status, String customerEmail) {}

@EntityGraph(attributePaths = {"customer"})
Optional<Order> findWithCustomerById(String id);
```

---

### 3. `Flyway` Migrations & Safe JSON Serialization

- Keep applied `Flyway` scripts immutable (`validateOnMigrate = true`), lock
 `cleanDisabled = true` in production, and deploy via Expand-Contract.
- **`Jackson 3.x`** (`tools.jackson.databind.json.JsonMapper`): build an
 immutable shared mapper with explicit polymorphic subtype allowlists --
 never `enableDefaultTyping`.
- **`kotlinx.serialization`**: use compile-time generated serializers on
 closed `sealed` hierarchies with explicit `classDiscriminator`. Do not mix
 Jackson and `kotlinx.serialization` on the same DTO contract.
- Enforce strict deserialization (`isLenient = false`,
 `coerceInputValues = false`).

---

### 4. Review Checklist

- `[ ]` Spring Security JWT validates issuer/audience; no self-invoked `@PreAuthorize`.
- `[ ]` Gateway rate limiter sets `denyEmptyKey = true`; CSRF intact on cookie endpoints.
- `[ ]` gRPC uses `TlsChannelCredentials`, `CallCredentials`, and per-call deadlines.
- `[ ]` Netty `4.2` releases `ByteBuf` in `try/finally` and enforces TLS `1.3`/`1.2`.
- `[ ]` Single `OkHttpClient` reused with explicit timeouts.
- `[ ]` `open-in-view=false`, `@EntityGraph`, `ScrollPosition.keyset`, bounded `HikariCP`.
- `[ ]` `Flyway` append-only with `cleanDisabled = true`.
- `[ ]` No `enableDefaultTyping`; strict JSON parsing; single serializer per DTO.

## Phase Exit Checklists

## Phase Checklists: JVM Web, Networking, gRPC, Netty, Data & Security Pipeline

`Reference (`web-grpc-netty-and-security.md`, `data-migrations-and-serialization.md`)

### Contents

- [Phase 1: Frame](#phase-1-frame)
- [Phase 2: Licensing, Auth & Persistence Gate](#phase-2-licensing-auth--persistence-gate)
- [Phase 3: Service / Transport / Data Build](#phase-3-service--transport--data-build)
- [Phase 4: TLS, Pool, Migration & JSON Audit](#phase-4-tls-pool-migration--json-audit)
- [Phase 5: Hygiene + Leak / Keyset / Security Tests](#phase-5-hygiene--leak--keyset--security-tests)
- [Phase 6: Ship](#phase-6-ship)

### Phase 1: Frame

- [ ] Web/DI runtime chosen: `Spring Security` + `Cloud Gateway` vs. `Micronaut 5.3.x` compile-time `BeanDefinition`.
- [ ] Persistence layer selected: `Spring Data JPA` vs. `Spring Data JDBC` (aggregate roots, zero lazy proxies) vs. `jOOQ`/`Exposed` (Data).
- [ ] Single JSON serializer chosen per DTO contract: `Jackson 3.x` (`tools.jackson.databind`) vs. `kotlinx.serialization` (never mixed) (Data ).

### Phase 2: Licensing, Auth & Persistence Gate

- [ ] **GATE-1** approved before adding dual-licensed/copyleft deps or mixing serializer contracts.
- [ ] `Hibernate ORM` (`LGPL-2.1`) and `jOOQ` Pro license obligations reviewed where applicable (Data ).
- [ ] `HikariCP` `maximumPoolSize` sized strictly so `maximumPoolSize * max_replicas < DB max_connections`, with `maxLifetime` shorter than idle kill timers and `connectionTimeout <= 30s` (Data ).
- [ ] `Flyway` configured with `validateOnMigrate = true` and `cleanDisabled = true` (Data ).

### Phase 3: Service / Transport / Data Build

- [ ] Spring Security OAuth2 Resource Server validates issuer/audience with stateless API sessions and `@EnableMethodSecurity` (`offset` vs. `@Transactional`).
- [ ] Browser login uses Authorization Code (`OAuth2LoginConfigurer`) keeping tokens server-side; CSRF enabled on cookie endpoints.
- [ ] `grpc-java` sets per-call `withDeadlineAfter`, `TlsChannelCredentials`, `CallCredentials` for bearer secrets (`ClientInterceptor` for non-secret metadata only), and bounded `StreamObserver` waits.
- [ ] `Netty 4.2` wraps `ByteBuf` handling in `try/finally { ReferenceCountUtil.release(buf); }`, bounds `CompositeByteBuf` `maxNumComponents`, and sets `.protocols("TLSv1.3", "TLSv1.2")` closing caller `InputStream`s after `build`.
- [ ] `OkHttp` uses one shared singleton `OkHttpClient` deriving overrides via `newBuilder` with explicit connect/read/write/call timeouts.
- [ ] Spring Cloud Gateway keeps `denyEmptyKey = true` (`403`) on `RequestRateLimiterGatewayFilterFactory`.
- [ ] `Spring Data JPA` uses `@EntityGraph` (`FETCH`), immutable `record`/`data class` projections, `ScrollPosition.keyset`, and `spring.jpa.open-in-view=false` (Data).
- [ ] `Jackson 3.x` uses one shared immutable `JsonMapper` with explicit `@JsonSubTypes`/`BasicPolymorphicTypeValidator`; `kotlinx.serialization` uses closed `sealed` polymorphism + `isLenient = false`/`coerceInputValues = false` (Data --).

### Phase 4: TLS, Pool, Migration & JSON Audit

- [ ] **GATE-2** approved before disabling CSRF on any route, changing CA/mTLS, allowing polymorphic JSON, or touching `Flyway` history.
- [ ] Zero `InsecureChannelCredentials.create` and zero `.overrideAuthority(...)` in production gRPC clients.
- [ ] Zero per-request `new OkHttpClient` calls and zero unbounded timeouts.
- [ ] Zero unreleased `ByteBuf`s and zero unclosed `SslContextBuilder` `InputStream`s.
- [ ] Zero `denyEmptyKey = false` rate limiters and zero self-invoked `@PreAuthorize` methods.
- [ ] Zero `enableDefaultTyping` / unbounded polymorphic JSON (Data ).
- [ ] Zero `OSIV = true` and zero oversized `HikariCP` pools (Data ).
- [ ] Zero edited applied `Flyway` migrations and zero `flyway clean` in prod (Data ).

### Phase 5: Hygiene + Leak / Keyset / Security Tests

- [ ] Retry counter tracked (max **3** fix cycles before escalating).
- [ ] JVM hygiene confirmed: immutable DTO `record`/`data class`, zero `!!`, zero-copy `CompositeByteBuf`/keyset reads, narrow package-private/`internal` visibility.
- [ ] `-Dio.netty.leakDetection.level=PARANOID` and `HikariCP` `leakDetectionThreshold` pass cleanly in CI/staging.
- [ ] Gateway `TokenRelay` empty-principal/expired-token edge cases (`TODO` at L69/L92) verified with tests.
- [ ] Keyset pagination, strict JSON rejection, and `Flyway` dry-run checksum tests pass.

### Phase 6: Ship

- [ ] **GATE-3** approved before applying prod `Flyway` migrations or deploying gateway/TLS updates.
- [ ] `Flyway` runs as a locked pre-deploy job using Expand-Contract (Data ).
- [ ] Rollback release tag pinned and pool/latency/rate-limit alerts verified.
