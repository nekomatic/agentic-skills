# 17. Diagnostics Quick Reference & Task Playbooks (.NET 8--10)

## Contents

- [Diagnostic & Static Gate Quick Reference](#diagnostic--static-gate-quick-reference)
- [Common Task Playbooks](#common-task-playbooks)

## Diagnostic & Static Gate Quick Reference

| Code / Symptom | Subsystem | Root Cause | Fix |
| --- | --- | --- | --- |
| `DAP004` | `Dapper.AOT` | Language version `< C# 11` (interceptors unavailable) | Set `<LangVersion>latest</LangVersion>` in `.csproj` |
| `DAP018` | `Dapper.AOT` | Unused parameter in anonymous object (often a SQL typo) | Fix misspelled `@param` name or remove unused field |
| `DATA001` | Static gate | `*SqlRaw($"...")` interpolated SQL | Switch to `FromSql($"...")` / `ExecuteSql($"...")` |
| `DATA002` | Static gate | `Newtonsoft.Json` `TypeNameHandling` enabled | Migrate to `System.Text.Json` + closed `[JsonPolymorphic]` |
| `DATA003` | Static gate | `Path.Combine(..., file.FileName)` traversal risk | Use `Path.GetRandomFileName()` + canonical prefix check |
| `DATA004` | Static gate | `UseInMemoryDatabase` used | Switch to pinned `Testcontainers` real DB |
| `DATA005` | Static gate | `ids.Contains(...)` potentially unbounded | Validate `batchIds.Count is > 0 and <= 100` |
| `DATA006` | Static gate | `JsonConvert.DeserializeObject<T>` legacy call | Migrate to `System.Text.Json` + `JsonSerializerContext` |
| `DATA007` | Static gate | `.ToListAsync()` without `AsNoTracking` | Add `.AsNoTracking()` on read-only queries |
| `DATA008` | Static gate | Mutable `{ get; set; }` on `*Dto`/`*Request`/`*Response` | Convert to `sealed record` with `init`/`required init` |
| `IL2026` / `IL3050` / `IL2070` | Native AOT | Reflection serializer, classic Dapper, or EF Core under AOT | Add `JsonSerializerContext`, `[DapperAot]`, or drop EF Core from AOT host |
| `InvalidOperationException` (second operation started) | EF Core | Concurrent query on one `DbContext` or `Task.WhenAll` | Use `IDbContextFactory<T>` with `await using` per branch |
| `InvalidOperationException` (retriable execution strategy) | EF Core | Manual `BeginTransactionAsync` with `EnableRetryOnFailure` | Wrap in `db.Database.CreateExecutionStrategy().ExecuteAsync(...)` |
| `NotSupportedException` (Stream `.Length`) | Uploads | Reading `section.Body.Length` on `MultipartReaderStream` | Count bytes manually in read loop |
| Truncated / garbled custom JSON converter (`.NET 10`) | `System.Text.Json` | Reading `reader.ValueSpan` under `Json+PipeReader` | Branch on `reader.HasValueSequence` |
| Runtime crash only on `400`/`500` in AOT | `System.Text.Json` | `ProblemDetails` missing from `JsonSerializerContext` | Add `[JsonSerializable(typeof(ProblemDetails))]` + `HttpValidationProblemDetails` |
| OOM / giant alloc in `MemoryPackStreamingSerializer` | `MemoryPack` | Unbounded 4-byte collection header or missing `maxItems` | Enforce `MaxRequestBodySize` + `maxItems` counter + `maxDecompressedLength` |

## Common Task Playbooks

### Playbook A: Add a New Multi-Tenant Read Endpoint (JIT + EF Core)
1. Confirm `AddDbContextPool` (stateless HTTP) or `AddDbContextFactory` (`BackgroundService`). See [01_efcore_lifetimes_pooling_and_factory.md](01_efcore_lifetimes_pooling_and_factory.md).
2. Write an `internal sealed` `Specification<TEntity, TDto>` requiring `tenantId`, applying `AsNoTracking`, unique `ThenBy` tie-breaker, `Math.Clamp(pageSize, 1, 100)`, and direct `.Select(...)` DTO projection. See [04_efcore_specifications_and_repositories.md](04_efcore_specifications_and_repositories.md).
3. Inject `IReadRepository<T>` (never `IRepository<T>` or `DbSet<T>`).
4. Add a `Testcontainers` SQL test verifying tenant isolation and SQL translation.

### Playbook B: Add a Native AOT SQL Query or Bulk Import
1. Ensure `<LangVersion>latest</LangVersion>` and `[DapperAot]` on the query class/module. See [05_dapper_aot_queries_and_bulkcopy.md](05_dapper_aot_queries_and_bulkcopy.md).
2. Wrap SQL in `CommandDefinition` with explicit column list, `@param` bindings, `commandTimeout`, and `cancellationToken: ct`.
3. For dynamic sorting, map `sortBy` through an exhaustive `switch` allowlist.
4. For bulk writes, stream `IAsyncEnumerable<T>` through `TypeAccessor.CreateDataReader(...)` into `SqlBulkCopy` with explicit `ColumnMappings`.
5. Confirm zero `DAP004`, `DAP018`, `IL2026`, or `IL3050` warnings.

### Playbook C: Harden JSON Serialization for `.NET 10` & Native AOT
1. Register every DTO, list wrapper, `ProblemDetails`, and `HttpValidationProblemDetails` in `AppJsonContext`. See [06_stj_source_gen_and_strictness.md](06_stj_source_gen_and_strictness.md).
2. Route both `ConfigureHttpJsonOptions` and `AddJsonOptions` through `ConfigureSharedJson` with `AllowDuplicateProperties = false`, `UnmappedMemberHandling.Disallow`, and `MaxDepth = 32`.
3. Replace any `Newtonsoft.Json` `TypeNameHandling` with closed `[JsonPolymorphic]` + `[JsonDerivedType]` (`FailSerialization`). See [07_stj_polymorphism_converters_and_streaming.md](07_stj_polymorphism_converters_and_streaming.md).
4. Update custom converters to handle `reader.HasValueSequence` and add negative tests for duplicate keys, unknown properties, depth `> 32`, and unknown discriminators.

### Playbook D: Add an Internal High-Throughput `MemoryPack` Channel
1. Verify both endpoints sit inside an authenticated internal `.NET`-to-`.NET` trust boundary (otherwise use `System.Text.Json` or `protobuf-net`). See [08_memorypack_binary_and_streaming.md](08_memorypack_binary_and_streaming.md).
2. Annotate DTOs with `[MemoryPackable(GenerateType.VersionTolerant)]` and append-only `[MemoryPackOrder(n)]`.
3. Use generic `DeserializeAsync<T>` / `SerializeAsync<T>` with `RequestSizeLimit`, streaming `maxItems`, `readMinimumSize >= bufferAtLeast`, and Brotli `maxDecompressedLength`.

### Playbook E: Add a GraphQL Feature with Zero N+1 Queries
1. Register `AddDbContextFactory<T>` and enforce cost/depth limits + `AddAuthorization()`. See [10_graphql_hotchocolate_and_strawberryshake.md](10_graphql_hotchocolate_and_strawberryshake.md).
2. Expose `[UsePaging]` + `[UseProjection]` with an explicit `FilterInputType<T>` (`BindFieldsExplicitly`).
3. Implement `BatchDataLoader<TKey, TDto>` with `AsNoTracking`, `MaxBatchSize`, and `CancellationToken`.
4. Return typed `Payload` + `UserError` records from mutations.

### Playbook F: Implement Large File Upload & Range Download
1. Stream upload via `MultipartReader` using a `64--128 KB` rented `ArrayPool<byte>` buffer, manual byte counter, `Path.GetRandomFileName()`, and trailing-separator canonical root check. See [13_uploads_range_downloads_and_formatters.md](13_uploads_range_downloads_and_formatters.md).
2. Validate magic bytes, persist to quarantine pending async malware scan, and store original filename only as escaped metadata.
3. Serve approved downloads with `TypedResults.PhysicalFile(..., enableRangeProcessing: true)` and canonical path verification.
