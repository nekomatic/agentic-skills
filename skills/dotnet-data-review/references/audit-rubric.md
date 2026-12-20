# Data, Serialization & EF Core Audit Rubric (`.NET 8--10`)

Distilled from cross-source engineering best practices and official documentation.

## Contents

- [1. Serialization, Formatters & File Data Shapes](#1-serialization-formatters--file-data-shapes)
- [2. EF Core, Specifications & DapperAOT](#2-ef-core-specifications--dapperaot)
- [3. Conditional Boundary Checks](#3-conditional-boundary-checks)
- [4. Pass 2 False-Positive Filter Checklist](#4-pass-2-false-positive-filter-checklist)

## 1. Serialization, Formatters & File Data Shapes

| Rule ID | Severity | Anti-Pattern | Pass 2 Verification | Replacement |
| --- | --- | --- | --- | --- |
| Anti-Pattern | `BLOCK` | `Newtonsoft.Json` with `TypeNameHandling.All` / `Auto` / `Objects` | Confirm setting applies to deserialization paths | `System.Text.Json` source-gen + `[JsonPolymorphic]`/`[JsonDerivedType]` closed allowlist |
| Anti-Pattern | `BLOCK` | `Path.Combine(root, file.FileName)` on `IFormFile` with no size/auth/AV guard | Check if `file.FileName` is replaced with GUID/random name or strictly stripped + canonicalized | `MultipartReader` streaming + `Path.GetRandomFileName()` + `Path.GetFullPath(...).StartsWith(root + sep)` + magic-byte check |
| Anti-Pattern | `CONCERNS` | `16 MB` buffer per upload, `section.Body.Length` on non-seekable `MultipartReaderStream`, fixed filename, missing `CancellationToken` / `IsCanceled` | Inspect buffer size and stream type | `64-128 KB` pooled buffer, manual byte counter, random quarantine name, full `CancellationToken` |
| Anti-Pattern | `BLOCK` | Raw string interpolation in `VcardOutputFormatter` / CSV export (`AppendLine`) | Verify whether `\r`/`\n` and CSV formula prefixes (`=`, `+`, `-`, `@`) are escaped | Strip/escape CRLF/control chars and neutralize formula-leading cells |
| Anti-Pattern | `CONCERNS` | Configuring only MVC `AddJsonOptions` while host also exposes Minimal APIs (or omitting `.NET 10` `AllowDuplicateProperties = false` / `UnmappedMemberHandling.Disallow`) | Check both `ConfigureHttpJsonOptions` and `AddJsonOptions` | Extract shared `ConfigureSharedJson(JsonSerializerOptions)` helper |

## 2. EF Core, Specifications & DapperAOT

| Rule ID | Severity | Anti-Pattern | Pass 2 Verification | Replacement |
| --- | --- | --- | --- | --- |
| Anti-Pattern | `CONCERNS` | Exposing raw EF Core entities from endpoints, omitting `AsNoTracking` on read queries, or unbounded `ids.Contains(...)` | Check if endpoint is read-only and whether `ids.Count` is clamped | `AsNoTracking`, SQL DTO `.Select(...)` / `Mapperly`, `ids.Count <= 100`, `pageSize <= 100` |
| Anti-Pattern | `BLOCK` | Capturing scoped `DbContext` in a singleton / `BackgroundService` constructor, or sharing one `DbContext` across `Task.WhenAll` | Verify whether `IDbContextFactory<T>` or `IServiceScopeFactory` is used | Register `AddDbContextFactory<T>` and `await using var db = await factory.CreateDbContextAsync(ct)` |
| Anti-Pattern | `BLOCK` | `FromSqlRaw($"SELECT... '{user}'")` or string-concatenated Dapper SQL | Distinguish `FromSql($"...")` (`FormattableString`, parameterized -- safe!) from `FromSqlRaw($"...")` (SQLi!) | Use `FromSql($"...")` or `[DapperAot]` `CommandDefinition` parameters |
| Anti-Pattern | `CONCERNS` | Loading thousands of entities into memory just to update/delete a status column | Check whether domain events or `SaveChangesInterceptor` logic must run per entity | Use `ExecuteUpdateAsync` / `ExecuteDeleteAsync` for set-based writes |
| Anti-Pattern | `CONCERNS` | Manual `BeginTransactionAsync` combined with `EnableRetryOnFailure` without `CreateExecutionStrategy` | Inspect provider retry config in DI registration | Wrap manual transactions in `db.Database.CreateExecutionStrategy().ExecuteAsync(...)` |

### Minimal Bad -> Good Diff (Original `.NET 10` Safe SQL & DTO Read)

```diff
- return await db.Products.FromSqlRaw($"SELECT * FROM products WHERE name = '{q}'").ToListAsync(ct);
+ return await db.Products
+     .AsNoTracking()
+     .Where(p => p.Name == q)
+     .Select(p => new ProductDto(p.Id, p.Name, p.Price))
+     .Take(100)
+     .ToListAsync(ct);
```

## 3. Conditional Boundary Checks

- **`MemoryPack` Binary Formatters**: Flag `BLOCK` if exposed to untrusted external clients without bounding the 4-byte collection header `length` and payload size.
- **Custom `TextOutputFormatter`**: Flag `CONCERNS` if used in Minimal-API-only apps (prefer custom `IResult`) or missing explicit escaping tests.
- **EF Core `FromSql` (`FormattableString`)**: Acceptable `[+]` for CTEs/window funcs; flag `BLOCK` if dynamic table/column names are interpolated without an explicit allowlist.

## 4. Pass 2 False-Positive Filter Checklist

- `[ ]` Confirm `FromSql($"...")` vs. `FromSqlRaw($"...")` -- NEVER misreport parameterized `FromSql` as SQLi!
- `[ ]` Confirm `PhysicalFile` / `SendFileAsync` canonicalizes paths before reporting traversal.
- `[ ]` Confirm read query is NOT intentionally updating tracked entities before flagging missing `AsNoTracking()`.
- `[ ]` Verify `AddDbContextPool` does NOT store per-request mutable tenant fields without resetting state.
