# ADR-NNN: JVM Web, Data, Migration & Security Architecture

- **Status**: Proposed (awaiting user sign-off)
- **Runtime**: JVM (Java `21+` / Kotlin `2.x`) | Spring Boot / Micronaut `5.3.x`
- **Scope**: Security | gRPC/Netty/OkHttp | Gateway | Persistence | Flyway | Serialization

## Context & Decision Drivers

- Runtime & DI choice (`Spring Boot` vs `Micronaut`): `<fill>`
- Auth model (OAuth2 JWT resource server vs BFF + CSRF): `<fill>`
- Persistence shape (aggregate root `JDBC` vs JPA + `@EntityGraph`): `<fill>`
- Throughput, Netty TLS, and pooling constraints: `<fill>`

## Considered Options

1. `<Web/Auth: Spring Security JWT vs BFF + CSRF vs Micronaut>`
2. `<Transport: grpc-java mTLS / Netty 4.2 / OkHttp singleton / Cloud Gateway>`
3. `<Data & JSON: Spring Data JDBC vs JPA (OSIV=false); Jackson 3.x vs kotlinx.serialization>`

## Decision & Trade-Offs

- **Chosen Stack**: `<options>`
- **Why Not Alternatives**: `<1-2 concise sentences>`
- **Accepted Downsides**: `<trade-off>`

## Requirements (EARS + RFC 2119)

- **REQ-01 (Ubiquitous)**: External/edge auth MUST enforce `@EnableMethodSecurity` on proxied boundaries, keep CSRF on cookie-backed BFFs, and set `denyEmptyKey = true` on gateway rate limiters.
- **REQ-02 (Ubiquitous)**: `grpc-java` clients MUST set deadlines, `TlsChannelCredentials` (mTLS), and `CallCredentials`; `OkHttpClient` MUST be a shared singleton using `.newBuilder` for per-call timeouts.
- **REQ-03 (Where)**: WHERE `Netty 4.2` handles buffers/TLS, code MUST release `ByteBuf` via `ReferenceCountUtil.release`, bound `CompositeByteBuf`, and enforce TLS `1.3`/`1.2`.
- **REQ-04 (Ubiquitous)**: Relational services MUST set `open-in-view=false`, bound `HikariCP` with leak detection, use keyset `ScrollPosition` pagination, keep `Flyway` migrations immutable with `cleanDisabled = true`.
- **REQ-05 (Ubiquitous)**: JSON deserializers MUST use immutable `Jackson 3.x` `JsonMapper` with strict defaults and explicit polymorphic allowlisting (or zero-reflection `kotlinx.serialization`); `enableDefaultTyping` is forbidden.

## Sign-Off Gate

- [ ] User confirmed auth/CSRF, gRPC/Netty/OkHttp, and gateway rate-limit posture.
- [ ] User confirmed persistence model, `HikariCP`/`Flyway` policy, and serializer hardening.
- [ ] Ready to hand off to implementation.
