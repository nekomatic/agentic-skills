---
name: xstack-databases-orms
description: >-
  Design, implement, optimize, and migrate cross-stack relational ORMs, SQL
  layers, and polyglot non-relational databases across .NET 8-10, JVM
  (Java/Kotlin), Python 3.11+, and Rust. USE FOR: EF Core NoTracking DTOs,
  Marten UseOptimisticConcurrency and mt_version guards, DapperAOT, jOOQ seek
  keyset pagination and dual licensing, JetBrains Exposed DatabaseConfig,
  SQLAlchemy 2.x AsyncSession selectinload raiseload and MissingGreenlet, SQLx
  compile-time queries and locked migrations, DuckDB Appender and Arrow,
  ClickHouse compressed batches and HTTP parameter isolation, Qdrant prefer_grpc
  HNSW quantization and indexed tenant filter pushdown, Neo4j BookmarkManager,
  singleton MongoClient, and Valkey eviction and stampede defense. DO NOT USE
  FOR: Web APIs, message brokers, or DI containers, standalone read-only DB
  audits, static gate scripts, or post-.NET 10 previews.
license: MIT
compatibility: ".NET 8-10 (EF Core, Marten, DapperAOT, MongoDB.Driver), JVM (jOOQ, Exposed), Python 3.11+ (SQLAlchemy 2.x, clickhouse-connect, qdrant-client, neo4j), Rust (SQLx), C++ (DuckDB), Valkey"
metadata:
  style: tech
  domain: xstack-databases-orms
  target-dotnet: net8.0-net10.0
---

# Cross-Stack Databases, ORMs & Polyglot Persistence

This collective skill consolidates relational ORM, compile-time SQL, schema
migration, connection-pooling, columnar OLAP, vector k-NN, graph, document,
caching, and server-licensing guidance across **`.NET 8--10`**, **JVM**,
**Python `3.11+`**, and **Rust**.

## Version, Security & Licensing Boundary

- **Strict `.NET <= 10` cap**: Target `net8.0`, `net9.0`, and `net10.0`
  exclusively. Reject post-`.NET 10` preview TFMs and APIs.
- **Zero string-concatenated queries**: Parameterize 100% of SQL, Cypher
  (`$param`), and MongoDB filters. Ban MongoDB `$where` server-side JavaScript.
  Isolate `ClickHouse` HTTP transport settings from user query parameters.
- **Driver license != server license**: Permissive client SDKs (`MIT`,
  `Apache-2.0`, `BSD-3-Clause`) do **not** alter server or dual-license terms.
  `MongoDB` server is **SSPL** (non-OSI), `Neo4j CE` is **GPL-3.0** (EE
  commercial), and `jOOQ` requires **Commercial Pro** for Oracle/SQL Server/DB2.

Read [00_architecture_and_licensing.md](references/00_architecture_and_licensing.md)
for the Socratic intake questions, 6-model polyglot matrix, `PACELC` alignment,
and compliance gates before selecting a store or ORM.

## How to Use This Skill

1. Match each workload to its dominant access pattern (OLTP ACID, document,
   graph, columnar/OLAP, ephemeral KV, or filtered k-NN) and confirm server
   license terms.
2. Open the **single most specific** reference file from the **Capability
   Index** below. Do not bulk-read every reference at once.
3. For minimal SQL and Python wiring shapes, inspect
   [examples/README.md](examples/README.md).
4. Before signing off any schema, query, pool, or driver change, walk the
   **Pre-Flight Checklist** at the end of this file.

## Mental Model (6 Invariants You Must Hold)

1. **Read endpoints never pay change-tracking cost.** Default to `NoTracking`,
   `SQLAlchemy Core`, `jOOQ` projections, or `sqlx::FromRow` DTOs.
2. **Version columns do not guard themselves.** `Marten` tables include
   `mt_version`, yet `Upsert` emits the `WHERE` guard *only* when
   `UseOptimisticConcurrency = true`. Always assert `rows_affected == 1`.
3. **Async ORMs must forbid implicit lazy loads.** In `SQLAlchemy 2.x Async`,
   unloaded relationships raise `MissingGreenlet`; pair `selectinload`/
   `joinedload` with `raiseload("*")` so missing eager loads fail in tests.
4. **Keyset cursors beat deep `OFFSET`.** Composite-indexed
   `WHERE (created_at, id) < ($1, $2)` (`.seek(...)`) avoids `O(N)` scans and
   concurrent write skew.
5. **Expand-Contract runs once before traffic.** Execute advisory-locked,
   checksummed migrations as a pre-deploy job -- never blind multi-replica
   startup auto-migrate.
6. **Batch columnar writes; push vector filters into HNSW.** Single-row
   `ClickHouse` HTTP `INSERT`s trigger "too many parts" failures, and
   unindexed post-filtered k-NN drops recall and leaks tenant chunks.

## Capability Index

- [00_architecture_and_licensing.md](references/00_architecture_and_licensing.md):
  Socratic intake (6 questions), relational/NoSQL decision matrix, `PACELC`
  consistency mapping, and driver-vs-server licensing matrix (`SSPL`,
  `GPL-3.0`, `jOOQ Pro`).
- [01_relational_orms_tracking_and_concurrency.md](references/01_relational_orms_tracking_and_concurrency.md):
  `NoTracking` DTO defaults, compile-time SQL (`sqlx::query!`, `jOOQ`,
  `DapperAOT`), `selectinload`/`joinedload`/`AsSplitQuery` + `raiseload("*")`,
  async-only transactions, and the `Marten` `mt_version` concurrency trap.
- [02_pagination_pools_batching_and_migrations.md](references/02_pagination_pools_batching_and_migrations.md):
  Composite keyset `.seek(...)` pagination, bounded async pools
  (`max_connections`, `acquire_timeout`, `max_lifetime`, slow-acquire logs),
  transient-only retries, identity-map cache caps, chunked `COPY`/Outbox writes,
  and advisory-locked Expand-Contract migrations.
- [03_columnar_olap_duckdb_clickhouse.md](references/03_columnar_olap_duckdb_clickhouse.md):
  `DuckDB` `Appender` (`flush_count`, `flush_memory_threshold`), zero-copy
  Parquet/Arrow reads, `ClickHouse` compressed micro-batches, and HTTP
  transport-vs-query parameter isolation.
- [04_vector_graph_document_and_valkey.md](references/04_vector_graph_document_and_valkey.md):
  `Qdrant` `prefer_grpc=True`, scalar/binary quantization with rescoring,
  indexed tenant/ACL filter pushdown, `Neo4j` managed retries +
  `BookmarkManager`, singleton `MongoClient` + scoped `IClientSessionHandle`,
  and `Valkey` eviction separation + stampede defense.
- [05_pipeline_and_style_rules.md](references/05_pipeline_and_style_rules.md):
  Gated 6-phase delivery pipeline, HITL stop-gates, retry caps, RFC 2119
  normative style rules, and positive replacement table.

## Bundled Templates & Worked Examples

- Architecture record template: [assets/adr-template.md](assets/adr-template.md).
- Worked skeletons: [examples/README.md](examples/README.md)
  - `examples/keyset_and_concurrency/keyset_and_occ.sql`: Composite keyset
    cursor query, optimistic `WHERE version = $3` update, and atomic outbox
    insert inside a single local ACID transaction.
  - `examples/vector_and_olap/qdrant_and_clickhouse.py`: `Qdrant` gRPC
    pre-filtered tenant search plus `ClickHouse` separated parameter binding.

## Common Task Workflows

1. **Selecting a store or ORM**: Answer Questions 1--6 in `00`, check server
   licensing, and sign off `assets/adr-template.md` before writing schemas.
2. **Hardening an existing async ORM service**: Default reads to `NoTracking`,
   add `raiseload("*")`, convert deep `OFFSET` to `.seek(...)`, verify version
   guards in concurrent tests, and bound connection pools.
3. **Adding OLAP, RAG vector, or cache layers**: Follow `03` for batch Arrow
   ingestion and `04` for `Qdrant` filter pushdown and `Valkey` stampede
   protection (jittered TTL, singleflight, short negative caching).

## Pre-Flight Checklist Before Declaring Work Done

- [ ] Target `.NET` TFMs stay strictly within `net8.0`, `net9.0`, `net10.0`.
- [ ] Server/dual licenses reviewed (`MongoDB` SSPL, `Neo4j CE` GPL-3.0,
  `jOOQ` Pro) separately from permissive client drivers.
- [ ] 100% of SQL/Cypher/Mongo values parameterized; zero `$where` JS;
  `ClickHouse` HTTP transport settings isolated from user query parameters.
- [ ] Read paths default to `NoTracking` + DTO projections; async ORM models
  enforce eager loading + `raiseload("*")`.
- [ ] Optimistic concurrency actively emits `WHERE version = @expected` and
  asserts `rows_affected == 1` (`Marten` `UseOptimisticConcurrency = true`).
- [ ] Paginated feeds use composite-indexed keyset `.seek(...)` cursors.
- [ ] Pools set `max_connections < db_max / max_replicas`, `acquire_timeout`,
  `max_lifetime`, slow-acquire logs, query timeouts, and bounded retries.
- [ ] Bulk writes chunk `500--5,000` rows / `COPY` / `Appender` / Arrow;
  Outbox + fencing tokens commit in the same local ACID transaction.
- [ ] Migrations run as a single-shot advisory-locked Expand-Contract pre-deploy
  job (never blind startup auto-migrate).
- [ ] `Qdrant` uses `prefer_grpc=True` + indexed tenant/ACL filter pushdown;
  `MongoClient` is a singleton with scoped sessions; `Neo4j` uses
  `BookmarkManager`.
- [ ] `Valkey` isolates `allkeys-lfu` caches from `noeviction` durable stores
  with TTL jitter, singleflight, and negative caching.

## Conventions Used Across This Skill

- **PACELC**: Latency vs. consistency trade-off classification under partition
  (`PC`/`PA`) and normal operation (`EC`/`EL`).
- **Expand-Contract**: Multi-step non-breaking schema evolution (add nullable
  -> dual-write/backfill -> switch reads -> drop old in a later deploy).
- Examples are minimal non-runnable skeletons showing invariants; adapt types
  and driver imports to your target project.
