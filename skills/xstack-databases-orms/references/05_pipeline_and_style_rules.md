# 05. Gated Delivery Pipeline & RFC 2119 Style Rules

## Contents

- [1. 6-Phase Delivery Pipeline](#1-6-phase-delivery-pipeline)
- [2. HITL Stop-Gates & Retry Caps](#2-hitl-stop-gates--retry-caps)
- [3. Normative Style Rules (RFC 2119)](#3-normative-style-rules-rfc-2119)
- [4. Positive Replacement Table](#4-positive-replacement-table)

## 1. 6-Phase Delivery Pipeline

`1. Frame -> 2. Licensing & Store-Model Gate -> 3. Query/Pool/Batch Build -> 4. Concurrency, Injection & Migration Audit -> 5. Hygiene + Tests/Benchmarks -> 6. Expand-Contract Deploy`

- **Phase 1 (Frame)**: Map workloads across the 6-model polyglot matrix and
  record `PACELC` requirements. Confirm `.NET` targets are `net8.0`--`net10.0`.
- **Phase 2 (Gate)**: Clear **GATE-1** on `MongoDB` (`SSPL`), `Neo4j CE`
  (`GPL-3.0`), and `jOOQ` Pro; specify pool bounds and migration strategy.
- **Phase 3 (Build)**: Wire `NoTracking`, async-only tx, compile-time SQL,
  `.seek(...)`, `selectinload`+`raiseload("*")`, bounded pools, chunked
  batches/Arrow, `Qdrant` gRPC pushdown, `BookmarkManager`, singleton
  `MongoClient`, and `Valkey` eviction/stampede controls.
- **Phase 4 (Audit)**: Clear **GATE-2** before DDL or concurrency/eviction
  changes. Verify parameterized queries, active `WHERE version = @expected`
  guards, atomic Outbox, isolated `ClickHouse` HTTP params, and locked
  Expand-Contract scripts.
- **Phase 5 (Verify)**: Run lost-update concurrency tests, `raiseload` N+1
  tests, and production-scale Expand-Contract dry-runs.
- **Phase 6 (Deploy)**: Clear **GATE-3**; run single-shot pre-deploy migration
  job, verify pool/slow-acquire alerts, keep previous app version rollback-safe
  against the expanded schema.

## 2. HITL Stop-Gates & Retry Caps

| Gate | Trigger | Required Before Proceeding |
| --- | --- | --- |
| **GATE-1** | New DB engine, `jOOQ` Pro, `MongoDB` SSPL, `Neo4j CE` GPL-3.0 | Legal/license clearance + access-pattern fit |
| **GATE-2** | Destructive DDL, concurrency/fencing, eviction, quantization changes | Expand-Contract plan + rollback + snapshot |
| **GATE-3** | Production migrations, large backfills, final Contract `DROP` | Dry-run timing/lock report + dual-read proof |

- **Fix-Cycle Cap**: Max **3** fix cycles in Phase 4 and max **3** in Phase 5.
  Never interpolate SQL/Cypher, skip `raiseload`, disable migration checksums,
  or `DROP COLUMN` in the same deploy as a code rename.

## 3. Normative Style Rules (RFC 2119)

1. Read-only relational queries **MUST** disable change tracking by default.
2. Transactions **MUST** use async APIs wrapped in `await using` / async
   context managers.
3. Teams **SHOULD** prefer compile-time SQL (`sqlx`, `jOOQ`, `DapperAOT`) and
   **MUST NOT** interpolate user strings into SQL, Cypher, or `$where`.
4. Paginated feeds **MUST** use composite-indexed keyset `.seek(...)` cursors.
5. Async ORM models **MUST** enable explicit eager loads + `raiseload("*")`.
6. Pools **MUST** bound `max_connections`, `acquire_timeout`, `idle_timeout`,
   `max_lifetime`, and slow-acquire logs.
7. Migrations **MUST** run as a single-shot advisory-locked Expand-Contract job.
8. Bulk writes **SHOULD** chunk `500--5,000` rows / `COPY` / `Appender` / Arrow
   with Outbox + fencing inside the same ACID transaction.
9. Optimistic concurrency **MUST** be enabled explicitly (`UseOptimisticConcurrency = true`).
10. `Qdrant` **SHOULD** use `prefer_grpc=True` and indexed filter pushdown;
    `Neo4j` **SHOULD** use managed retries + `BookmarkManager`.
11. `MongoClient` **MUST** be a singleton with scoped sessions; `Valkey`
    **MUST** isolate `allkeys-lfu` from `noeviction` with stampede guards.
12. `ClickHouse` HTTP transport settings **MUST** stay isolated from query params.

## 4. Positive Replacement Table

| Do (Hardened Pattern) | Never (Risky / Slow Form) |
| --- | --- |
| `NoTracking` + DTO projection | `TrackAll` on read-only endpoints |
| `BeginTransactionAsync` + `await using` | Sync tx / unclosed pooled sessions |
| `sqlx::query!` / `jOOQ` / `DapperAOT` | Interpolated SQL / Cypher / `$where` |
| Keyset `.seek(...)` cursor pagination | Deep `OFFSET 100000 LIMIT 50` |
| `selectinload` + `raiseload("*")` | Implicit async lazy-load (`MissingGreenlet`) |
| Advisory-locked Expand-Contract CI job | Blind prod startup auto-migration |
| `Marten` `UseOptimisticConcurrency = true` | Assuming `mt_version` checks automatically |
| Chunked `Appender` / `COPY` / micro-batch | Single-row OLTP writes into `ClickHouse` |
| `Qdrant` `prefer_grpc=True` + filter pushdown | Unindexed post-filtered k-NN search |
| Singleton `MongoClient` + scoped session | Per-request `MongoClient` allocation |
| `Valkey` `noeviction` for durable state | Authoritative data inside `allkeys-lru` |
