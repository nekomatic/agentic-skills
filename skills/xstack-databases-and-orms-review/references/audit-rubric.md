# Cross-Stack Databases & ORMs Two-Pass Audit Rubric

## Severity Rules

- **`BLOCK`**: Injection vulnerabilities, destructive prod migrations, silent data loss in volatile caches, or broken tenant ACL vector filtering.
- **`CONCERNS`**: Lost-update concurrency races, `MissingGreenlet` crashes, socket exhaustion, ClickHouse part storms, deep `OFFSET`, or license gaps.
- **`INFO`**: Clean `NoTracking`, compile-time SQL (`sqlx`/`DapperAOT`/`jOOQ`), `BookmarkManager`, atomic Outbox.

## Rule Catalog

### -- Query Injection & Unbounded Scans (`BLOCK`)
- **Look for**: String-interpolated SQL/Cypher/ClickHouse settings, MongoDB `$where` JS execution, or missing row limits / query timeouts.
- **Fix**: Bind typed parameters (`PreparedStatement`, `$param`, `parameters` dict) separated from transport settings; cap `limit` and `timeout`.

### -- Prod Startup Auto-Migrate (`BLOCK`)
- **Look for**: Application startup calling `Migrate` / `alembic upgrade` across multi-replica services without locking.
- **Fix**: Run Expand-Contract migrations as a dedicated, advisory-locked deploy job (`PreSync` / `sqlx::migrate!`).

### -- Volatile Cache as System of Record (`BLOCK`)
- **Look for**: Authoritative queues, balances, or unpersisted state stored in an `allkeys-lru`/`allkeys-lfu` `Valkey` instance.
- **Fix**: Separate pure caches (`allkeys-lfu`) from durable/rate-limit stores (`noeviction`).

### -- Unindexed Post-Filtered Vector Search (`BLOCK`)
- **Look for**: Running unfiltered HNSW k-NN queries and filtering tenant/ACL permissions in application memory afterward.
- **Fix**: Create payload indexes and push tenant/ACL filters directly into `query_points`.

### -- Missing Optimistic Concurrency or Async Lazy Loads (`CONCERNS`)
- **Look for**: `Marten` documents omitting opt-in `mt_version` concurrency checks, or SQLAlchemy `AsyncSession` allowing implicit sync lazy loads (`MissingGreenlet`).
- **Fix**: Enable explicit version/concurrency checks; use `selectinload`/`joinedload` + `raiseload` guards.

### -- Single-Row Columnar Inserts or Per-Request Clients (`CONCERNS`)
- **Look for**: 1-row HTTP `INSERT` loops into ClickHouse, or `new MongoClient` / `GraphDatabase.driver` inside request handlers.
- **Fix**: Use `DuckDB` `Appender` / compressed Arrow/Parquet micro-batches; register database clients as DI singletons.

### -- Deep `OFFSET` Pagination & Cache Stampedes (`CONCERNS`)
- **Look for**: `OFFSET 100000` queries or hot cache keys with identical fixed TTLs and no singleflight coalescing.
- **Fix**: Switch to keyset `.seek(...)` pagination; add TTL jitter, singleflight, and short negative caching.

### -- Unreviewed Dual/Non-OSI Server Licenses (`CONCERNS`)
- **Look for**: Bundling or SaaS-hosting `MongoDB` (`SSPL`), `Neo4j CE` (`GPL-3.0`), or commercial `jOOQ` features under an assumed permissive driver license.
- **Fix**: Clear with legal/procurement or select OSI-permissive engines (`PostgreSQL`, `DuckDB`, `ClickHouse`, `Qdrant`, `Valkey`).

## Pass 2 False-Positive Filters

- `allkeys-lfu` strictly caching reconstructible read-through data is **CLEAN**.
- One-off local dev seed migration behind `if (env.IsDevelopment)` is **INFO**.
- Scalar/binary vector quantization backed by recall benchmark + rescoring is **CLEAN**.
