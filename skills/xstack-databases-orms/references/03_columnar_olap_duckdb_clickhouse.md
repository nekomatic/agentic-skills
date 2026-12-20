# 03. Columnar OLAP: `DuckDB`, `ClickHouse` & Arrow Zero-Copy

## Contents

- [1. `DuckDB` Embedded OLAP (`MIT`)](#1-duckdb-embedded-olap-mit)
- [2. `ClickHouse` (`clickhouse-connect`, `Apache-2.0`)](#2-clickhouse-clickhouse-connect-apache-20)
- [3. Anti-Patterns & Checklist](#3-anti-patterns--checklist)

## 1. `DuckDB` Embedded OLAP (`MIT`)

- Use **`Appender`** for bulk ingestion instead of row-by-row SQL `INSERT`.
- Tune both `flush_count` (`DEFAULT_FLUSH_COUNT = STANDARD_VECTOR_SIZE * 100ULL`)
  and `flush_memory_threshold` to bound peak allocator growth.
- Bind query values exclusively through `PreparedStatement::Execute`
  (positional, named, or variadic) -- never concatenate SQL strings.
- Query **Parquet** or **Apache Arrow** zero-copy directly in-process for
  analytical transformations without copying rows through Python/managed heaps.

## 2. `ClickHouse` (`clickhouse-connect`, `Apache-2.0`)

- **Transport vs. query parameter isolation**: keep ClickHouse HTTP transport
  parameter names strictly isolated from user query settings, and pass
  untrusted values exclusively through bound `parameters`
  (`create_query_context`). This blocks parameter-smuggling overrides of
  `readonly`, memory, or timeout settings.
- **Micro-batch compressed writes**: batch events (thousands of rows /
  seconds) using Arrow IPC, Parquet, or LZ4-compressed blocks.
- Reuse client instances across requests rather than creating per-request HTTP
  clients.

## 3. Anti-Patterns & Checklist

- `[-]` Sending single-row HTTP `INSERT` mutations into `ClickHouse` (triggers
  "too many parts" merge-tree failures).
- `[-]` Mixing user-controlled query parameters with HTTP transport settings.
- `[-]` Row-by-row SQL `INSERT` loops into `DuckDB`.
- `[+]` `DuckDB` `Appender` with explicit flush thresholds + Arrow/Parquet.
- `[+]` `ClickHouse` compressed micro-batches + isolated bound parameters.
