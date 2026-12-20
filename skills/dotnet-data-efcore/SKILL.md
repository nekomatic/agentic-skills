---
name: dotnet-data-efcore
description: >-
  Build, tune, harden, and migrate .NET 8, .NET 9, and .NET 10 data access,
  serialization, GraphQL, blob storage, and streaming file I/O layers. USE FOR:
  EF Core DbContext pooling and IDbContextFactory lifetimes, AsNoTracking DTO
  projections, SaveChangesInterceptor, ExecuteUpdateAsync, ardalis/Specification
  repositories, Dapper.AOT interceptors and SqlBulkCopy, System.Text.Json
  JsonSerializerContext and .NET 10 AllowDuplicateProperties, closed
  polymorphism, Vogen strongly typed IDs, MemoryPack version-tolerant RPC,
  protobuf-net and code-first gRPC, Hot Chocolate DataLoaders, StrawberryShake,
  FluentStorage, selective field projection, MultipartReader uploads, SendFileAsync
  range downloads, ADR trade-offs, RFC 2119 style rules, and expand-and-contract
  migration checklists. DO NOT USE FOR: post-.NET 10 previews, ASP.NET Core
  routing or reverse-proxy middleware, standalone distributed outbox or Redis
  sagas, low-level ArrayPool engine tuning, or standalone read-only audits and CI
  gate scripts.
license: MIT
compatibility: ".NET 8, .NET 9, and .NET 10 (C# 12-14); static reference and examples (no execution required)."
metadata:
  style: tech
  domain: data-efcore
  target-tfm: net8.0-net10.0
---

# Data Access, EF Core, Dapper.AOT & Serialization Reference (.NET 8--10)

This skill consolidates the relational persistence, micro-ORM, JSON/binary
serialization, GraphQL, blob storage, streaming file transfer, architecture
trade-off, style, and migration guidance needed to engineer production data
layers on `.NET 8`, `.NET 9`, and `.NET 10`.

## Version & API Boundary

- **Target frameworks**: `net8.0`, `net9.0`, and `net10.0` exclusively. Reject
  post-`.NET 10` preview TFMs and APIs.
- **EF Core & Native AOT boundary**: Target `Microsoft.EntityFrameworkCore`
  `8.x--10.x` on JIT hosts. For `<PublishAot>true</PublishAot>` services, pair
  compiled data access with `Dapper.AOT` and external SQL migrations instead of
  shipping EF Core.
- **Version-gated serialization APIs**:
  - `JsonSerializerContext`, `JsonUnmappedMemberHandling.Disallow`, closed
    `[JsonPolymorphic]`, and `Vogen` source-gen converters: `.NET 8+`.
  - `AllowOutOfOrderMetadataProperties` and `Microsoft.AspNetCore.OpenApi`
    schema transformers: `.NET 9+`.
  - `JsonSerializerOptions.AllowDuplicateProperties = false` and automatic
    `Json+PipeReader` deserialization (requiring `reader.HasValueSequence`
    handling in custom converters): `.NET 10+`.
- **Pinned package families**:
  - `Ardalis.Specification` / `Ardalis.Specification.EntityFrameworkCore` (MIT)
  - `Dapper.AOT` (Apache-2.0; requires C# 11+ / `<LangVersion>latest</LangVersion>`)
  - `Vogen` (Apache-2.0), `Dunet` (MIT)
  - `MemoryPack` / `MemoryPack.Streaming` / `MemoryPack.AspNetCoreMvcFormatter` (MIT; internal trusted `.NET`-to-`.NET` only)
  - `protobuf-net` / `protobuf-net.Grpc` (Apache-2.0)
  - `HotChocolate.AspNetCore` / `HotChocolate.Data` / `StrawberryShake` (MIT)
  - `FluentStorage` + provider packages (MIT)
- **C# design hygiene**: Default concrete data, query, interceptor, spec, and
  formatter types to `internal sealed` (reserve `public` for exported API or
  contract boundaries). Avoid unflagged `null!`, `default!`, and `!.`
  suppressions. Use immutable DTOs (`sealed record`, `readonly record struct`,
  `required init`, `IReadOnlyList<T>`), restrict mutable setters to tracked EF
  entities, propagate `CancellationToken` explicitly, and prefer zero-copy
  `Span<byte>` / `ReadOnlySequence<byte>` / `IBufferWriter<byte>` / `PipeReader`
  on hot paths.

Read [00_baseline_net8_to_net10.md](references/00_baseline_net8_to_net10.md) for
the full `.NET 8/9/10` feature matrix, Native AOT compatibility table, and
package guidance.

## How to Use This Skill

1. Confirm target TFM (`net8.0`, `net9.0`, or `net10.0`), publish mode (JIT vs.
   Native AOT), trust boundary (public/polyglot vs. internal `.NET`), and
   database engine before selecting libraries.
2. Open the **single most specific** reference file from the **Capability
   Index** below. Add a second companion only when a task genuinely crosses
   boundaries.
3. For end-to-end wiring shapes, inspect the matching folder under
   [examples/README.md](examples/README.md).
4. Before finishing any data-layer, schema, or serialization change, walk the
   **Pre-Flight Checklist** at the end of this file.

## Mental Model (7 Invariants)

1. **`DbContext` is strictly single-threaded and unit-of-work scoped.** Use
   `AddDbContextPool` only for stateless HTTP contexts, `AddDbContext` when
   scoped collaborators are required, and `IDbContextFactory<T>` with
   `await using` in `BackgroundService`, Blazor Server, DataLoaders, and
   parallel `Task.WhenAll` branches.
2. **Reads are non-tracking, projected, and bounded.** Apply `AsNoTracking` (or
   `AsNoTrackingWithIdentityResolution` for shared navigation graphs), project
   directly to immutable DTOs, enforce mandatory tenant predicates, clamp
   `pageSize <= 100` with deterministic tie-breakers, and cap `IN (...)` batch
   lists.
3. **Every SQL value is parameterized; every dynamic identifier is allowlisted.**
   Use EF Core `FromSql($"...")` (`FormattableString`), `[DapperAot]`
   `CommandDefinition`, or exhaustive `switch` allowlists for `ORDER BY` and
   column names. Ban `FromSqlRaw($"...")` and concatenated SQL unconditionally.
4. **Dual `JsonOptions` must share one hardened policy.** Configure both
   `ConfigureHttpJsonOptions` (Minimal APIs) and `AddJsonOptions` (MVC) via a
   single helper registering `JsonSerializerContext`, `MaxDepth = 32`,
   `UnmappedMemberHandling.Disallow`, and `.NET 10`
   `AllowDuplicateProperties = false`.
5. **Closed allowlists replace runtime type instantiation.** Use
   `[JsonPolymorphic]` + `[JsonDerivedType]` with `FailSerialization` on JSON
   and `[ProtoInclude]` on protobuf-net. Ban `Newtonsoft.Json`
   `TypeNameHandling` (`All`, `Auto`, `Objects`, `Arrays`).
6. **Binary speed never replaces trust boundaries.** Restrict `MemoryPack` to
   authenticated internal `.NET`-to-`.NET` hops and bound every stream item
   count, body size, and `BrotliDecompressor` output length.
7. **Untrusted bytes and text are streamed, bounded, and escaped.** Stream large
   uploads via `MultipartReader` (`64--128 KB` pooled buffer, manual byte count,
   `Path.GetRandomFileName`, canonical root check with trailing separator),
   serve disk downloads via `TypedResults.PhysicalFile(..., enableRangeProcessing: true)`,
   and neutralize CRLF and CSV formula prefixes (`=+-@\t`) in text formatters.

## Capability Index

References are grouped by numbered domain prefix (`00_` baseline through `17_`
diagnostics/playbooks). Start with one file; load a companion only when needed.

### Baseline & Compatibility (`00_`)
- [00_baseline_net8_to_net10.md](references/00_baseline_net8_to_net10.md): `.NET 8/9/10` feature matrix, Native AOT compatibility table, package pins, license rules, and C# hygiene baseline.

### EF Core & Specifications (`01_`--`04_`)
- [01_efcore_lifetimes_pooling_and_factory.md](references/01_efcore_lifetimes_pooling_and_factory.md): `AddDbContext`, `AddDbContextPool`, `IDbContextFactory<T>`, `BackgroundService`, compiled models, and migration workflow overview.
- [02_efcore_tracking_projections_and_batching.md](references/02_efcore_tracking_projections_and_batching.md): `AsNoTracking` vs. identity resolution, DTO `.Select`, batch `Contains` caps, `AsSplitQuery`, compiled queries, and value converters.
- [03_efcore_interceptors_bulk_and_retries.md](references/03_efcore_interceptors_bulk_and_retries.md): `SaveChangesInterceptor` with `TimeProvider`, `ExecuteUpdateAsync`/`ExecuteDeleteAsync`, `EnableRetryOnFailure` + `CreateExecutionStrategy`, local transactions, and `FromSql`.
- [04_efcore_specifications_and_repositories.md](references/04_efcore_specifications_and_repositories.md): `ardalis/Specification`, read/write repo split, clamped `Pagination`, custom `SpecificationEvaluator`, `QueryTagEvaluator`, tenant filters, and testing.

### Micro-ORM & Native AOT SQL (`05_`)
- [05_dapper_aot_queries_and_bulkcopy.md](references/05_dapper_aot_queries_and_bulkcopy.md): `[DapperAot]` setup, interceptors, `CommandDefinition`, `TypeAccessor.CreateDataReader` for `SqlBulkCopy`, `[DbValue]`, `DAP*` diagnostics, and EF Core hybrid read/write split.

### JSON & Binary Serialization (`06_`--`09_`)
- [06_stj_source_gen_and_strictness.md](references/06_stj_source_gen_and_strictness.md): `JsonSerializerContext`, `TypeInfoResolverChain`, dual `JsonOptions`, `.NET 10` `AllowDuplicateProperties`, `UnmappedMemberHandling`, `MaxDepth`, `ProblemDetails`, and OpenAPI alignment.
- [07_stj_polymorphism_converters_and_streaming.md](references/07_stj_polymorphism_converters_and_streaming.md): Closed `[JsonPolymorphic]`, `Dunet` `[Union]`, custom `JsonConverter` + `HasValueSequence`, `Vogen` IDs, `Utf8JsonWriter`, and `DeserializeAsyncEnumerable`.
- [08_memorypack_binary_and_streaming.md](references/08_memorypack_binary_and_streaming.md): `[MemoryPackable]`, MVC formatters vs. AOT generic endpoints, `PipeWriter`/`PipeReader` streaming bounds, `VersionTolerant`, Brotli caps, UTF-8 vs. UTF-16, and custom formatters.
- [09_protobuf_net_and_codefirst_grpc.md](references/09_protobuf_net_and_codefirst_grpc.md): `[ProtoContract]`/`[ProtoMember]`, schema evolution, `[ProtoInclude]`, `RuntimeTypeModel`, `protobuf-net.Grpc`, and format comparison.

### GraphQL, Blob Storage & Field Projection (`10_`--`12_`)
- [10_graphql_hotchocolate_and_strawberryshake.md](references/10_graphql_hotchocolate_and_strawberryshake.md): Hot Chocolate server setup, `AddDbContextFactory`, `[UsePaging]`, restricted filtering/sorting, `BatchDataLoader`, mutations, subscriptions, StrawberryShake, and REST comparison.
- [11_fluent_storage_blob_abstractions.md](references/11_fluent_storage_blob_abstractions.md): `IBlobStorage` provider switching, streaming transfers, listing/batch delete, path sanitization, resilience, and credential hygiene.
- [12_population_net_field_projection.md](references/12_population_net_field_projection.md): Selective `?fields=...` projection, nested dot-notation, allowlists, depth/count caps, caching, EF Core pairing, and trade-offs vs. DTOs/GraphQL/OData.

### File Transfers & Formatters (`13_`)
- [13_uploads_range_downloads_and_formatters.md](references/13_uploads_range_downloads_and_formatters.md): Bounded `MultipartReader` streaming, `Path.GetRandomFileName`, canonical root check, magic-byte/quarantine flow, `PhysicalFile`/`SendFileAsync` HTTP `206`, and CRLF/CSV escaping.

### Architecture, Style, Migration & Diagnostics (`14_`--`17_`)
- [14_architecture_tradeoffs_and_adr_template.md](references/14_architecture_tradeoffs_and_adr_template.md): Socratic intake questions, wire/persistence decision matrix, and 1-page MADR ADR + EARS template.
- [15_style_rules_and_security_diffs.md](references/15_style_rules_and_security_diffs.md): 16 normative RFC 2119 rules, positive replacement table, and consolidated Bad-to-Good diffs for SQLi, RCE, traversal, LOH, CRLF, and bounds.
- [16_migration_and_delivery_pipeline.md](references/16_migration_and_delivery_pipeline.md): Gated 6-phase delivery and expand-and-contract migration pipeline, stop-gates, retry caps, rollback rules, and per-phase checklists.
- [17_diagnostics_and_playbooks.md](references/17_diagnostics_and_playbooks.md): Diagnostic quick reference (`DAP*`, `DATA001`--`DATA008`, `IL*`, EF/STJ/MemoryPack errors) and end-to-end task playbooks.

## Bundled Examples

- [examples/README.md](examples/README.md): Index of four original `.NET 8--10` feature skeletons:
  - `efcore_spec_compiled/` -- `AppDbContext`, `AuditInterceptor`, `ardalis/Specification`, `QueryTagEvaluator`, compiled query, `ExecuteUpdateAsync`, retry-safe transaction, and `FromSql`.
  - `dapper_aot_queries/` -- `[DapperAot]` `CommandDefinition`, allowlisted `ORDER BY`, `[DbValue]` mapping, `TypeAccessor.CreateDataReader` `SqlBulkCopy`, and EF Core hybrid read split.
  - `stj_memorypack_aot/` -- `JsonSerializerContext`, `ConfigureSharedJson`, closed `[JsonPolymorphic]`, `Vogen` ID, `HasValueSequence` converter, `Utf8JsonWriter`, and bounded `MemoryPack` `VersionTolerant` + streaming + Brotli.
  - `graphql_hotchocolate_dataloader/` -- Hot Chocolate `Query`/`Mutation`, restricted filtering, cursor paging, `UserError` payloads, and `BatchDataLoader` with `IDbContextFactory`.

## Pre-Flight Checklist

- [ ] Target TFM is strictly `net8.0`, `net9.0`, or `net10.0` (zero post-`.NET 10` previews).
- [ ] No scoped `DbContext` is captured in singletons, `BackgroundService`, DataLoaders, or shared across `Task.WhenAll`.
- [ ] Every read query applies `AsNoTracking` (or `WithIdentityResolution`), projects to immutable DTOs, enforces tenant predicates, and clamps `pageSize` / batch `Contains` counts (`<= 100`).
- [ ] Manual transactions paired with `EnableRetryOnFailure` wrap `CreateExecutionStrategy.ExecuteAsync(...)` and never span external HTTP/gRPC calls.
- [ ] Zero `FromSqlRaw($"...")`, zero concatenated SQL, and every dynamic identifier passes an explicit `switch` allowlist; `[DapperAot]` calls use `CommandDefinition` with `CancellationToken`.
- [ ] Minimal APIs and MVC share one `ConfigureSharedJson` helper with `JsonSerializerContext`, `MaxDepth = 32`, `UnmappedMemberHandling.Disallow`, and `.NET 10` `AllowDuplicateProperties = false`.
- [ ] `ProblemDetails` and `HttpValidationProblemDetails` are registered in `JsonSerializerContext`, and custom converters handle `reader.HasValueSequence`.
- [ ] Polymorphic contracts use closed `[JsonPolymorphic]`/`[JsonDerivedType]` with `FailSerialization`; zero `Newtonsoft.Json` `TypeNameHandling` occurrences exist.
- [ ] `MemoryPack` stays strictly on authenticated internal `.NET`-to-`.NET` hops with bounded body sizes, `maxItems` stream limits, and Brotli `maxDecompressedLength`.
- [ ] Uploads stream with `MultipartReader` (`64--128 KB` pooled buffer, manual byte count, `Path.GetRandomFileName`, trailing-separator canonical root check); downloads use `enableRangeProcessing: true`.
- [ ] Custom CSV/vCard formatters escape `\r`, `\n`, `;`, `\` and neutralize leading `=`, `+`, `-`, `@`, `\t` formula characters.
- [ ] Destructive DDL (`DROP TABLE`, `DROP COLUMN`, narrowing, bulk deletes) uses expand-and-contract with verified backups and human sign-off before execution.
- [ ] Migrations and queries are verified against a real pinned DB (`Testcontainers`, not solely `UseInMemoryDatabase`), with `internal sealed` defaults and zero unflagged `null!`/`default!`/`!.`.
