# 01. Relational ORMs, Change Tracking, N+1 & Concurrency

## Contents

- [1. Read-Only Defaults & Compile-Time SQL](#1-read-only-defaults--compile-time-sql)
- [2. N+1 Prevention & Async Lazy-Load Traps](#2-n1-prevention--async-lazy-load-traps)
- [3. Async UoW & Optimistic Concurrency Traps](#3-async-uow--optimistic-concurrency-traps)
- [4. Checklist](#4-checklist)

## 1. Read-Only Defaults & Compile-Time SQL

| Stack | Read-Only / Zero-Tracking Default | Compile-Time SQL Verification |
| --- | --- | --- |
| `.NET <= 10` | `EF Core` `NoTracking` + `Select` DTOs; `DapperAOT` | `[DapperAot]` source-gen interceptors |
| JVM | `jOOQ` `DSLContext` projections; `Exposed` Core | `jOOQ` generated schema / `Exposed` `Table` |
| Python | `SQLAlchemy` Core statements / explicit `AsyncSession` | Static `Mapped[T]` types (`mypy`/`pyright`) |
| Rust | `SQLx` `FromRow` (zero change tracking) | `sqlx::query!` + offline `.sqlx/` cache |

Snapshotting entities on read-only endpoints wastes CPU and doubles memory
allocations. Project DTOs explicitly so only required columns cross the wire.
Use `NoTrackingWithIdentityResolution` only when graph deduplication is needed.

## 2. N+1 Prevention & Async Lazy-Load Traps

- **`SQLAlchemy 2.x Async`**: accessing an unloaded relationship triggers sync
  I/O and fails with `MissingGreenlet`. Always declare `selectinload` (batched
  `IN` for collections) or `joinedload` (scalar FKs) and set **`raiseload("*")`**
  so missing eager loads fail loudly in tests.
- **`EF Core` (`.NET 8/9/10`)**: use `Include`/`ThenInclude` paired with
  `AsSplitQuery` on multi-collection joins to prevent Cartesian blow-up.
- **`jOOQ` / `SQLx`**: write explicit `JOIN`s or `IN (unnest($1))` batch loads.

## 3. Async UoW & Optimistic Concurrency Traps

- Use async-only transaction scopes (`BeginTransactionAsync(ct)`, `await using`
  / `IAsyncDisposable`, async context managers) so pooled connections return
  deterministically and cancellation reaches the driver (`Marten` 10 removed
  sync `BeginTransaction`).
- **`Marten` `mt_version` trap**: every document table has an `mt_version`
  column, yet `Upsert` emits the `mt_expected_version` SQL guard **only** when
  `UseOptimisticConcurrency = true` is explicitly set. Always verify in tests
  that a stale expected version rejects cleanly (`rows_affected == 1` vs `0`).

## 4. Checklist

- `[+]` `NoTracking` / DTO projections default on read paths.
- `[+]` `selectinload`/`joinedload` + `raiseload("*")` (or `AsSplitQuery`).
- `[+]` Verified `WHERE version = @expected` guard rejecting stale updates.
