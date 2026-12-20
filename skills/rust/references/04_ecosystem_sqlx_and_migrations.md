# 04. SQLx: Compile-Time Queries, Pools & Locked Migrations

## Contents

- [1. Compile-Time Checked `sqlx::query!` & Offline Mode](#1-compile-time-checked-sqlxquery--offline-mode)
- [2. Bounded `sqlx::Pool` Sizing & Telemetry](#2-bounded-sqlxpool-sizing--telemetry)
- [3. Advisory-Locked `sqlx::migrate!` & Expand-Contract](#3-advisory-locked-sqlxmigrate--expand-contract)
- [4. Anti-Patterns](#4-anti-patterns)
- [5. Checklist](#5-checklist)

## 1. Compile-Time Checked `sqlx::query!` & Offline Mode

- Prefer **`sqlx::query!`** and **`sqlx::query_as!`** so SQL syntax, column
  names, parameter types, and nullability mismatches fail at **compile time**
  instead of runtime production incidents.
- Commit offline **`.sqlx/`** query metadata JSON generated via `cargo sqlx
  prepare` so CI builds remain deterministic and reproducible without requiring
  a live database server.
- Never format or interpolate untrusted user input into SQL strings; bind all
  parameters strictly with positional placeholders (`$1`, `$2`, or `?` per
  driver).
- For truly dynamic filters (optional sort columns or predicates), use
  allow-listed column names plus `sqlx::QueryBuilder` bind calls rather than
  raw string concatenation.

## 2. Bounded `sqlx::Pool` Sizing & Telemetry

Configure every `sqlx::PoolOptions` explicitly rather than relying on library
defaults:

- **`min_connections`**: warm baseline to avoid cold-start latency spikes.
- **`max_connections`**: strictly below `(db_max_connections / max_replicas)`
  minus headroom for migrations, admin shells, and background jobs.
- **`acquire_timeout`**: fail fast (e.g., `2s`--`5s`) rather than hanging HTTP
  workers until upstream gateway timeouts cascade.
- **`idle_timeout`** & **`max_lifetime`**: recycle connections periodically so
  DNS changes, NAT idle drops, and DB failovers rotate cleanly.
- **`acquire_slow_threshold`**: emit warnings before pool exhaustion causes
  outages so contention shows up early in telemetry.

## 3. Advisory-Locked `sqlx::migrate!` & Expand-Contract

- Execute **`sqlx::migrate!`** as a single-shot pre-deploy job (preferred) or
  with advisory locking (`locking = true`) enabled so concurrent replicas cannot
  race on DDL changes.
- Keep checksum verification intact via `_sqlx_migrations`; never edit an
  already-applied migration file in place.
- Pair breaking schema changes with **Expand-Contract** across rolling deploys:
  1. **Expand**: add the new nullable column/table and dual-write if needed.
  2. **Backfill**: migrate existing rows in bounded batches with idempotency.
  3. **Switch**: deploy application code reading/writing the new schema.
  4. **Contract**: remove the legacy column/table in a later release once old
     replicas have drained.

## 4. Anti-Patterns

- `[-]` Interpolating request values into SQL strings instead of binding params.
- `[-]` Unbounded or oversized `max_connections` multiplying past DB capacity
  across replicas.
- `[-]` Dropping or renaming live columns in a single deploy step under rolling
  updates.
- `[-]` Editing committed migration files after they have been applied.

## 5. Checklist

- `[+]` Queries use `sqlx::query!` / `query_as!` with parameterized binds and
  committed `.sqlx/` offline metadata.
- `[+]` `PoolOptions` explicitly sets `min_connections`, `max_connections`,
  `acquire_timeout`, `idle_timeout`, `max_lifetime`, and
  `acquire_slow_threshold`.
- `[+]` Migrations run via locked `sqlx::migrate!` / pre-deploy job with
  immutable migration history and Expand-Contract steps.
