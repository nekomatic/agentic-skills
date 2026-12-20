# ADR-NNN: Cross-Stack Database, ORM & Polyglot Persistence Architecture

- **Status**: Proposed (awaiting user sign-off)
- **Target Stacks**: `.NET <= 10` | JVM | Python `3.11+` | Rust
- **Scope**: Relational ORMs | Migrations | Non-Relational Stores | Caching | Licensing

## Context & Decision Drivers

- Dominant access patterns (OLTP / doc / graph / OLAP / KV / k-NN): `<fill>`
- Consistency & `CAP`/`PACELC` requirements: `<fill>`
- Concurrency, peak QPS, & batch write profile: `<fill>`
- Native AOT / zero-copy / memory ceiling constraints: `<fill>`
- Hosting model & server license constraints (`SSPL` / `GPL-3.0` / `jOOQ Pro`): `<fill>`

## Considered Options

1. `<Relational layer: EF Core / Marten / DapperAOT / jOOQ / Exposed / SQLAlchemy 2.x Async / SQLx>`
2. `<Non-relational store(s): MongoDB / Neo4j / DuckDB / ClickHouse / Valkey / Qdrant>`
3. `<Migration strategy: pre-deploy Expand-Contract job vs. advisory-locked sqlx::migrate!>`

## Decision & Trade-Offs

- **Chosen Stores & Data-Access Stack**: `<options>`
- **Why Not Alternatives**: `<1-2 concise sentences>`
- **Accepted Downsides**: `<trade-off>`

## Requirements (EARS + RFC 2119)

- **REQ-01 (Ubiquitous)**: All SQL, Cypher, and vector queries MUST bind user values via parameterized statements; HTTP/transport settings MUST remain isolated from query parameters.
- **REQ-02 (Ubiquitous)**: Read endpoints on tracking ORMs MUST default to `NoTracking` + DTO projections; async ORM models MUST enforce explicit eager loading plus `raiseload("*")` and keyset `.seek(...)` pagination.
- **REQ-03 (Ubiquitous)**: Connection pools MUST define bounded `max_connections`, `acquire_timeout`, `max_lifetime`, and slow-acquire logging; `MongoClient` MUST be singleton with scoped `IClientSessionHandle`.
- **REQ-04 (When)**: WHEN schema migrations run, they MUST execute as a single-shot advisory-locked/pre-deploy Expand-Contract job with checksums; bulk writes MUST batch (`500--5,000` rows / `Appender` / Arrow) and write Outbox + fencing tokens inside the local ACID transaction.
- **REQ-05 (Where)**: WHERE `Valkey` or `Qdrant` is used, caches MUST declare `allkeys-lfu` vs `noeviction` plus stampede protection, and vector search MUST use `prefer_grpc=True` with indexed pre-filtered tenant/ACL predicates.

## Sign-Off Gate

- [ ] User confirmed store fit (`CAP`/`PACELC`), ORM/SQL strategy, and pool/migration safeguards.
- [ ] User confirmed non-relational batching, eviction, vector filtering, and server license clearance.
- [ ] Ready to hand off to implementation.
