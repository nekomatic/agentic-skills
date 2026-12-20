# 02. Keyset Pagination, Pooling, Batching & Migrations

## Contents

- [1. Keyset Pagination vs. Deep `OFFSET`](#1-keyset-pagination-vs-deep-offset)
- [2. Bounded Async Pools, Retries & Cache Caps](#2-bounded-async-pools-retries--cache-caps)
- [3. Chunked Batch Writes & Atomic Outbox](#3-chunked-batch-writes--atomic-outbox)
- [4. Advisory-Locked Expand-Contract Migrations](#4-advisory-locked-expand-contract-migrations)
- [5. Checklist](#5-checklist)

## 1. Keyset Pagination vs. Deep `OFFSET`

`OFFSET 100000 LIMIT 50` scans and discards 100,000 rows (`O(N)`) and skips or
duplicates entries under concurrent writes. Use composite-indexed keyset/cursor
pagination (`WHERE (created_at, id) < ($1, $2) ORDER BY created_at DESC, id
DESC LIMIT $3`). In `jOOQ`, use first-class `.seek(t1, t2)`. Reserve `OFFSET`
strictly for small bounded admin tables.

## 2. Bounded Async Pools, Retries & Cache Caps

Configure explicit limits on every pool (`Npgsql`, `HikariCP`, `asyncpg`,
`sqlx::PoolOptions`):

- `min_connections` and `max_connections` strictly below
  `db_max_connections / max_replicas`.
- `acquire_timeout`, `idle_timeout`, and `max_lifetime` (DNS/failover
  rotation).
- Fair queuing and `acquire_slow_threshold` telemetry logging.
- Explicit statement/query timeouts.
- Bounded retries for **transient/deadlock errors only** (`Exposed`
  `defaultMaxAttempts = 3`).
- Hard per-transaction identity-map caps (`Exposed`
  `maxEntitiesToStoreInCachePerEntity`) so batch jobs never OOM.

## 3. Chunked Batch Writes & Atomic Outbox

Replace row-by-row insert loops with chunked batches (`500--5,000` rows per
tx): `jOOQ` `batchStore`, `Npgsql` binary `COPY`, `SQLAlchemy` bulk ops, or
`SQLx` `UNNEST`/`QueryBuilder`. Write domain mutations **and** Transactional
Outbox rows + fencing tokens inside the **same local ACID transaction**.

## 4. Advisory-Locked Expand-Contract Migrations

Run migrations (`EF Core` bundles, `Flyway`/`Liquibase`, `Alembic`,
`sqlx::migrate!`) as a single-shot pre-deploy CI/CD job guarded by an advisory
lock (`locking = true` default in `sqlx`) and checksums (`_sqlx_migrations` --
never rename casually in production). Follow **Expand-Contract**:

1. **Expand**: add nullable column/new table compatible with old code.
2. **Dual-write & backfill**: populate new shape in chunked batches.
3. **Switch reads**: roll out app code reading the new shape.
4. **Contract**: drop old column in a *later* deploy after rollback window.

Never let N rolling startup replicas race destructive DDL concurrently.

## 5. Checklist

- `[+]` Composite-indexed keyset `.seek(...)` pagination.
- `[+]` Bounded pools, query timeouts, transient-only retries, cache caps.
- `[+]` Chunked batching + atomic Outbox + locked Expand-Contract deploy job.
