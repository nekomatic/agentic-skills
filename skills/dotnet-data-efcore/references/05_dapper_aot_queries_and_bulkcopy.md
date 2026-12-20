# 05. Dapper.AOT Queries, Bulk Copy, Diagnostics & Hybrid Split (.NET 8--10)

## Contents

- [When to Use Dapper.AOT](#when-to-use-dapperaot)
- [Setup & Compile-Time Interceptors](#setup--compile-time-interceptors)
- [Parameterized `CommandDefinition` & `CancellationToken`](#parameterized-commanddefinition--cancellationtoken)
- [AOT-Safe `SqlBulkCopy` via `TypeAccessor.CreateDataReader`](#aot-safe-sqlbulkcopy-via-typeaccessorcreatedatareader)
- [Column Mapping with `[DbValue]` & Record Constructors](#column-mapping-with-dbvalue--record-constructors)
- [Analyzer Diagnostics (`DAP000`--`DAP999`)](#analyzer-diagnostics-dap000--dap999)
- [EF Core Writes + Dapper.AOT Hot Reads Hybrid](#ef-core-writes--dapperaot-hot-reads-hybrid)
- [Anti-Patterns & SQLi Diffs](#anti-patterns--sqli-diffs)
- [Checklist](#checklist)

## When to Use Dapper.AOT

`Dapper.AOT` (Apache-2.0) uses C# interceptors to redirect standard Dapper calls
into compile-time generated `DbCommand` and `DbDataReader` code: zero runtime
IL emit, zero reflection, full Native AOT compatibility, and static SQL/parameter
diagnostics.

| Option | Apply When | Do NOT Apply When | Trade-Off |
| --- | --- | --- | --- |
| `Dapper.AOT` (`[DapperAot]`) | Native AOT services, hot read queries, CTEs/window SQL | Tracking aggregate graphs with complex saves | Zero IL emit; compile-time checks |
| Classic `Dapper` (no `[DapperAot]`) | Legacy non-AOT code only | New `.NET 8--10` AOT or startup-sensitive apps | Runtime IL emit breaks trimming/AOT |
| EF Core `FromSql($"...")` | Occasional CTE inside an EF repository | Dynamic user-supplied identifiers | Auto-parameterized `FormattableString` |

## Setup & Compile-Time Interceptors

Interceptors require C# 11+ (`<LangVersion>latest</LangVersion>`):

```xml
<PropertyGroup>
  <TargetFramework>net10.0</TargetFramework>
  <LangVersion>latest</LangVersion>
  <PublishAot>true</PublishAot>
</PropertyGroup>
<ItemGroup>
  <PackageReference Include="Dapper.AOT" Version="1.0.*" />
</ItemGroup>
```

Enable at assembly/module scope (`[module: DapperAot]`) or incrementally per
query class (`[DapperAot]`). Set `<EmitCompilerGeneratedFiles>true</EmitCompilerGeneratedFiles>`
temporarily when inspecting generated interceptor code.

## Parameterized `CommandDefinition` & `CancellationToken`

Always wrap async calls in `CommandDefinition` with `cancellationToken: ct`,
explicit `commandTimeout`, explicit column lists (no `SELECT *`), tenant
parameters, and clamped `LIMIT`/`TOP`.

```csharp
using System.Data.Common;
using Dapper;

internal sealed record OrderRow(Guid Id, long TotalCents, string Status);

[DapperAot]
internal sealed class OrderReadStore(DbConnection connection)
{
    public async Task<IReadOnlyList<OrderRow>> ListRecentAsync(
        Guid tenantId,
        int limit,
        CancellationToken ct)
    {
        var safeLimit = Math.Clamp(limit, 1, 100);
        var rows = await connection.QueryAsync<OrderRow>(
            new CommandDefinition(
                commandText: """
                    SELECT id, total_cents, status
                    FROM orders
                    WHERE tenant_id = @tenantId
                    ORDER BY created_at DESC, id ASC
                    LIMIT @limit
                    """,
                parameters: new { tenantId, limit = safeLimit },
                commandTimeout: 10,
                cancellationToken: ct));
        return rows.AsList();
    }
}
```

## AOT-Safe `SqlBulkCopy` via `TypeAccessor.CreateDataReader`

Replace reflection-based `FastMember` `ObjectReader` with Dapper.AOT's
`TypeAccessor.CreateDataReader(...)`, supporting both `IEnumerable<T>` and
`IAsyncEnumerable<T>` for flat `O(batch)` streaming memory.

```csharp
using Dapper;
using Microsoft.Data.SqlClient;

internal sealed record CustomerImportRow(string CustomerNumber, string Name);

internal static class CustomerBulkWriter
{
    public static async Task<int> BulkInsertAsync(
        SqlConnection connection,
        IAsyncEnumerable<CustomerImportRow> customers,
        CancellationToken ct)
    {
        using var bulk = new SqlBulkCopy(connection)
        {
            DestinationTableName = "dbo.Customers",
            EnableStreaming = true,
            BatchSize = 5000,
            BulkCopyTimeout = 60,
            ColumnMappings =
            {
                { nameof(CustomerImportRow.CustomerNumber), nameof(CustomerImportRow.CustomerNumber) },
                { nameof(CustomerImportRow.Name), nameof(CustomerImportRow.Name) }
            }
        };

        await using var reader = TypeAccessor.CreateDataReader(
            customers,
            [nameof(CustomerImportRow.CustomerNumber), nameof(CustomerImportRow.Name)]);

        await bulk.WriteToServerAsync(reader, ct);
        return bulk.RowsCopied;
    }
}
```

Always declare explicit `ColumnMappings` and the member array -- never depend on
implicit property ordering.

## Column Mapping with `[DbValue]` & Record Constructors

Avoid mutating global `DefaultTypeMap.MatchNamesWithUnderscores`. Use
`[DbValue(Name = "...")]` for snake-case/legacy columns or explicit SQL `AS`
aliases matching immutable record constructors:

```csharp
internal sealed record LedgerEntryRow
{
    [DbValue(Name = "entry_id")]
    public required Guid EntryId { get; init; }

    [DbValue(Name = "amount_cents")]
    public required long AmountCents { get; init; }

    [DbValue(Name = "posted_utc")]
    public required DateTimeOffset PostedUtc { get; init; }
}
```

## Analyzer Diagnostics (`DAP000`--`DAP999`)

| Rule | Meaning | Action |
| --- | --- | --- |
| `DAP000` | General informational diagnostic fallback | Inspect build output for SQL/parameter hints |
| `DAP004` | Language version `< C# 11` | Set `<LangVersion>latest</LangVersion>` |
| `DAP018` | Unused parameter in anonymous object (often catches typos!) | Remove dead param or fix misspelled `@param` name |
| SQL/AOT hints | Dynamic SQL, missing `[DapperAot]`, or `dynamic` row | Use static SQL strings and concrete typed DTOs |

Promote key rules in `Directory.Build.props` once clean:

```xml
<PropertyGroup>
  <WarningsAsErrors Condition="'$(CI)' == 'true'">$(WarningsAsErrors);DAP004;DAP018</WarningsAsErrors>
</PropertyGroup>
```

## EF Core Writes + Dapper.AOT Hot Reads Hybrid

On JIT-hosted services combining EF Core writes/migrations with Dapper.AOT
reporting reads, share EF Core's connection and current transaction -- never
dispose the EF-owned `DbConnection` inside the query helper.

```csharp
DbConnection conn = db.Database.GetDbConnection();
DbTransaction? tx = db.Database.CurrentTransaction?.GetDbTransaction();
var rows = await conn.QueryAsync<DailyTotalRow>(
    new CommandDefinition(sql, new { tenantId }, transaction: tx, cancellationToken: ct));
```

If `<PublishAot>true</PublishAot>` is required, drop EF Core completely and pair
`Dapper.AOT` with external SQL migration tooling.

## Anti-Patterns & SQLi Diffs

```diff
- var sql = $"SELECT id, total FROM orders WHERE tenant_id = @tenantId ORDER BY {sortBy} {dir}";
+ var orderClause = (sortBy?.ToLowerInvariant(), dir?.ToLowerInvariant()) switch
+ {
+     ("total", "asc") => "total ASC",
+     ("total", "desc") => "total DESC",
+     ("created", "asc") => "created_at ASC",
+     _ => "created_at DESC"
+ };
+ var sql = $"SELECT id, total FROM orders WHERE tenant_id = @tenantId ORDER BY {orderClause} LIMIT @limit";
```

```diff
- using var reader = ObjectReader.Create(customers); // FastMember reflection! Breaks AOT!
+ await using var reader = TypeAccessor.CreateDataReader(
+     customers, [nameof(CustomerImportRow.CustomerNumber), nameof(CustomerImportRow.Name)]);
```

## Checklist

- [ ] `<LangVersion>latest</LangVersion>` set (zero `DAP004` warnings).
- [ ] `[DapperAot]` active on module or every query class; zero `dynamic` row types.
- [ ] Every async call uses `CommandDefinition` with `cancellationToken: ct` and explicit column list.
- [ ] All dynamic `ORDER BY` / column names map through exhaustive `switch` allowlists.
- [ ] `SqlBulkCopy` uses `TypeAccessor.CreateDataReader` with explicit `ColumnMappings`.
- [ ] Hybrid EF Core reads pass `CurrentTransaction?.GetDbTransaction()` and never dispose EF's connection.
