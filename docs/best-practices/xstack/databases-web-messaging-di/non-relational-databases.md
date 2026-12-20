# Non-Relational Databases: Document, Graph, Columnar, KV & Vector

- **Domain**: `databases-web-messaging-and-di` (Subject I, Doc 2/4 -- Stage 4 Skills pending Subject I classification)
- **Target Scope**: Cross-stack polyglot persistence across **Document** (`MongoDB`), **Graph** (`Neo4j`), **Columnar/OLAP** (`DuckDB`, `ClickHouse`), **KV/Cache** (`Valkey`), and **Vector/Hybrid Search** (`Qdrant`)
- **Side**: Server / Data Pipeline / AI Retrieval / Local Embedded Analytics
- **Justification Rubric**: [`../methodology.md`](../../methodology.md)
- **Primary Evidence**: `INV-027/01`: INV-027 Slice 1: Non-Relational Databases (`P01`--`P14`)
- **Upstream Cross-References**: Subject G `INV-024/01` (CAP/PACELC); Subject B [`numeric-formats-and-hardware-precision.md`](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md); Subject C [`python-engineering.md`](../../python/core/python-engineering.md)

---

## 1. Context & When to Apply

No single database engine excels at transactional ACID joins, multi-hop graph traversals, billion-row vectorized aggregations, sub-millisecond ephemeral caches, and filtered approximate nearest-neighbor search simultaneously. Choosing the right store -- and pairing it with driver-specific safety, batching, caching, and licensing boundaries -- prevents both latency collapse and surprise compliance obligations.

**License Distinction Warning**: Permissive client drivers (`Apache-2.0`, `MIT`, `BSD-3-Clause`) do **not** alter server-engine license obligations: `MongoDB` server uses **SSPL** (non-OSI) and `Neo4j` CE uses **GPL-3.0** (EE commercial), whereas `DuckDB` (`MIT`), `ClickHouse` (`Apache-2.0`), `Qdrant` (`Apache-2.0`), and `Valkey` (`BSD-3-Clause`) are fully OSI-permissive. All code snippets below are minimal, **original**, license-clean illustrations.

---

## 2. Decision & Justification Matrix ([+] vs. [ ] vs. [-])

| ID | Status | Pattern / Decision | Evidence (`INV-027/01`) | 5-Pillar Rationale Summary |
|---|---|---|---|---|
| `BP-01` | `[+]` | Polyglot persistence selection by access pattern (6-model matrix) | Sec 2, `P11` | Matches workload shape (joins, aggregates, hops, scans, TTL, k-NN) to engine strengths instead of forcing one DB. |
| `BP-02` | `[+]` | Parameterized queries & separate transport settings (`DuckDB`/`ClickHouse`/`Neo4j`) | `P02`, `P03` | Eliminates SQL/Cypher injection and blocks HTTP parameter smuggling against ClickHouse query settings. |
| `BP-03` | `[+]` | Columnar batch / Arrow zero-copy ingestion with memory-threshold flushing | `P01`, `P04` | Avoids row-wise `INSERT` overhead and "too many parts" failures while capping peak RAM growth. |
| `BP-04` | `[+]` | `Qdrant` gRPC transport, HNSW/quantization & indexed filter pushdown | `P05`, `P10` + Subject B | Cuts search latency and RAM via quantization while pushing tenant/ACL filters into HNSW search. |
| `BP-05` | `[+]` | Managed graph transaction functions & causal `BookmarkManager` (`Neo4j`) | `P06`, `P11` | Adds automatic transient retry (idempotent work fn) and Read-Your-Writes causal consistency across sessions. |
| `BP-06` | `[+]` | Singleton thread-safe `MongoClient` & scoped `IClientSessionHandle` (`.NET <= 10`) | `P07` | Prevents socket/pool exhaustion; restricts causal/transaction sessions to explicit `using` scopes. |
| `BP-07` | `[+]` | `Valkey` explicit eviction policies & bounded active expiration | `P08` | Separates pure caches (`allkeys-lfu`/`lru`) from durable stores (`noeviction`) without event-loop stalls. |
| `BP-08` | `[+]` | Cache stampede prevention (jittered TTL, singleflight, negative caching) | `P09` | Stops synchronized TTL expiry and hot-key misses from hammering upstream OLTP databases. |
| `BP-09` | `[+]` | Explicit consistency & transaction scope per data model (`PACELC` alignment) | `P11` + Subject G | Applies bookmarks, `majority` write concern, or relational ACID deliberately where invariants require it. |
| `CP-01` | `[ ]` | Permissive driver vs `SSPL`/`GPL-3.0` server license governance | `P12` | Legal review required before bundling/hosting `MongoDB` (`SSPL`) or `Neo4j CE` (`GPL-3.0`) servers. |
| `CP-02` | `[ ]` | Scalar/binary vector quantization & tenant sharding trade-offs | `P05`, `P10` + Subject B | Cuts RAM 4x--32x; pair with oversampling/rescoring when selective filters or strict recall demand it. |
| `AP-01` | `[-]` | Query injection (`$where`, string concat) & unbounded scans | `P13` | Enables code/query injection and CPU/memory DoS on multi-tenant databases. |
| `AP-02` | `[-]` | Single-row OLTP writes into columnar & per-request client instantiation | `P14` | Triggers ClickHouse "too many parts" failures and exhausts OS sockets/pools under load. |
| `AP-03` | `[-]` | Authoritative data in `allkeys-lru` cache & unindexed post-filtered k-NN | `P10`, `P14` | Silently drops durable data on eviction and collapses RAG recall on selective ACL filters. |

---

## 3. Recommended Best Practices ([+]) & Conditional Patterns ([ ])

### `BP-01`: Polyglot Persistence Selection by Access Pattern `[+]`
- **Evidence**: `INV-027/01` Sec 2, `P11`; Subject G `INV-024/01`.
- **Why Best Practice**: Select stores strictly by dominant access pattern: **Relational** (`PostgreSQL`/SQL Server) for normalized ACID joins (`CP`), **Document** (`MongoDB`/Marten) for aggregate-root reads/writes, **Graph** (`Neo4j`) for variable-depth traversals, **Columnar/OLAP** (`DuckDB`/`ClickHouse`) for billion-row vectorized aggregations (`PA/EL`), **KV/Cache** (`Valkey`) for sub-ms ephemeral state (`AP`), and **Vector/Hybrid** (`Qdrant`/`pgvector`) for filtered k-NN retrieval.
- **Why Not Alternatives**: Forcing logs into OLTP tables causes bloat; forcing multi-row ACID invariants into eventual KV stores breaks correctness.

### `BP-02`: Parameterized Queries & Separate Transport Settings `[+]`
- **Evidence**: `INV-027/01` `P02`, `P03` (`duckdb/duckdb @ 7a68f04`, `ClickHouse/clickhouse-connect @ aa22abb`).
- **Why Best Practice**: Separate SQL/Cypher query text from typed bound parameters (`DuckDB` `PreparedStatement`, `Neo4j` `$param`, `ClickHouse` `parameters` dict). Keep HTTP/transport settings strictly isolated from user-supplied query parameters so untrusted inputs cannot override engine settings (e.g., max execution limits or read-only flags).
- **Why Not Alternatives**: String interpolation invites injection and defeats query-plan caching (see `AP-01`).

### `BP-03`: Columnar Batch / Arrow Zero-Copy Ingestion With Memory Thresholds `[+]`
- **Evidence**: `INV-027/01` `P01`, `P04` (`duckdb/duckdb @ 7a68f04`, `appender.hpp`; `ClickHouse/clickhouse-connect @ aa22abb`).
- **Why Best Practice**: Buffer bulk loads via `DuckDB` `Appender` with explicit `flush_count` and `flush_memory_threshold`, or micro-batch compressed columnar blocks (Arrow IPC / Parquet / LZ4) into `ClickHouse`. For embedded analytics, query Parquet/Arrow directly zero-copy in-process.
- **Why Not Alternatives**: Row-by-row HTTP `INSERT` calls thrash ClickHouse merge trees (see `AP-02`).

### `BP-04`: `Qdrant` gRPC Transport, Quantization & Indexed Filter Pushdown `[+]`
- **Evidence**: `INV-027/01` `P05`, `P10` (`qdrant/qdrant-client @ 7323cef`); Subject B [`numeric-formats-and-hardware-precision.md`](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md).
- **Why Best Practice**: Enable `prefer_grpc=True` on high-QPS batch upsert/search paths. Index tenant/ACL payload fields and push hard authorization filters **into** `query_points()` rather than filtering k-NN results post-hoc. Pair scalar/binary quantization (`Subject B`) with oversampling/rescoring to cut HNSW RAM without destroying recall.
- **Why Not Alternatives**: Unindexed post-filtering collapses recall on selective tenant filters and risks leaking unauthorized chunks (see `AP-03`).

```python
# Original illustrative example: Qdrant gRPC client + tenant filter pushdown
client = QdrantClient(url="https://qdrant.internal", prefer_grpc=True, timeout=5)
results = client.query_points(
    collection_name="docs_v1",
    query=embedding,
    query_filter=Filter(must=[FieldCondition(key="tenant_id", match=MatchValue(value=tenant))]),
    limit=10,
)
```

### `BP-05`: Managed Graph Transaction Functions & Causal `BookmarkManager` `[+]`
- **Evidence**: `INV-027/01` `P06`, `P11` (`neo4j/neo4j-python-driver @ 00b0ec4`).
- **Why Best Practice**: Prefer `driver.execute_query()` with a `BookmarkManager` (Read-Your-Writes causal consistency) or `session.execute_read()` / `execute_write()` with **idempotent** work callbacks that retry transient leader/network failures safely. Always bind user values via `$param`.
- **Why Not Alternatives**: Raw `session.run()` skips managed retries and causal bookmarks, exposing stale reads after writes.

### `BP-06`: Singleton Thread-Safe `MongoClient` & Scoped `IClientSessionHandle` `[+]`
- **Evidence**: `INV-027/01` `P07` (`mongodb/mongo-csharp-driver @ e7f7e7b`, `MongoClient.cs`).
- **Why Best Practice**: Register `MongoClient` (`sealed`, thread-safe pooled `_cluster`) as a DI singleton in `.NET <= 10`. Scope `IClientSessionHandle` via `using` strictly around multi-document transactions or causal reads.
- **Why Not Alternatives**: Instantiating `MongoClient` per HTTP request exhausts sockets and TLS handshake budgets (see `AP-02`).

```csharp
// Original illustrative example: DI singleton MongoClient + scoped session (.NET <= 10)
builder.Services.AddSingleton<IMongoClient>(_ => new MongoClient(connString));

internal static async Task<string> WriteWithSessionAsync(
    IMongoClient client, Func<IClientSessionHandle, CancellationToken, Task<string>> work, CancellationToken ct)
{
    using var session = await client.StartSessionAsync(cancellationToken: ct);
    return await work(session, ct);
}
```

### `BP-07`: `Valkey` Explicit Eviction Policies & Time-Bounded Active Expiration `[+]`
- **Evidence**: `INV-027/01` `P08` (`valkey-io/valkey @ 6a3f40e`, `src/evict.c`, `src/expire.c`).
- **Why Best Practice**: Isolate pure caches (`allkeys-lfu` / `allkeys-lru`) from rate-limit/queue/durable stores (`noeviction`) on separate instances. Rely on Valkey's bounded `activeExpireCycleJob(..., timelimit_us)` so key expiration cannot stall the single-threaded event loop.
- **Why Not Alternatives**: Mixing durable queues and cache keys inside one `allkeys-lru` instance silently drops queue items under pressure (see `AP-03`).

### `BP-08`: Cache Stampede Prevention `[+]`
- **Evidence**: `INV-027/01` `P09`.
- **Why Best Practice**: Add randomized **TTL jitter** (preventing synchronized expiry waves), coalesce concurrent misses per key (**singleflight** / lock-per-key), and briefly **negative-cache** `404`/empty lookups with short TTLs.
- **Why Not Alternatives**: Fixed identical TTLs on hot keys create periodic thundering-herd spikes against upstream OLTP databases.

### `BP-09`: Explicit Consistency & Transaction Scope per Data Model `[+]`
- **Evidence**: `INV-027/01` `P11`; Subject G `INV-024/01` (`PACELC`).
- **Why Best Practice**: Declare required consistency per operation: `BookmarkManager` (Neo4j), causal sessions + `majority` write concern (MongoDB), or relational ACID where invariants cannot tolerate eventual drift.
- **Why Not Alternatives**: Assuming default async replica reads provide linearizability yields subtle Read-Your-Writes bugs.

### `CP-01`: Driver vs Server License Compliance (`SSPL` / `GPL-3.0`) `[ ]`
- **Evidence**: `INV-027/01` `P12`.
- **Apply Only When**: Running legal/procurement review before embedding, redistributing, or offering managed SaaS over `MongoDB` server (`SSPL`, non-OSI) or `Neo4j CE` (`GPL-3.0`).
- **Do NOT Apply When**: Assuming an `Apache-2.0` driver removes server-engine licensing restrictions.
- **Why Conditional**: OSI-permissive engines (`Valkey`, `Qdrant`, `DuckDB`, `ClickHouse`, `PostgreSQL`) eliminate commercial/copyleft bundling friction; managed vendor clouds transfer some obligations via commercial agreements.

### `CP-02`: Vector Quantization & Multi-Tenant Sharding Trade-Offs `[ ]`
- **Evidence**: `INV-027/01` `P05`, `P10`; Subject B [`numeric-formats-and-hardware-precision.md`](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md).
- **Apply Only When**: Scaling HNSW indices where `f32` vectors exceed RAM budgets; evaluate scalar (`int8`) or binary quantization **with oversampling/rescoring** against an offline recall benchmark.
- **Do NOT Apply When**: Turning on aggressive quantization blindly without measuring filtered recall degradation.
- **Why Conditional**: Trades `4x--32x` memory reduction and faster distance math against slight recall loss unless rescored.

---

## 4. Non-Best-Practices & Anti-Patterns ([-])

### `AP-01`: Query Injection (`$where`, String Concat) & Unbounded Scans `[-]`
- **Evidence**: `INV-027/01` `P13`.
- **What It Looks Like**: String-concatenating user input into Cypher/SQL/ClickHouse settings, enabling MongoDB `$where` JS execution, or omitting query timeouts/row limits.
- **Why It Is a Bad Practice**: Enables injection, parameter smuggling, and full-collection CPU/RAM DoS.
- **Replace With**: Parameterized queries exclusively (`BP-02`), disabled JS evaluation, and explicit `limit` + `timeout` caps.

### `AP-02`: Single-Row Columnar Inserts & Per-Request Client Creation `[-]`
- **Evidence**: `INV-027/01` `P14`.
- **What It Looks Like**: Sending 1-row HTTP `INSERT`s to ClickHouse, or instantiating `MongoClient` / Neo4j `Driver` inside each HTTP request handler.
- **Why It Is a Bad Practice**: Causes ClickHouse "too many parts" failures and exhausts OS sockets/connection pools.
- **Replace With**: Micro-batch columnar writes (`BP-03`) and register drivers as DI singletons (`BP-06`).

### `AP-03`: Volatile Cache as System of Record & Unindexed Post-Filtered Vector Search `[-]`
- **Evidence**: `INV-027/01` `P10`, `P14`.
- **What It Looks Like**: Storing authoritative unpersisted records inside an `allkeys-lru` `Valkey` cache, or running unfiltered HNSW k-NN followed by app-side tenant ACL filtering.
- **Why It Is a Bad Practice**: Evictions silently destroy authoritative data; selective post-filters drop true matches (0-result RAG recall collapse).
- **Replace With**: Separate durable stores from `allkeys-lfu`/`lru` caches (`BP-07`) and push indexed payload filters into vector queries (`BP-04`).

---

## 5. Production Hardening & Review Checklist

- [ ] Store selection matches dominant access pattern (`BP-01`) and explicitly documents `PACELC`/consistency guarantees (`BP-09`).
- [ ] All SQL/Cypher/ClickHouse queries use bound parameters separated from HTTP/transport settings; MongoDB `$where` is disabled (`BP-02`, `AP-01`).
- [ ] `DuckDB`/`ClickHouse` writes use memory-bounded batch appenders or compressed Arrow/Parquet micro-batches (`BP-03`, `AP-02`).
- [ ] `Qdrant` uses `prefer_grpc=True` on hot paths, indexed payload filters pushed into `query_points()`, and benchmarked quantization/rescoring (`BP-04`, `CP-02`, `AP-03`).
- [ ] `Neo4j` uses `execute_query`/`BookmarkManager` or idempotent `execute_read`/`execute_write` (`BP-05`).
- [ ] `MongoClient` / `Driver` instances are DI singletons with `using`-scoped transaction sessions (`BP-06`, `AP-02`).
- [ ] `Valkey` isolates caches (`allkeys-lfu`/`lru`) from durable/rate-limit stores (`noeviction`) with jittered TTLs, singleflight, and negative caching (`BP-07`, `BP-08`, `AP-03`).
- [ ] Legal review cleared any `SSPL`/`GPL-3.0` server hosting or bundling (`CP-01`).

---

## 6. Source Citations

- [`../methodology.md`](../../methodology.md) -- Stage 3 5-Pillar Justification Rubric, classification criteria, and layout.
- `INV-027/01` (`01-document-graph-columnar-kv-vector.md`) -- Attributed patterns `P01`--`P14` (`duckdb`, `clickhouse-connect`, `qdrant-client`, `neo4j-python-driver`, `mongo-csharp-driver`, `valkey`).
- `INV-024/01` (`01-solution-backend-arch-eip-cap-and-distributed-tx.md`) -- Subject G CAP/PACELC and distributed transactions.
- [`../hardware-arithmetic/numeric-formats-and-hardware-precision.md`](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md) -- Subject B quantization and numeric precision trade-offs.
- [`../multi-language-engineering/python-engineering.md`](../../python/core/python-engineering.md) -- Subject C Python safety and strict config hygiene.
