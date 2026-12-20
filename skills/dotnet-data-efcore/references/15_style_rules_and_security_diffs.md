# 15. Normative Style Rules & Security Diffs (.NET 8--10)

## Contents

- [Normative Rules (RFC 2119)](#normative-rules-rfc-2119)
- [Positive Replacement Table](#positive-replacement-table)
- [Consolidated Bad-to-Good Security Diffs](#consolidated-bad-to-good-security-diffs)
- [Security Verification Tests](#security-verification-tests)

## Normative Rules (RFC 2119)

1. Read queries **MUST** call `AsNoTracking` (or `WithIdentityResolution` for
   shared graphs) and project directly to immutable DTOs.
2. Batch `Contains(...)` filters and list `pageSize` values **MUST** enforce
   explicit upper bounds (for example, `1..100`).
3. Background workers, DataLoaders, and parallel `Task.WhenAll` branches
   **MUST** use `IDbContextFactory<T>` with `await using`.
4. Manual transactions paired with `EnableRetryOnFailure` **MUST** execute
   inside `CreateExecutionStrategy().ExecuteAsync(...)`.
5. Raw SQL **MUST** use EF `FromSql($"...")` (`FormattableString`) or
   `[DapperAot]` parameterized `CommandDefinition` -- **MUST NOT** use
   `FromSqlRaw($"...")` or string concatenation.
6. Minimal APIs and MVC **MUST** share one `ConfigureSharedJson` helper with
   `JsonSerializerContext`, `MaxDepth = 32`, `UnmappedMemberHandling.Disallow`,
   and (`.NET 10`) `AllowDuplicateProperties = false`.
7. Polymorphic JSON **MUST** use closed `[JsonPolymorphic]` +
   `[JsonDerivedType]` allowlists with `FailSerialization`.
8. Applications **MUST NOT** enable `Newtonsoft.Json` `TypeNameHandling`
   (`All`, `Auto`, `Objects`, `Arrays`).
9. Custom `JsonConverter<T>` implementations **MUST** handle
   `reader.HasValueSequence` and bound decoded lengths for `.NET 10`
   `Json+PipeReader`.
10. File uploads **MUST** stream via `MultipartReader` with a `64--128 KB` pooled
    buffer, manual byte counter, `Path.GetRandomFileName`, trailing-separator
    canonical root check, and magic-byte validation.
11. Static disk downloads **SHOULD** use `TypedResults.PhysicalFile(..., enableRangeProcessing: true)`
    or `SendFileAsync`.
12. Custom text formatters (CSV/vCard) **MUST** strip/escape `\r`, `\n`, `;`,
    `\`, and neutralize leading `=`, `+`, `-`, `@`, `\t` formula prefixes.
13. `MemoryPack` internal RPC **MUST** remain inside authenticated `.NET`-to-`.NET`
    boundaries and bound body size, stream `maxItems`, and Brotli
    `maxDecompressedLength`.
14. Data access **MUST** avoid unflagged `null!`, `default!`, and `!.`
    suppressions; represent absence via typed results, `UserError`, or `[]`.
15. DTOs, inputs, payloads, and query results **MUST** be immutable
    (`sealed record`, `readonly record struct`, `required init`, `IReadOnlyList<T>`).
16. Query stores, EF configs, interceptors, specs, and formatters **MUST**
    default to `internal sealed` (reserving `public` for exported contracts).

## Positive Replacement Table

| Use This (Preferred Idiom) | Instead Of (Risky / Deprecated Form) |
| --- | --- |
| `AsNoTracking().Select(x => new Dto(...))` | Returning tracked EF entity graphs |
| `IDbContextFactory<T>` + `await using` | Scoped `DbContext` in singleton / `Task.WhenAll` |
| `FromSql($"... {p}")` / `[DapperAot]` params | String-interpolated `FromSqlRaw($"...")` |
| `switch` allowlist for `ORDER BY` / columns | Interpolating user sort column names |
| `ExecuteUpdateAsync` / `ExecuteDeleteAsync` | Loading 10k rows just to toggle a flag |
| `ConfigureSharedJson` (Minimal + MVC) | Configuring only MVC `AddJsonOptions` |
| `[JsonPolymorphic]` closed allowlist | `Newtonsoft.Json` `TypeNameHandling.All` |
| `TypeAccessor.CreateDataReader` | `FastMember` `ObjectReader` (breaks AOT) |
| `MultipartReader` + `Path.GetRandomFileName` | `Path.Combine(folder, file.FileName)` |
| `TypedResults.PhysicalFile(enableRangeProcessing: true)` | `File.ReadAllBytesAsync` into LOH |
| `Vogen` `[ValueObject<Guid>]` IDs | Swappable raw `Guid`/`int` parameters |

## Consolidated Bad-to-Good Security Diffs

### 1. `Newtonsoft.Json` `TypeNameHandling` RCE (Critical)

```diff
- var settings = new JsonSerializerSettings { TypeNameHandling = TypeNameHandling.Auto };
- var evt = JsonConvert.DeserializeObject<PaymentEvent>(untrustedJson, settings);
+ var evt = JsonSerializer.Deserialize(untrustedJson, AppJsonContext.Default.PaymentEvent);
```

### 2. SQL Injection via `FromSqlRaw($"...")` & Dynamic `ORDER BY` (Critical)

```diff
- var users = await db.Users.FromSqlRaw($"SELECT * FROM users WHERE email = '{email}'").ToListAsync(ct);
+ var users = await db.Users
+     .FromSql($"SELECT * FROM users WHERE email = {email}")
+     .AsNoTracking()
+     .Select(u => new UserDto(u.Id, u.DisplayName))
+     .ToListAsync(ct);
```

```diff
- var sql = $"SELECT id, total FROM orders WHERE tenant_id = @tenantId ORDER BY {sortBy}";
+ var orderBy = sortBy switch { "total" => "total DESC", _ => "created_at DESC" };
+ var sql = $"SELECT id, total FROM orders WHERE tenant_id = @tenantId ORDER BY {orderBy} LIMIT @limit";
```

### 3. `IFormFile` Path Traversal & 16 MB Buffer / Non-Seekable `.Length` (Critical/High)

```diff
- var dest = Path.Combine(storageRoot, file.FileName);
- var buffer = new byte[16 * 1024 * 1024];
- if (section.Body.Length > maxBytes) return Results.StatusCode(413);
+ var root = Path.GetFullPath(storageRoot) + Path.DirectorySeparatorChar;
+ var dest = Path.GetFullPath(Path.Combine(root, Path.GetRandomFileName()));
+ if (!dest.StartsWith(root, StringComparison.Ordinal)) return TypedResults.BadRequest();
+ // Rent 64 KB from ArrayPool<byte>.Shared, return in finally, count bytes manually with ct.
```

### 4. Unsanitized vCard / CSV Injection (High)

```diff
- buffer.AppendLine($"FN:{contact.FirstName} {contact.LastName}");
+ buffer.AppendLine($"FN:{TextExportSanitizer.EscapeVcardValue(contact.FirstName)} {TextExportSanitizer.EscapeVcardValue(contact.LastName)}");
```

### 5. Scoped `DbContext` Concurrency & Missing Execution Strategy (High)

```diff
- internal sealed class SyncWorker(AppDbContext db) : BackgroundService { ... }
+ internal sealed class SyncWorker(IDbContextFactory<AppDbContext> factory) : BackgroundService
+ {
+     // Inside loop: await using var db = await factory.CreateDbContextAsync(ct);
+ }
```

```diff
- await using var tx = await db.Database.BeginTransactionAsync(ct);
+ await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
+ {
+     await using var tx = await db.Database.BeginTransactionAsync(ct);
+     await db.SaveChangesAsync(ct);
+     await tx.CommitAsync(ct);
+ });
```

### 6. Duplicate-Key Smuggling & Missing `ProblemDetails` AOT Registration (High)

```diff
- var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
+ var opts = new JsonSerializerOptions
+ {
+     PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
+     AllowDuplicateProperties = false, // .NET 10+
+     UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
+     MaxDepth = 32
+ };
+ opts.TypeInfoResolverChain.Insert(0, AppJsonContext.Default);
```

### 7. Unbounded `MemoryPack` Stream & Brotli Decompression (High)

```diff
- await foreach (var x in MemoryPackStreamingSerializer.DeserializeAsync<Item>(reader, ct: ct))
-     items.Add(x);
+ int count = 0;
+ await foreach (var x in MemoryPackStreamingSerializer.DeserializeAsync<Item>(reader, ct: ct))
+ {
+     if (++count > 10_000) throw new InvalidDataException("Too many items.");
+     Handle(x);
+ }
```

## Security Verification Tests

- [ ] Negative test rejects SQL quote payloads and invalid `sortBy` inputs.
- [ ] Negative test rejects duplicate JSON keys (`.NET 10`), unknown properties, depth `> 32`, and unknown polymorphic `kind`.
- [ ] Negative test rejects `../../` filenames, oversized uploads (`413`), and non-seekable stream assumptions.
- [ ] Negative test verifies CRLF and CSV formula payloads (`=CMD|...`) are neutralized.
- [ ] Negative test confirms oversized `MemoryPack` payloads, stream `maxItems`, and Brotli bombs abort cleanly.
