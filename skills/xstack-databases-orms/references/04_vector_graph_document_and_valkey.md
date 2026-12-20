# 04. Vector (`Qdrant`), Graph (`Neo4j`), Document (`MongoDB`) & `Valkey`

## Contents

- [1. `Qdrant` Vector & Hybrid Search (`Apache-2.0`)](#1-qdrant-vector--hybrid-search-apache-20)
- [2. `Neo4j` Graph (`Apache-2.0` Driver / `GPL-3.0` CE Server)](#2-neo4j-graph-apache-20-driver--gpl-30-ce-server)
- [3. `MongoDB` Document (`Apache-2.0` Driver / `SSPL` Server)](#3-mongodb-document-apache-20-driver--sspl-server)
- [4. `Valkey` KV & Cache (`BSD-3-Clause`)](#4-valkey-kv--cache-bsd-3-clause)
- [5. Checklist](#5-checklist)

## 1. `Qdrant` Vector & Hybrid Search (`Apache-2.0`)

- Enable **`prefer_grpc=True`** on high-QPS batch upsert and search paths.
- Create payload indexes on tenant/ACL fields and push hard authorization
  filters **into** `query_points`. Unindexed post-filtering collapses recall on
  selective filters and risks leaking unauthorized chunks.
- Evaluate scalar (`int8`) or binary quantization (4x--32x RAM drop) paired with
  oversampling and rescoring against an offline recall benchmark before
  enabling in production.

## 2. `Neo4j` Graph (`Apache-2.0` Driver / `GPL-3.0` CE Server)

- Prefer `driver.execute_query` with a **`BookmarkManager`** for
  Read-Your-Writes causal consistency across sessions.
- Use `session.execute_read` / `execute_write` with **idempotent** callbacks so
  automatic transient retries remain safe.
- Parameterize 100% of Cypher values with `$param` -- never interpolate user
  strings. Allowlist dynamic labels/relationship types.

## 3. `MongoDB` Document (`Apache-2.0` Driver / `SSPL` Server)

- Register **`MongoClient`** (thread-safe pooled cluster handle) as a **DI
  singleton**. Creating a client per request exhausts sockets and file
  descriptors.
- Scope `IClientSessionHandle` tightly via `using` around multi-document
  transactions or causal reads.
- Ban `$where` server-side JavaScript expressions and unbounded collection
  scans.

## 4. `Valkey` KV & Cache (`BSD-3-Clause`)

- **Separate eviction policies across instances**:
  - Pure reconstructible caches: `allkeys-lfu` or `allkeys-lru`.
  - Durable queues / rate-limit counters / locks: `noeviction`.
  - Never store authoritative system-of-record data in a volatile eviction
    instance.
- **Prevent cache stampedes** on hot keys:
  1. Randomized **TTL jitter** to break synchronized expiry waves.
  2. **Singleflight** request coalescing so one loader fills the cache.
  3. Short-TTL **negative caching** for missing/404 keys.
- Use pipelining for batched round-trips and explicit TTLs so bounded active
  expiration (`activeExpireCycleJob`) avoids event-loop stalls.

## 5. Checklist

- `[+]` `Qdrant` gRPC + indexed tenant/ACL filter pushdown + benchmarked
  quantization.
- `[+]` `Neo4j` `$param` Cypher + idempotent managed tx + `BookmarkManager`.
- `[+]` Singleton `MongoClient` + scoped session + zero `$where`.
- `[+]` `Valkey` instance isolation + TTL jitter + singleflight + negative
  caching.
