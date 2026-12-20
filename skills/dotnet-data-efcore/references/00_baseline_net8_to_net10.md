# 00. .NET 8--10 Data & Serialization Baseline

Version matrix, Native AOT compatibility, package pins, license notes, and C#
design hygiene rules governing all guidance and examples in this skill.

## Target Framework & Feature Matrix

| Capability | `.NET 8` | `.NET 9` | `.NET 10` | Notes |
| --- | --- | --- | --- | --- |
| EF Core (`AddDbContextPool`, `IDbContextFactory`, `FromSql`, `ExecuteUpdateAsync`) | `[+]` | `[+]` | `[+]` | JIT-hosted services recommended; avoid EF Core under `PublishAot` |
| `JsonSerializerContext` + `TypeInfoResolverChain` | `[+]` | `[+]` | `[+]` | Required for Native AOT / trimmed JSON |
| `JsonUnmappedMemberHandling.Disallow` | `[+]` | `[+]` | `[+]` | Blocks mass-assignment / silent typos |
| Closed `[JsonPolymorphic]` + `[JsonDerivedType]` | `[+]` | `[+]` | `[+]` | Use `FailSerialization` for unknown subtypes |
| `AllowOutOfOrderMetadataProperties` | `[-]` | `[+]` | `[+]` | Opt-in only if discriminator cannot appear first |
| `JsonSerializerOptions.AllowDuplicateProperties = false` | `[-]` | `[-]` | `[+]` | Blocks duplicate-key smuggling on `.NET 10+` |
| Automatic `Json+PipeReader` in ASP.NET Core | `[-]` | `[-]` | `[+]` | Custom converters must handle `reader.HasValueSequence` |
| `Microsoft.AspNetCore.OpenApi` schema transformers | `[-]` | `[+]` | `[+]` | Map `Vogen` IDs to primitive `type`/`format` |
| `Dapper.AOT` Roslyn interceptors | `[+]` | `[+]` | `[+]` | Requires `<LangVersion>latest</LangVersion>` (C# 11+) |
| `MemoryPack` / `MemoryPack.Streaming` | `[+]` | `[+]` | `[+]` | Trusted internal `.NET`-to-`.NET` only |
| `protobuf-net` / `protobuf-net.Grpc` | `[+]` | `[+]` | `[+]` | Wire-compatible with standard Protobuf |
| Hot Chocolate + `GreenDonut` DataLoaders | `[+]` | `[+]` | `[+]` | Pair with `AddDbContextFactory<T>` |
| `FluentStorage` `IBlobStorage` | `[+]` | `[+]` | `[+]` | Register concrete provider once at composition root |

Strictly exclude post-`.NET 10` preview TFMs and APIs.

## Native AOT & Trimming Compatibility

| Library / Pattern | Native AOT | Recommended Role |
| --- | --- | --- |
| `System.Text.Json` + `JsonSerializerContext` | `[+]` First-class | Default public/internal JSON & `ProblemDetails` |
| `Dapper.AOT` (`[DapperAot]` + `TypeAccessor.CreateDataReader`) | `[+]` First-class | Hot-path SQL reads & AOT `SqlBulkCopy` |
| `Vogen` + `VogenTypesFactory` | `[+]` First-class | Strongly typed domain IDs |
| `Dunet` `[Union]` + `[JsonDerivedType]` | `[+]` First-class | Closed discriminated unions |
| `MemoryPack` generic `Serialize<T>` / `Deserialize<T>` | `[+]` First-class | Trusted internal `.NET`-to-`.NET` binary RPC |
| `MemoryPackInputFormatter` (`ModelType` reflection overload) | `[-]` Reflection | Replace with generic Minimal API `DeserializeAsync<T>` |
| EF Core (`Microsoft.EntityFrameworkCore`) | `[-]` Not recommended | Keep on JIT hosts; use `Dapper.AOT` for AOT services |
| Classic `Dapper` (no `[DapperAot]`) / `dynamic` rows | `[-]` IL emit | Migrate to `[DapperAot]` + concrete records |
| `FastMember` `ObjectReader` | `[-]` Reflection | Replace with `TypeAccessor.CreateDataReader` |
| `Newtonsoft.Json` `TypeNameHandling` | `[-]` Reflection + RCE | Remove unconditionally; migrate to `System.Text.Json` |
| Reflection-based field projection (`PropertyInfo.GetValue`) | `[-]` Reflection | JIT-only unless backed by static dispatch maps |

## Package Families & License Hygiene

| Package Family | License | Selection Guidance |
| --- | --- | --- |
| `Microsoft.EntityFrameworkCore` | MIT | Pin major version (`8.x`/`9.x`/`10.x`) matching host TFM |
| `Ardalis.Specification` + `.EntityFrameworkCore` | MIT | Encapsulated queries, tenant/paging invariants, repo split |
| `Dapper.AOT` | Apache-2.0 | Compile-time SQL interceptors and `DAP*` analyzers |
| `Vogen` / `Dunet` | Apache-2.0 / MIT | Zero-alloc IDs and source-generated unions |
| `MemoryPack` / `.Streaming` / `.AspNetCoreMvcFormatter` | MIT | Internal trusted `.NET`-to-`.NET` binary transport |
| `protobuf-net` / `protobuf-net.Grpc` | Apache-2.0 | Cross-language binary schemas & code-first gRPC |
| `HotChocolate.*` / `StrawberryShake` | MIT | GraphQL server, DataLoaders, and typed client |
| `FluentStorage` + provider packages | MIT | Unified blob storage behind `IBlobStorage` |

Keep all examples and templates original under MIT; never copy third-party
GPL/LGPL/CC-BY-SA or proprietary source verbatim.

## C# Design Hygiene Baseline

- Default concrete app classes (`*Queries`, `*Repository`, `*Interceptor`,
  `*Spec`, `*Formatter`, `*Worker`, `*Extensions`) to `internal sealed`.
- Reserve `public` for exported contract assemblies or framework-required
  surfaces.
- Model DTOs, query results, inputs, and payloads as immutable `sealed record`,
  `readonly record struct`, or `required init` with `IReadOnlyList<T>` /
  `ImmutableArray<T>`. Restrict `{ get; set; }` setters to tracked EF entities.
- Avoid unflagged `null!`, `default!`, and `!.` suppressions. Represent absence
  explicitly with typed result unions, `UserError` payloads, empty collections
  `[]`, or fail-fast validation.
- Accept and forward `CancellationToken` on every async database, stream, blob,
  and HTTP call.
- Prefer zero-copy `Span<byte>`, `ReadOnlySequence<byte>`, `IBufferWriter<byte>`,
  `PipeReader`/`PipeWriter`, and `ArrayPool<byte>.Shared` on hot paths.
