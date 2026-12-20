---
name: jvm-web-data-and-security-review
description: >-
  Read-only Pass 2 critic auditing JVM web, gRPC, Netty 4.2, OkHttp, Spring
  Security/Gateway, Micronaut, Spring Data JPA/JDBC, HikariCP, Flyway, Jackson 3.x,
  and kotlinx.serialization. USE FOR: Two-pass reviews of
  InsecureChannelCredentials, missing gRPC deadlines, unreleased Netty ByteBufs,
  per-request OkHttpClient, denyEmptyKey=false, self-invoked @PreAuthorize, OSIV
  enabled, unbounded HikariCP pools, edited Flyway migrations, enableDefaultTyping
  RCE, and LGPL Hibernate bundling. DO NOT USE FOR: Kafka/Resilience4j/KSP/AI
  reviews or implementing new web/data services.
license: MIT
allowed-tools: Read Grep Glob
compatibility: Java 21+ and Kotlin JVM (Spring Security/Data/Gateway, gRPC, Netty 4.2, OkHttp, HikariCP, Flyway, Jackson 3.x, kotlinx.serialization); read-only Pass 2 audit.
metadata:
  style: review
  read-only: "true"
---

# JVM Web, Data & Security Two-Pass Critic

Read-only Pass 2 reviewer for JVM HTTP/gRPC security, Netty 4.2 transport, database
persistence, Flyway migrations, and JSON serialization. Pairs with the JVM web, data,
and security engineering guidance and companion static gate scanner.

## Core safety and read-only rules

1. **Do not modify repository files** unless explicitly asked to apply a specific diff.
2. **No execution**: Use `Read`, `Grep`, and `Glob` only. Never run `mvn`, `gradle`,
   `java`, or database migrations.
3. **Full rubric**: Load [references/audit-rubric.md](references/audit-rubric.md) before
   finalizing Pass 1 and Pass 2.

## Two-pass review protocol

### Pass 1 -- Defect scan

- Inspect Spring Security/Gateway/MethodSecurity configs, gRPC channels/streams,
  Netty `ByteBuf` ref-counts and TLS contexts, and OkHttp client instantiation.
- Inspect JPA/JDBC `@EntityGraph`, `open-in-view`, `ScrollPosition`, `HikariCP` sizing,
  `Flyway` migration history, `Jackson 3.x` `JsonMapper`, and `kotlinx.serialization`.
- Record hits with severity (`BLOCK` / `CONCERNS` / `INFO`), exact `file:line`, and
  observed evidence.

### Pass 2 -- Verification and minimal diff proposal

- Confirm compensating controls: mTLS `TlsChannelCredentials`,
  `ReferenceCountUtil.release` in `try/finally`, singleton `OkHttpClient`,
  `denyEmptyKey = true`, `open-in-view=false`, `cleanDisabled = true`, and explicit
  subtype allowlisting / closed `sealed` polymorphism.
- Filter intentional safe exceptions (for example, stateless bearer-only APIs with
  explicit CSRF exemption).
- Emit verdict (`BLOCK` / `CONCERNS` / `CLEAN`) and minimal inline unified diffs
  without editing files on disk.

## Output contract

```markdown
## JVM Web, Data & Security Verdict: BLOCK | CONCERNS | CLEAN
- Scope: <files reviewed>
- Stack: <Spring Security/Gateway | gRPC/Netty/OkHttp | JPA/JDBC/Flyway | Jackson/kotlinx>

| # | Severity | Rule | Location | Evidence | Verified Fix |
| --- | --- | --- | --- | --- | --- |
| 1 | BLOCK | gRPC TLS | `GrpcClient.java:37` | `InsecureChannelCredentials.create()` | Use `TlsChannelCredentials` mTLS + deadlines |

### Minimal Diff Proposals
(concise fenced `diff` blocks for BLOCK / CONCERNS only)

### False Positives Filtered (Pass 2)
- <pure bearer API disabling CSRF with explicit justification kept and why>
```

## Top high-signal checks

| Severity | What triggers it | Preferred replacement |
| --- | --- | --- |
| `BLOCK` | gRPC `InsecureChannelCredentials` / `.overrideAuthority` or missing deadlines | `TlsChannelCredentials` mTLS + per-call deadlines |
| `BLOCK` | Gateway `denyEmptyKey = false` or self-invoked `@PreAuthorize` proxy bypass | `denyEmptyKey = true` + external bean call |
| `BLOCK` | Jackson `enableDefaultTyping` or unbounded polymorphic deserialization | Closed `sealed` (`kotlinx`) or `BasicPolymorphicTypeValidator` |
| `BLOCK` | Editing applied `Flyway` migrations or `cleanDisabled = false` in prod | Immutable versioned scripts + `validateOnMigrate = true` |
| `BLOCK` | Unreleased Netty `ByteBuf` / unclosed TLS `InputStream` | `ReferenceCountUtil.release` + bounded `CompositeByteBuf` |
| `CONCERNS` | Per-request `OkHttpClient` or missing connect/read/write timeouts | Singleton `OkHttpClient` + `.newBuilder()` timeouts |
| `CONCERNS` | `spring.jpa.open-in-view=true` or unbounded `HikariCP` `maximumPoolSize` | `open-in-view=false`, `@EntityGraph`, `ScrollPosition.keyset` |
| `CONCERNS` | Unreviewed `LGPL-2.1` Hibernate bundling or mixed JSON serializers | Legal review or `Spring Data JDBC`; one serializer per DTO |
