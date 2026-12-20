---
name: xstack-databases-and-orms-review
description: >-
  Read-only Pass 2 critic auditing cross-stack relational ORMs, SQL migrations, and
  non-relational databases (EF Core, Marten, SQLAlchemy, sqlx, jOOQ, DuckDB,
  ClickHouse, Qdrant, Neo4j, MongoDB, Valkey). USE FOR: Two-pass reviews of Marten
  mt_version opt-in concurrency, SQLAlchemy AsyncSession MissingGreenlet lazy loads,
  SQL/Cypher/$where injection, deep OFFSET pagination, startup auto-migrate in prod,
  single-row ClickHouse inserts, per-request MongoClient creation, volatile Valkey
  cache as system of record, unindexed post-filtered k-NN, and jOOQ/SSPL/GPL server
  license traps. DO NOT USE FOR: web APIs, messaging, or DI containers, .NET-only EF
  Core reviews, or creating database layers (use the cross-stack database reference).
license: MIT
allowed-tools: Read Grep Glob
compatibility: "Cross-stack (.NET <= 10, JVM, Python, Rust, SQL/NoSQL); read-only Pass 2 audit (no execution)"
metadata:
  style: review
  domain: databases-web-messaging-and-di
  scope: cross-stack
  read-only: "true"
---

# Cross-Stack Databases & ORMs Two-Pass Critic

Distilled from cross-source engineering best practices and official documentation.

## Core Safety & Read-Only Rules

1. **MUST NOT modify repository files** unless explicitly asked to apply a specific diff.
2. **No execution**: Use `Read`, `Grep`, and `Glob` only. Never run DB migrations, SQL, or inspected drivers.
3. **Strict `.NET <= 10` cap**: Flag any post-.NET 10 target moniker.
4. **Full rubric**: Load [references/audit-rubric.md](references/audit-rubric.md) before finalizing Pass 1 and Pass 2.

## Two-Pass Review Protocol

### Pass 1 -- Defect Scan
- Inspect ORM tracking/concurrency/lazy-load settings, SQL/Cypher/BSON query construction, migration hooks, pagination, connection pools, columnar write batching, vector filter pushdown, cache eviction policies, and driver vs server licenses.
- Record hits matching -- in [references/audit-rubric.md](references/audit-rubric.md) with severity (`BLOCK` / `CONCERNS` / `INFO`), exact `file:line`, and evidence.

### Pass 2 -- Verification & Minimal Diff Proposal
- Check compensating controls: `NoTracking` read defaults, `selectinload`/`raiseload`, keyset `.seek(...)`, `sqlx::migrate!` with advisory locks, `PreparedStatement`/`$param`, `Appender`/Arrow batching, singleton `MongoClient`, `prefer_grpc=True`, and `noeviction` vs `allkeys-lfu` instance separation.
- Emit verdict (`BLOCK` / `CONCERNS` / `CLEAN`) and minimal unified diffs inline without editing disk.

## Output Contract

```markdown
## Databases & ORMs Verdict: BLOCK | CONCERNS | CLEAN
- Scope: <files reviewed>
- Stack: <EF Core | Marten | SQLAlchemy | sqlx | jOOQ | DuckDB | ClickHouse | Qdrant | Neo4j | MongoDB | Valkey>

| # | Severity | Rule | Location | Evidence | Verified Fix |
| --- | --- | --- | --- | --- | --- |
| 1 | BLOCK | Anti-Pattern | `queries.py:44` | String-concatenated Cypher query | Bind values via `$param` in `execute_query()` |

### Minimal Diff Proposals
(concise fenced `diff` blocks for BLOCK / CONCERNS only)

### False Positives Filtered (Pass 2)
- <`allkeys-lfu` strictly on reconstructible read-through cache kept and why>
```

## Top High-Signal Checks

| Rule | Severity | What Triggers It | Replacement (`BP`) |
| --- | --- | --- | --- |
| Anti-Pattern | `BLOCK` | SQL/Cypher/ClickHouse string concat, Mongo `$where`, unbounded scans | Bound parameters, separate HTTP settings, explicit `limit`/`timeout` |
| Anti-Pattern | `BLOCK` | Prod startup auto-migrate or non-idempotent destructive migration | Advisory-locked Expand-Contract migrations in deploy step |
| Anti-Pattern | `BLOCK` | Authoritative data inside `allkeys-lru` `Valkey` cache | Separate `noeviction` durable instance from `allkeys-lfu` cache |
| Anti-Pattern | `BLOCK` | Unindexed post-filtered HNSW vector search leaking/dropping ACL hits | Index payload fields and push tenant/ACL filters into `query_points` |
| Anti-Pattern | `CONCERNS` | `Marten` missing `mt_version` optimistic concurrency or `AsyncSession` lazy load | Opt in optimistic concurrency; use `selectinload`/`raiseload` |
| Anti-Pattern | `CONCERNS` | Single-row ClickHouse `INSERT`s or per-request `MongoClient`/`Driver` | Micro-batch Arrow/Parquet/`Appender`; register DI singletons |
| Anti-Pattern | `CONCERNS` | Deep `OFFSET` pagination or missing TTL jitter/singleflight on hot keys | Keyset `.seek(...)` pagination; jittered TTL + singleflight |
| Anti-Pattern | `CONCERNS` | Unreviewed `jOOQ` Pro, `MongoDB` SSPL, or `Neo4j CE` GPL-3.0 server | Legal review or OSI-permissive engines (`PG`/`DuckDB`/`Qdrant`/`Valkey`) |
