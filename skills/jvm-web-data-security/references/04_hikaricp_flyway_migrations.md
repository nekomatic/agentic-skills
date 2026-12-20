# HikariCP Sizing and Flyway Immutable Migrations

## Persistence and Migrations Overview

## Spring Data JPA/JDBC, HikariCP & Flyway Migrations

Source basis: (`spring-data-jpa @ f3ddf89`, `spring-data-jdbc @ 8e6dbd4`, `HikariCP @ a4d93f4`, `flyway @ 97a7cee`, all `Apache-2.0`). Cross-link: (`jOOQ`, `Exposed`).

### Spring Data JPA Hygiene

- **Disable Open-Session-in-View (`OSIV`)**: Always set `spring.jpa.open-in-view=false`. Keeping OSIV enabled pins scarce DB connections during slow HTTP/JSON writes and hides controller N+1 lazy loads until production traffic hits.
- **Explicit fetch plans**: Annotate query methods with `@EntityGraph(attributePaths =...)` (defaults to `FETCH`) so required associations load predictably in one round trip.
- **DTO projections**: Project read endpoints into immutable Java `record` or Kotlin `data class` DTOs rather than returning managed entities (blocks recursive JSON serialization and accidental field leaks).
- **Keyset pagination**: Prefer `ScrollPosition.keyset` (`KeysetScrollSpecification`) over deep `OFFSET` scans so page latency stays logarithmic on indexed sort keys.

### Spring Data JDBC (Lean DDD Aggregates)

- `JdbcAggregateTemplate` loads and persists entire aggregate roots explicitly, linking across aggregate boundaries via typed `AggregateReference` IDs.
- Zero runtime lazy proxies, zero `LazyInitializationException`, and zero hidden dirty-checking writes when bounded contexts map cleanly to simple aggregates.

### HikariCP Pool Sizing & Leak Detection

- Keep `maximumPoolSize` conservative and bounded so `maximumPoolSize * max_replicas < DB max_connections` (start near the default `10`, tune via benchmark).
- Configure `maxLifetime` shorter than database or proxy idle connection kill timers.
- Keep `connectionTimeout` tight (`<= 30s`) so callers fail fast under saturation rather than queueing endlessly.
- Enable `leakDetectionThreshold` in staging and CI to catch unclosed borrows before production.

### Flyway Immutable Migrations

- Treat applied SQL scripts as append-only immutable history with `validateOnMigrate = true`.
- Keep `cleanDisabled = true` in all production and shared environments to block accidental schema wipes.
- Avoid casual `outOfOrder = true`; run migrations as a locked pre-deploy job following Expand-Contract sequencing.
- **Anti-pattern**: Editing an already-applied `V1__init.sql` breaks checksum validation across environments and masks drift.

### Checklist

- [ ] `spring.jpa.open-in-view=false` set explicitly; zero raw JPA entities returned over HTTP.
- [ ] Large list endpoints use `ScrollPosition.keyset` instead of deep `OFFSET`.
- [ ] `HikariCP` `maximumPoolSize * max_replicas < DB max_connections` with leak detection in staging.
- [ ] `Flyway` scripts immutable, `validateOnMigrate = true`, `cleanDisabled = true`.

## HikariCP Sizing and Leak Detection

## `HikariCP`: Pool Sizing, `maxLifetime` & Leak Detection

Distilled from cross-source engineering best practices and official documentation.

### Conservative Sizing Formula

- Start near `HikariConfig`'s default (`maximumPoolSize = 10`), tuned by benchmark.
- Hard invariant: **`maximumPoolSize * max_replicas < DB max_connections`** (leave headroom for admin, migrations, and rolling surge pods).
- Oversized pools (`100+` per pod) increase lock contention and crash databases during horizontal autoscaling.

### Key Timeout & Rotation Parameters

| Property | Guidance |
| --- | --- |
| `connectionTimeout` | Keep tight (`<= 30s`, often `3s--5s` for fail-fast APIs) |
| `maxLifetime` | Default `30m`; set **shorter** than DB, PgBouncer, or cloud LB idle kill timers |
| `idleTimeout` | Default `10m` (applies only when `minimumIdle < maximumPoolSize`) |
| `leakDetectionThreshold` | Enable in staging/CI (e.g., `10s--30s`) to catch unclosed borrows immediately |

## Flyway Immutable Migrations

## `Flyway`: Immutable Versioned Migrations & Safety

Distilled from cross-source engineering best practices and official documentation.

### Append-Only History & Checksums

- Treat every deployed `V*__*.sql` migration as **immutable**: editing an applied script breaks cross-environment checksums. Fix mistakes with a new forward versioned migration.
- Keep **`validateOnMigrate = true`** and **`cleanDisabled = true`** in production configs (prevents accidental full schema wipe on a misconfigured job).
- Avoid casual `outOfOrder = true` (obscures execution order across branches/environments).

### Zero-Downtime Rollout Pattern

1. Execute `Flyway` as a **single-shot pre-deploy locked job** rather than racing inside N autoscaling app pods.
2. Pair schema changes with **Expand-Contract** (add nullable -> dual-write -> backfill -> switch reads -> drop old column in a later release) so rolling pods stay compatible.

## Quick Reference Summary

## JVM Data, Migrations & Serialization

### 1. Spring Data JPA/JDBC, HikariCP & Flyway (--,)

- Disable Open-Session-in-View (`spring.jpa.open-in-view=false`) so DB connections release before slow HTTP serialization.
- Declare `@EntityGraph(FETCH)` and project straight into immutable `record` / `data class` DTOs; use `ScrollPosition` keyset pagination over deep `OFFSET`.
- Prefer **`Spring Data JDBC`** aggregate-root persistence when lazy proxies and dirty checking add unwanted complexity.
- Size **`HikariCP`** conservatively (`maximumPoolSize < DB_max / max_replicas`), configure `maxLifetime`, `connectionTimeout`, and `leakDetectionThreshold` in staging/CI.
- Keep **`Flyway`** migrations immutable/append-only with checksum validation and **`cleanDisabled = true`**.

### 2. Jackson 3.x & `kotlinx.serialization`

- In **`Jackson 3.x`** (`tools.jackson.databind`), share immutable `JsonMapper` instances and allowlist polymorphic subtypes explicitly -- **never** call `enableDefaultTyping`.
- For Kotlin/KMP/GraalVM Native, prefer compile-time zero-reflection **`kotlinx.serialization`** with closed `sealed` polymorphism.
- Enforce strict ingress defaults (`isLenient = false`, `coerceInputValues = false`), and avoid mixing Jackson and `kotlinx.serialization` on the same DTO contract.
