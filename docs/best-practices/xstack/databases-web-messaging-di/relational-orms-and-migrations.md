# Cross-Stack Relational ORMs, Type-Safe SQL & Schema Migrations

| Field | Value |
| --- | --- |
| **Domain** | `databases-web-messaging-and-di` (Subject I, `INV-026` Doc 1/4) |
| **Target Scope** | `.NET <= 10` (`EF Core`, `Marten`, `DapperAOT`), JVM (`jOOQ`, `JetBrains Exposed`), Python `3.11+` (`SQLAlchemy 2.x Async`), and Rust (`SQLx`) |
| **Side** | Backend / Data Access / Schema Migration Tooling |
| **Justification Rubric** | [methodology.md](../../methodology.md) (5-Pillar Rubric) |
| **Primary Evidence** | `INV-026/01` (`P01`--`P14`, Section 2) |
| **Cross-Linked Docs** | [solution-backend-arch-eip-cap-and-distributed-tx.md](../../architecture/solution-and-backend/solution-backend-arch-eip-cap-and-distributed-tx.md) (Subject G), [architecture-docs-diagrams-and-modernization.md](../../architecture/solution-and-backend/architecture-docs-diagrams-and-modernization.md) (Expand-Contract), [python-engineering.md](../../python/core/python-engineering.md) (Subject C) |

---

## 1. Context & When to Apply

Use this guide when choosing or hardening relational data-access layers, async connection pools, concurrency checks, pagination, bulk writes, and schema migrations across **`.NET <= 10`, JVM, Python, and Rust**.

**Cap & license hygiene**: `.NET` recommendations target **`.NET 8 / 9 / 10` exclusively** (excluding post-.NET 10 previews tracked on upstream `efcore`/`marten` branches). `jOOQ` is dual-licensed (Apache-2.0 OSS vs Commercial Pro for Oracle/SQL Server/DB2). All snippets below are minimal, original illustrations.

---

## 2. Decision & Justification Matrix (`[+]` vs. `[ ]` vs. `[-]`)

| ID | Status | Pattern / Decision | Primary Evidence | 5-Pillar Summary (Correctness / Sec / Perf / Maint / Ops) |
| --- | --- | --- | --- | --- |
| `BP-01` | `[+]` | `NoTracking` read defaults & DTO projections (`EF Core` / `SQLAlchemy Core` / `FromRow`) | `P01` (`efcore/QueryTrackingBehavior.cs`) | Eliminates unnecessary snapshot memory and GC pressure on read endpoints |
| `BP-02` | `[+]` | Async-only `BeginTransactionAsync` + `IAsyncDisposable` scoped teardown | `P02` (`marten/IDocumentSession.cs`) | Stops thread-pool starvation and threads cancellation tokens to drivers |
| `BP-03` | `[+]` | Compile-time SQL & schema verification (`sqlx-macros` / `jOOQ` / `DapperAOT`) | `P04` (`sqlx`, `jOOQ`, `DapperAOT`) | Shifts typos, type mismatches, and SQLi from prod runtime to compile errors |
| `BP-04` | `[+]` | Keyset pagination (`.seek(...)`) over deep `OFFSET` scans | `P05` (`jOOQ/SelectSeekStep1.java`) | Stable `O(log N + page_size)` B-tree scans immune to concurrent write skips |
| `BP-05` | `[+]` | Explicit eager loading (`selectinload`/`joinedload`) + **`raiseload`** guard | `P06` (`sqlalchemy/strategy_options.py`) | Turns hidden N+1 regressions into immediate CI exceptions |
| `BP-06` | `[+]` | Bounded async pools (`max_connections`, timeouts, `max_lifetime`, slow-acquire logs) | `P08` (`sqlx/pool/options.rs`) | Prevents autoscaling connection storms and rotates DNS/failover cleanly |
| `BP-07` | `[+]` | Bounded tx retries, query timeouts & identity-map cache caps (`DatabaseConfig`) | `P09` (`Exposed/DatabaseConfig.kt`) | Bounds batch heap usage and retries only transient deadlock/serialization errors |
| `BP-08` | `[+]` | Advisory-locked, checksummed, Expand-Contract pre-deploy migrations (`sqlx::migrate!()`) | `P10` (`sqlx/migrate/migrator.rs`) | Stops multi-replica DDL races and zero-downtime schema breakage |
| `BP-09` | `[+]` | Chunked batch writes (`500--5,000` rows), binary `COPY` & Outbox+Fencing inside ACID | `P11`, `P13` (Subject G) | Cuts round-trips 100x without huge locks; keeps outbox & version check atomic |
| `CP-01` | `[ ]` | `jOOQ` dual-license evaluation (Apache-2.0 OSS vs Commercial Pro) | `P14` (`jOOQ/LICENSE`) | Verify commercial DB licensing before shipping Oracle/SQL Server/DB2 builds |
| `CP-02` | `[ ]` | Choosing `EF Core` / `Marten` / `DapperAOT` / `jOOQ` / `Exposed` / `SQLAlchemy` / `SQLx` | Section 2 matrix | Match AOT needs, SQL control, and change-tracking overhead to workload |
| `AP-01` | `[-]` | Opt-in optimistic concurrency trap (`mt_version` exists != guard emitted!) | `P03` (`marten/DocumentDiagnosticsWriter.cs`) | Silent lost updates unless `UseOptimisticConcurrency = true` emits `WHERE` |
| `AP-02` | `[-]` | Implicit sync lazy-loading in async ORMs (`AsyncSession` `MissingGreenlet`) | `P07` (`sqlalchemy/ext/asyncio/session.py`) | Crashes async handlers at runtime on unloaded relationship attributes |
| `AP-03` | `[-]` | SQL string interpolation, deep `OFFSET` & blind prod startup auto-migrate | `P12` (OWASP SQLi, Subject G) | Critical SQLi RCE/leak, `O(N)` DB CPU spikes, and destructive DDL races |

---

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### `[+]` BP-01: Default Read-Only Queries Without Change Tracking (`P01`)

- **Why Best Practice**: Change tracking (`TrackAll`) snapshots every materialized row for `SaveChanges()`. Default read endpoints to `QueryTrackingBehavior.NoTracking` (or `NoTrackingWithIdentityResolution` for graph deduplication) and project DTOs (`Select(...)`) to trim wire bytes, memory, and GC pauses.

### `[+]` BP-02: Async-Only Transaction Boundaries (`P02`)

- **Why Best Practice**: Keep transaction open/commit/rollback async (`BeginTransactionAsync(ct)`, `SaveChangesAsync(ct)`) wrapped in `await using` (`IAsyncDisposable`) so aborted scopes return pooled connections deterministically without starving thread-pool workers.

### `[+]` BP-03: Compile-Time SQL & Schema Verification (`P04`)

- **Why Best Practice**: Prefer **`sqlx::query!`** (with offline `.sqlx/` cache for CI without a live DB), **`jOOQ`** generated table/record classes, or **`DapperAOT`** (`[DapperAot]` zero-reflection source-gen, Native AOT friendly) so SQL typos, wrong column types, and nullability mismatches fail at compile time.

### `[+]` BP-04: Keyset Pagination (`.seek(...)`) Over Deep `OFFSET` (`P05`)

- **Why Best Practice**: Replace `OFFSET 100000 LIMIT 50` (`O(N)` scan + skipped/duplicated rows under concurrent writes) with composite-indexed keyset/cursor predicates (`WHERE (created_at, id) < ($1, $2) ORDER BY created_at DESC, id DESC LIMIT $3`, modeled by `jOOQ` `.seek(...)`). Reserve `OFFSET` strictly for small bounded admin tables.

### `[+]` BP-05: Explicit Eager Loading + `raiseload` Guard (`P06`)

- **Why Best Practice**: Load collections with `selectinload` (batched `WHERE parent_id IN (...)`) / `EF Core AsSplitQuery()` and scalar FKs with `joinedload`. Enable **`raiseload("*")`** in async/API models so accessing any un-preloaded attribute throws immediately in tests rather than slipping N+1 queries into production.

### `[+]` BP-06: Bounded Async Connection Pools & Slow-Acquire Telemetry (`P08`)

- **Why Best Practice**: Configure explicit `min_connections`, `max_connections` (sized strictly below DB `max_connections / max_replicas`), `acquire_timeout`, `idle_timeout`, `max_lifetime` (DNS/failover rotation), fair queueing, and `acquire_slow_threshold` logging on every pool (`Npgsql`, `HikariCP`, `asyncpg`, `sqlx::Pool`).

### `[+]` BP-07: Bounded Retries, Query Timeouts & Cache Caps (`P09`)

- **Why Best Practice**: Centralize resilience defaults (`defaultMaxAttempts = 3` w/ backoff for deadlock/serialization errors *only*, `defaultQueryTimeout`, slow-query warning thresholds, `defaultReadOnly` for reads) and cap per-transaction identity-map caches (`maxEntitiesToStoreInCachePerEntity`) so batch jobs never OOM.

### `[+]` BP-08: Locked, Checksummed, Expand-Contract Migrations (`P10`)

- **Why Best Practice**: Run migrations as a **single-shot pre-deploy CI/CD job** (or advisory-locked `sqlx::migrate!()` with `locking = true`, checksums tracked in `_sqlx_migrations`). Pair with **Expand-Contract** (add nullable column -> dual-write -> backfill -> switch reads -> drop old column in a later release) so rolling deployments remain zero-downtime.

### `[+]` BP-09: Chunked Batch Writes & Atomic Outbox + Fencing (`P11`, `P13`)

- **Why Best Practice**: Batch bulk inserts (`500--5,000` rows per tx) via `batchStore`, `ExecuteUpdateAsync`, binary `COPY`, or `UNNEST` to eliminate 10,000-RTT loops without holding massive locks. Write **Transactional Outbox** rows and **optimistic version / fencing token** guards inside the **same local ACID transaction** ([solution-backend-arch-eip-cap-and-distributed-tx.md](../../architecture/solution-and-backend/solution-backend-arch-eip-cap-and-distributed-tx.md) `BP-03`/`BP-07`).

```sql
-- Original minimal optimistic-concurrency + fencing update guard
UPDATE documents
SET body_json = $1, version = version + 1
WHERE id = $2 AND version = $3;
-- Assert rows_affected == 1; 0 rows => raise conflict/concurrency error (never ignore!).
```

### `[ ]` CP-01: `jOOQ` Dual-License Gate (`P14`)

- **Apply Only When**: Using `jOOQ` against OSS databases (`PostgreSQL`, `MySQL`, `SQLite`, `H2` under Apache-2.0). Obtain a commercial `jOOQ Pro` license before targeting Oracle, SQL Server, or DB2.

### `[ ]` CP-02: ORM / SQL Layer Selection (`INV-026/01` Section 2)

- **Apply Only When**: Picking per-stack defaults: `.NET <= 10` (`DapperAOT` for AOT/perf, `EF Core` for rich UoW, `Marten` for Postgres docs/events), JVM (`jOOQ` for SQL-first, `Exposed` for Kotlin DSL), Python (`SQLAlchemy 2.x Async`), Rust (`SQLx` for static zero-reflection binaries).

---

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### `[-]` AP-01: Opt-In Optimistic Concurrency Trap (`P03`)

- **What It Looks Like**: Assuming a table with a version column (`mt_version` in `Marten`) automatically prevents lost updates without verifying `UseOptimisticConcurrency = true` emits `WHERE mt_version = @expected`.
- **Why It Is a Bad Practice**: Concurrent writers silently overwrite each other with zero conflict error.
- **Replace With**: Enable optimistic concurrency explicitly, assert `UPDATE ... WHERE version = @expected` in integration tests, and fail on `rows_affected == 0` (`BP-09`).

### `[-]` AP-02: Implicit Sync Lazy-Loading in Async ORMs (`P07`)

- **What It Looks Like**: Traversing unloaded relationships (`order.items`) inside Python `AsyncSession` (crashes with `MissingGreenlet`), `EF Core`, or `Exposed`.
- **Why It Is a Bad Practice**: Attempts blocking sync I/O on async event loops or triggers unbounded N+1 round-trips.
- **Replace With**: Explicit `selectinload`/`joinedload`/`Include` + `raiseload("*")` (`BP-05`).

### `[-]` AP-03: SQL String Interpolation, Deep `OFFSET` & Prod Auto-Migrate (`P12`)

- **What It Looks Like**: Interpolating user input into SQL strings, paginating large tables via `OFFSET`, or letting N rolling app replicas execute destructive DDL (`DROP COLUMN`) on startup.
- **Why It Is a Bad Practice**: Enables SQL injection, degrades queries to `O(N)`, and races/breaks live pods during deploys.
- **Replace With**: 100% parameterized queries (allowlist dynamic column/sort names), keyset `.seek(...)` pagination (`BP-04`), and locked Expand-Contract pre-deploy migrations (`BP-08`).

---

## 5. Production Hardening & Review Checklist

- [ ] Read endpoints default to `NoTracking` / DTO projections (`BP-01`).
- [ ] Transactions are async-only with `IAsyncDisposable` rollback safety (`BP-02`).
- [ ] Optimistic concurrency emits `WHERE version = @expected` and asserts `rows_affected == 1` (`BP-09`, `AP-01`).
- [ ] Eager loading uses `selectinload`/`joinedload`/`AsSplitQuery` with `raiseload` in tests (`BP-05`, `AP-02`).
- [ ] Pagination uses composite-indexed keyset cursors, not deep `OFFSET` (`BP-04`, `AP-03`).
- [ ] Connection pools set explicit max size, acquire timeout, `max_lifetime`, and slow-acquire telemetry (`BP-06`).
- [ ] Migrations run locked pre-deploy via Expand-Contract; bulk writes chunk `500--5,000` rows (`BP-08`, `BP-09`).
- [ ] `.NET` targets stay strictly `<= .NET 10`; `jOOQ` commercial DB licensing verified (`CP-01`, `CP-02`).

---

## 6. Source Citations

- Justification rubric: [methodology.md](../../methodology.md)
- Primary static research (`P01`--`P14`): `INV-026/01`
- Cross-linked docs:
  - [solution-backend-arch-eip-cap-and-distributed-tx.md](../../architecture/solution-and-backend/solution-backend-arch-eip-cap-and-distributed-tx.md)
  - [architecture-docs-diagrams-and-modernization.md](../../architecture/solution-and-backend/architecture-docs-diagrams-and-modernization.md)
  - [python-engineering.md](../../python/core/python-engineering.md)
- Upstream provenance: `JasperFx/marten @ 80a49d9` MIT, `dotnet/efcore @ 3276652` MIT, `DapperLib/DapperAOT @ 5f020b9` Apache-2.0, `jOOQ/jOOQ @ f3d6fa5` Apache-2.0/Pro, `JetBrains/Exposed @ 6e28281` Apache-2.0, `sqlalchemy/sqlalchemy @ ee6b3f9` MIT, `launchbadge/sqlx @ 0e56a91` MIT OR Apache-2.0
