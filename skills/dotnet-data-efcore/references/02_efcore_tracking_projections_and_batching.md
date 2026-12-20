# 02. EF Core Tracking, Projections, Batching & Compiled Queries (.NET 8--10)

Every read query should skip unnecessary change-tracker snapshots, select only
required columns into immutable DTOs, and bound collection parameters and result
counts.

## `AsNoTracking` vs. `AsNoTrackingWithIdentityResolution`

| Mode | Change Tracker | Shared Reference Graph | Best Fit |
| --- | --- | --- | --- |
| `AsNoTracking` | Disabled | Duplicate instances created for repeated parent rows | Flat DTO projections (`.Select(...)`) -- fastest and lowest RAM |
| `AsNoTrackingWithIdentityResolution` | Disabled | Deduplicates repeated entities per query via temporary map | Read-only graphs with `.Include(...)` of shared parents/tags |
| Default tracked | Enabled | Full identity map + property snapshot | Command handlers that mutate loaded aggregates and call `SaveChangesAsync` |

## Direct SQL DTO Projection & Batch Caps

Project directly in SQL to avoid leaking navigation cycles, sensitive columns
(hashes, secrets, internal notes), or enabling accidental mass assignment.
Always validate caller-supplied `IN (...)` batch collections.

```csharp
internal sealed record OrderSummaryDto(Guid Id, decimal Total, OrderStatus Status);

internal sealed class OrderReadQueries(AppDbContext db)
{
    public async Task<IReadOnlyList<OrderSummaryDto>> GetBatchAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> batchIds,
        CancellationToken ct)
    {
        if (batchIds.Count is 0 or > 100)
            throw new ArgumentOutOfRangeException(nameof(batchIds), "Batch size must be 1..100.");

        return await db.Orders
            .AsNoTracking()
            .Where(o => o.TenantId == tenantId && batchIds.Contains(o.Id))
            .Select(o => new OrderSummaryDto(o.Id, o.Total, o.Status))
            .ToListAsync(ct);
    }
}
```

For large object graphs where identity deduplication matters:

```csharp
var orders = await db.Orders
    .AsNoTrackingWithIdentityResolution()
    .Include(o => o.Customer)
    .Where(o => o.TenantId == tenantId && o.Status == OrderStatus.Open)
    .OrderByDescending(o => o.CreatedAt)
    .ThenBy(o => o.Id)
    .Take(50)
    .ToListAsync(ct);
```

## Cartesian Explosion & `AsSplitQuery`

Chaining multiple collection `.Include(...)` calls produces a SQL Cartesian
product (`Orders x Lines x Shipments`). Mitigate by:

1. Preferring targeted `.Select(...)` DTO projections when only summary fields
   are needed.
2. Adding `.AsSplitQuery()` when full collection graphs must be materialized.
   Note: split queries execute multiple SQL round-trips; wrap in a consistent
   isolation level (`RepeatableRead` / `Snapshot`) if concurrent writes cannot
   be tolerated between statements.

## Compiled Queries (`EF.CompileAsyncQuery`)

For ultra-hot, fixed-shape read queries executed thousands of times per second
(where LINQ expression tree hashing becomes measurable CPU overhead):

```csharp
internal static class CompiledOrderQueries
{
    public static readonly Func<AppDbContext, Guid, Guid, CancellationToken, Task<OrderSummaryDto?>>
        GetById = EF.CompileAsyncQuery(
            (AppDbContext db, Guid tenantId, Guid orderId, CancellationToken _) =>
                db.Orders
                    .AsNoTracking()
                    .Where(o => o.TenantId == tenantId && o.Id == orderId)
                    .Select(o => new OrderSummaryDto(o.Id, o.Total, o.Status))
                    .FirstOrDefault());
}
```

Use `EF.CompileAsyncQuery` selectively after profiling -- standard projections
are already cached by query shape.

## Value Converters & Strongly Typed IDs

Bind strongly typed domain IDs (such as `Vogen` structs) using compile-time
generated EF Core `ValueConverter`s configured once in `ConfigureConventions`
or `OnModelCreating`. Never put non-deterministic or lossy logic inside value
converters, and verify generated SQL keeps index seeks intact.

```csharp
protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
{
    configurationBuilder.Properties<OrderId>().HaveConversion<OrderId.EfCoreValueConverter>();
}
```

## Bad -> Good Diff: Raw Entities & Unbounded `Contains`

```diff
- return await db.CatalogItems.Where(i => ids.Contains(i.Id)).ToListAsync(ct);
+ if (batchIds.Count is 0 or > 100)
+     throw new ArgumentOutOfRangeException(nameof(batchIds), "Max 100 IDs.");
+ return await db.CatalogItems
+     .AsNoTracking()
+     .Where(i => batchIds.Contains(i.Id))
+     .Select(i => new CatalogItemDto(i.Id, i.Name, i.Price))
+     .ToListAsync(ct);
```

## Checklist

- [ ] Every read query applies `AsNoTracking` (or `AsNoTrackingWithIdentityResolution` for shared graphs).
- [ ] Zero raw EF Core entity types returned directly from HTTP/GraphQL endpoints.
- [ ] Every caller-supplied `Contains(...)` batch filter clamps count (`1..100`).
- [ ] Multiple collection `Include` calls use `.AsSplitQuery()` or flat DTO `.Select(...)`.
- [ ] List queries use deterministic `OrderBy` + unique tie-breaker (`ThenBy(x => x.Id)`).
