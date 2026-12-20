# Ecosystem: `DuckDB` Native Embedded OLAP (`Appender` & SQL)

Distilled from cross-source engineering best practices and official documentation.

## 1. Batched Columnar Ingestion (`duckdb::Appender`)

`DuckDB` (`MIT`) runs embedded in-process for analytical/OLAP workloads. For
bulk writes, **always** prefer `duckdb::Appender` over row-by-row SQL `INSERT`
statements:

- Amortizes columnar chunk construction, parsing, and transaction overhead.
- Configure **both** flush bounds explicitly to keep latency and peak RSS
  predictable:
  - **`flush_count`**: rows buffered before flushing a chunk (default is
    `STANDARD_VECTOR_SIZE * 100ULL`).
  - **`flush_memory_threshold`**: caps peak allocator growth during large bulk
    loads of wide strings, blobs, or nested types.
- Call `Close()` / `Flush()` explicitly before destroying the appender or
  committing, and inspect error state/return codes rather than discarding
  failures silently.

## 2. Typed Bound `PreparedStatement::Execute`

- Pass all caller-supplied values strictly through **typed bound parameters**
  in `PreparedStatement::Execute` (positional `vector`, named
  `identifier_map_t`, or variadic arguments).
- **Never** concatenate or format untrusted user strings into SQL text (prevents
  SQL injection and bypasses query-plan reuse).
- Validate `HasError()` / error messages after preparing and executing every
  statement, and handle schema or constraint mismatches explicitly via
  `absl::StatusOr` / `std::expected`.

## 3. Zero-Copy Analytical Access

- Query **Parquet** or **Apache Arrow** datasets directly in-process instead of
  staging redundant CSV exports or intermediate row-oriented buffers.
- Keep analytical read connections and heavy bulk-append sessions isolated
  according to DuckDB's transaction and thread-safety contract; wrap shared
  state behind RAII mutexes where concurrent access occurs.

## 4. Anti-Patterns & Checklist

- `[-]` Row-by-row `INSERT` loops in hot ingestion paths.
- `[-]` Unbounded `Appender` buffers without `flush_memory_threshold`.
- `[-]` String-concatenated SQL built from external input.
- `[-]` Ignoring `HasError()` or `Appender` flush errors.

- [ ] Bulk writes use `duckdb::Appender` with explicit `flush_count` and `flush_memory_threshold`.
- [ ] `Flush()` / `Close()` errors are checked and propagated.
- [ ] All SQL parameters pass through typed bound `PreparedStatement::Execute`.
- [ ] Parquet/Arrow datasets are queried directly when zero-copy analytical access applies.
