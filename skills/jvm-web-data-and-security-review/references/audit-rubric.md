# JVM Web, Data & Security Two-Pass Audit Rubric

## Severity Rules

- **`BLOCK`**: Transport/auth bypass, polymorphic JSON RCE, schema wipe/checksum corruption, or native ByteBuf memory leaks.
- **`CONCERNS`**: Connection/socket exhaustion, OSIV-masked N+1 queries, deep `OFFSET`, or unreviewed LGPL bundling.
- **`INFO`**: Clean `Micronaut 5.3.x` compile-time DI, `Spring Data JDBC` aggregates, `kotlinx.serialization` strict defaults.

## Rule Catalog

### -- Insecure gRPC Channels or Missing Deadlines (`BLOCK`)
- **Look for**: `InsecureChannelCredentials.create`, `.overrideAuthority(...)`, or RPC stubs without `withDeadlineAfter`.
- **Fix**: Configure `TlsChannelCredentials` mTLS + `CallCredentials` and enforce explicit per-call deadlines.

### -- Fail-Open Gateway Keys or Self-Invoked `@PreAuthorize` (`BLOCK`)
- **Look for**: Spring Cloud Gateway `denyEmptyKey = false` or calling an `@PreAuthorize`-annotated method on `this` (bypassing Spring proxy).
- **Fix**: Set `denyEmptyKey = true`, check `TokenRelay` edge cases, and route secured methods through an injected bean.

### -- Unrestricted Polymorphic JSON (`BLOCK`)
- **Look for**: Legacy Jackson `enableDefaultTyping` or permissive `PolymorphicTypeValidator` allowing arbitrary gadget classes.
- **Fix**: Use shared immutable `Jackson 3.x` `JsonMapper` with explicit `@JsonSubTypes` or closed `kotlinx.serialization` `sealed` hierarchies.

### -- Mutated `Flyway` Migrations or Prod `clean` (`BLOCK`)
- **Look for**: Modifying already-applied `V*__*.sql` scripts or allowing `cleanDisabled = false` in production.
- **Fix**: Keep applied migrations immutable, set `validateOnMigrate = true` and `cleanDisabled = true`.

### -- Unreleased Netty `ByteBuf` or Unclosed TLS Streams (`BLOCK`)
- **Look for**: Handlers skipping `ReferenceCountUtil.release`, unbounded `CompositeByteBuf` accumulation, or unclosed key/truststore `InputStream`.
- **Fix**: Release in `finally`, bound buffer depth, close streams with `try-with-resources`, and enforce TLS 1.3/1.2.

### -- Per-Request `OkHttpClient` or Missing Timeouts (`CONCERNS`)
- **Look for**: `new OkHttpClient` inside request loops or omitting explicit connect/read/write/call timeouts.
- **Fix**: Share one singleton `OkHttpClient` and derive per-route timeouts via `.newBuilder`.

### -- OSIV Enabled or Oversized `HikariCP` Pools (`CONCERNS`)
- **Look for**: `spring.jpa.open-in-view=true` (or omitted default), deep `OFFSET`, or `maximumPoolSize` exceeding `DB max_connections / max_replicas`.
- **Fix**: Disable OSIV, add `@EntityGraph` / DTO projections / `ScrollPosition.keyset`, and tune pools with `leakDetectionThreshold`.

### -- Unreviewed `LGPL-2.1` Bundling or Mixed Serializers (`CONCERNS`)
- **Look for**: Redistributing `Hibernate ORM` (`LGPL-2.1`) without compliance review, or serializing one DTO with both Jackson and `kotlinx.serialization`.
- **Fix**: Document license compliance or prefer `Spring Data JDBC` / `jOOQ`; standardize one serializer per contract.

## Pass 2 False-Positive Filters

- Disabling CSRF strictly on stateless pure-bearer JWT APIs (no cookie auth) is **CLEAN**.
- `ClientInterceptor` attaching non-secret trace/correlation headers is **INFO**.
- `ignoreUnknownKeys = true` deliberately enabled on forward-compatible external webhooks is **CLEAN**.
