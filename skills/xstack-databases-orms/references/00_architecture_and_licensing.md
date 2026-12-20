# 00. Architecture Intake, Polyglot Matrix & Licensing

## Contents

- [1. Socratic Intake Questions](#1-socratic-intake-questions)
- [2. Polyglot Persistence Selection & Decision Matrix](#2-polyglot-persistence-selection--decision-matrix)
- [3. Permissive Driver vs. Restrictive Server Licenses](#3-permissive-driver-vs-restrictive-server-licenses)
- [4. Anti-Patterns to Reject Explicitly in ADR](#4-anti-patterns-to-reject-explicitly-in-adr)

## 1. Socratic Intake Questions

Do **not** scaffold `DbContext`/ORM models, SQL migrations, vector collections,
or cache topologies until these questions are answered in `assets/adr-template.md`:

1. **Dominant Access Pattern & `PACELC` Fit**: Normalized ACID joins
   (`PostgreSQL`/SQL Server), aggregate-root documents (`MongoDB`/`Marten`),
   variable-depth traversals (`Neo4j`), vectorized scans (`DuckDB`/
   `ClickHouse`), ephemeral KV (`Valkey`), or filtered k-NN (`Qdrant`)?
2. **Relational Data-Access Strategy**: Where should compile-time SQL
   (`sqlx::query!`, `jOOQ`, `DapperAOT`) replace runtime ORMs (`EF Core`,
   `SQLAlchemy 2.x Async`, `Exposed`)? Are `NoTracking` reads and
   `raiseload("*")` committed?
3. **Concurrency, Pagination & Pool Bounds**: Optimistic concurrency enabled
   explicitly (`Marten` `UseOptimisticConcurrency = true`)? Keyset `.seek(...)`
   replacing deep `OFFSET`? Pools bounded with slow-acquire telemetry?
4. **Migrations, Batch Writes & Outbox Atomicity**: Single-shot advisory-locked
   Expand-Contract pre-deploy job? Bulk writes chunked (`500--5,000` rows /
   `COPY` / `Appender` / Arrow) with atomic Outbox in the same ACID tx?
5. **Non-Relational Performance & Safety**: `ClickHouse` HTTP settings split
   from query params? `Qdrant` `prefer_grpc=True` + indexed pre-filtered ACLs?
   `Valkey` `allkeys-lfu` vs `noeviction` + stampede guards? `Neo4j`
   `BookmarkManager` and singleton `MongoClient`?
6. **Server & Dual-License Governance**: Does deployment bundle or host
   `MongoDB` (**SSPL**), `Neo4j CE` (**GPL-3.0**) / EE (commercial), or
   `jOOQ` Pro (Oracle/SQL Server/DB2)?

## 2. Polyglot Persistence Selection & Decision Matrix

| Option | Apply When | Do NOT Apply When | Key Risk | Trade-Off / `PACELC` |
| --- | --- | --- | --- | --- |
| **`EF Core` / `Marten` (`.NET <= 10`)** | Rich domain aggregates, unit-of-work, PG doc/event sourcing | Trimming-sensitive Native AOT hot paths | `Marten` `mt_version` trap; `TrackAll` bloat | `PC/EC`; default reads to `NoTracking` |
| **`DapperAOT` / `jOOQ` / `SQLx`** | Compile-time verified SQL, predictable plans, zero reflection | Needing automatic graph change tracking | `jOOQ` dual license for commercial DBs | Maximum safety & control; explicit SQL |
| **`SQLAlchemy 2.x Async` / `Exposed`** | Python async or Kotlin JDBC typed SQL + ORM | Unbounded async lazy loading | `MissingGreenlet` unless `raiseload("*")` | Broad ecosystem; enforce eager loads |
| **Document (`MongoDB`)** | Aggregate-root reads/writes, evolving shapes | Multi-row normalized joins | **SSPL** license; per-request client | Tunable `majority`; singleton client |
| **Graph (`Neo4j`)** | Variable-depth traversals, fraud/dependency graphs | Bulk tabular analytics or simple CRUD | **GPL-3.0** CE server; skipped retries | Causal (`BookmarkManager`) |
| **Columnar (`DuckDB` / `ClickHouse`)** | Embedded Parquet/Arrow or billion-row OLAP | Single-row OLTP updates/deletes | Row-wise `INSERT` part storms | `PA/EL`; vectorized batch speed |
| **KV / Cache (`Valkey`)** | Sub-ms ephemeral cache, rate limits, sessions | Authoritative system-of-record under LRU | Synchronized TTL stampedes | `PA/EL`; jitter + singleflight |
| **Vector (`Qdrant`)** | Filtered hybrid k-NN / RAG retrieval | Exact relational invariants | Post-filtering collapses recall/ACLs | Tunable quorum; gRPC + pushdown |

## 3. Permissive Driver vs. Restrictive Server Licenses

| Technology | Driver License | Server License | Governance Gate |
| --- | --- | --- | --- |
| `DuckDB`, `ClickHouse`, `Qdrant`, `Valkey` | `MIT` / `Apache-2.0` / `BSD-3-Clause` | Same (OSI permissive) | Standard attribution |
| `MongoDB` (`mongo-csharp-driver`) | `Apache-2.0` | **`SSPL` (non-OSI)** | Legal review before bundling / SaaS hosting |
| `Neo4j` (`neo4j-python-driver`) | `Apache-2.0` | **`GPL-3.0` CE / Commercial EE** | Legal review before embedding / redistribution |
| `jOOQ` | `Apache-2.0` (OSS) | Dual **`Pro`** for Oracle/SQL Server/DB2 | Commercial license required for Pro DBs |

## 4. Anti-Patterns to Reject Explicitly in ADR

- `[-]` Relying on `Marten` `mt_version` without `UseOptimisticConcurrency = true`.
- `[-]` Async lazy loading (`SQLAlchemy` `MissingGreenlet`).
- `[-]` SQL/Cypher/Mongo `$where` string interpolation or blind startup migrate.
- `[-]` Single-row `ClickHouse` inserts or per-request `MongoClient`.
- `[-]` Authoritative records in `allkeys-lru` or post-filtered tenant k-NN.
- `[-]` Treating permissive driver licenses as clearance for `SSPL`/`GPL-3.0`/
  `jOOQ Pro`.
