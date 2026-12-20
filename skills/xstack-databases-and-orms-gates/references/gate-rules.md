# Cross-Stack Databases & ORMs Gate Rules

Provenance:

and `non-relational-databases.md`.

| Rule ID | Severity | Condition Detected | Why It Matters | Remediation |
| --- | --- | --- | --- | --- |
| `XDB001` | `ERROR` | Interpolated SQL/Cypher query strings or MongoDB `$where` JS execution | Enables SQL/Cypher/JS injection and defeats plan caching | Use bound parameters exclusively and disable `$where` ( Anti-Pattern, Anti-Pattern) |
| `XDB002` | `ERROR` | Post-.NET 10 preview TFM (major >= 11) in `.csproj`/`.fsproj`/`.props` | Violates repository `.NET 8/9/10` cap | Target `net8.0;net9.0;net10.0` only |
| `XDB003` | `ERROR` | `Marten` store configuration referencing `mt_version` / `DocumentStore` without `UseOptimisticConcurrency = true` | Version column exists without emitting `WHERE version = @expected`, allowing silent lost updates | Enable `UseOptimisticConcurrency = true` and assert `rows_affected == 1` ( Best Practice, Anti-Pattern) |
| `XDB004` | `ERROR` | Deep or variable `OFFSET` pagination in SQL/ORM queries without keyset `.seek(` / cursor predicate | `O(N)` B-tree scans plus skipped/duplicated rows under concurrent writes | Replace with composite-indexed keyset pagination ( Best Practice, Anti-Pattern) |
| `XDB005` | `ERROR` | `Qdrant` `query_points(` missing `query_filter=` in tenant context, or `Valkey` `allkeys-lru` mixed with queue/durable hint | Post-filtering collapses RAG recall/leaks chunks; eviction silently drops authoritative data | Push indexed filters into `query_points`; isolate `noeviction` durable stores ( Best Practice, Best Practice, Anti-Pattern) |
| `XDB006` | `WARN` | SQLAlchemy `AsyncSession` missing `selectinload`/`joinedload`/`raiseload`, or EF Core read `ToListAsync` missing `AsNoTracking` | Causes `MissingGreenlet` crashes, N+1 queries, or wasted change-tracking memory | Eager-load with `raiseload("*")`; default read endpoints to `NoTracking` ( Best Practice, Best Practice, Anti-Pattern) |
| `XDB007` | `WARN` | `sqlx::PoolOptions` missing `max_connections`/`acquire_timeout`/`max_lifetime`, or per-request `new MongoClient(` / `GraphDatabase.driver(` | Triggers connection storms or OS socket exhaustion under load | Bound pools with slow-acquire telemetry; register drivers as singletons ( Best Practice, Best Practice, Anti-Pattern) |
| `XDB008` | `WARN` | Startup `Database.Migrate`, unlocked `migrate!`, single-row `ClickHouse` insert loop, or `jOOQ` targeting Oracle/SQLServer/DB2 without Pro note | Races rolling deploys, causes "too many parts" failures, or violates dual-license terms | Use locked pre-deploy Expand-Contract, batch columnar writes, and verify `jOOQ Pro` license ( Best Practice, Trade-Off, Best Practice) |

## Configuration Options

`assets/xstack-databases-and-orms-gate-config.json` supports:

- `disabledRules`: Array of rule IDs (keep empty by default).

## Notes

- Scanner is strictly static and read-only; comment-only lines are skipped for line-level checks.
- All file paths in JSON output use forward slashes relative to `<target_dir>`.
