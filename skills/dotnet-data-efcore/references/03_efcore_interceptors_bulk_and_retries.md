# 03. EF Core Interceptors, Bulk Updates, Retries & Safe FromSql (.NET 8--10)

## Contents

- [Centralized Audit Stamps with `SaveChangesInterceptor`](#centralized-audit-stamps-with-savechangesinterceptor)
- [Set-Based `ExecuteUpdateAsync` / `ExecuteDeleteAsync`](#set-based-executeupdateasync--executedeleteasync)
- [Explicit Local Transactions + `EnableRetryOnFailure`](#explicit-local-transactions--enableretryonfailure)
- [Safe Interpolated `FromSql` vs. `FromSqlRaw` SQLi](#safe-interpolated-fromsql-vs-fromsqlraw-sqli)
- [Bad -> Good Diffs](#bad---good-diffs)
- [Checklist](#checklist)

Centralize cross-cutting audit stamping via `SaveChangesInterceptor`, perform
set-based mutations with `ExecuteUpdateAsync`/`ExecuteDeleteAsync`, wrap manual
transactions in execution strategies when retries are enabled, and keep every
raw SQL call strictly parameterized.

## Centralized Audit Stamps with `SaveChangesInterceptor`

Inject `TimeProvider` so audit timestamps remain deterministic in unit and
integration tests.

```csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

internal interface IAuditable
{
    DateTimeOffset CreatedAt { get; set; }
    DateTimeOffset UpdatedAt { get; set; }
}

internal sealed class AuditInterceptor(TimeProvider clock) : SaveChangesInterceptor
{
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not { } db)
            return base.SavingChangesAsync(eventData, result, cancellationToken);

        var now = clock.GetUtcNow();
        foreach (var entry in db.ChangeTracker.Entries<IAuditable>())
        {
            if (entry.State == EntityState.Added)
                entry.Entity.CreatedAt = now;
            if (entry.State is EntityState.Added or EntityState.Modified)
                entry.Entity.UpdatedAt = now;
        }

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }
}
```

Register once via `options.AddInterceptors(sp.GetRequiredService<AuditInterceptor>())`.

## Set-Based `ExecuteUpdateAsync` / `ExecuteDeleteAsync`

Do not materialize thousands of entities just to toggle a status column or purge
expired rows. Set-based commands emit one SQL statement with zero tracking RAM.

```csharp
var now = clock.GetUtcNow();
int updated = await db.Orders
    .Where(o => o.Status == OrderStatus.Pending && o.CreatedAt < cutoff)
    .ExecuteUpdateAsync(s => s
        .SetProperty(o => o.Status, OrderStatus.Expired)
        .SetProperty(o => o.UpdatedAt, now),
        ct);
```

**Runtime traps**:
- `ExecuteUpdateAsync` and `ExecuteDeleteAsync` **bypass** the change tracker
  AND `SaveChangesInterceptor` -- always set `UpdatedAt` explicitly inside
  `SetProperty(...)`.
- On very large tables (hundreds of thousands to millions of rows), chunk work
  by ordered batch (`Take(1000)`) in a loop to avoid lock escalation and
  replication lag.
- Always dry-run matching row counts with a read-only `COUNT(*)` before running
  destructive bulk deletes against staging/production data.

## Explicit Local Transactions + `EnableRetryOnFailure`

Keep Unit of Work transactions strictly local to **one database** (for example,
updating an aggregate row and appending an outbox row atomically). Never hold a
DB transaction open across external HTTP, gRPC, or broker calls.

When `EnableRetryOnFailure` is configured on the provider, **every manual
transaction must execute inside `CreateExecutionStrategy().ExecuteAsync(...)`**.

```csharp
var strategy = db.Database.CreateExecutionStrategy();
await strategy.ExecuteAsync(async () =>
{
    await using var tx = await db.Database.BeginTransactionAsync(ct);
    order.MarkPaid(clock.GetUtcNow());
    db.OutboxMessages.Add(new OutboxMessage
    {
        Type = nameof(OrderPaid),
        PayloadJson = payloadJson
    });
    await db.SaveChangesAsync(ct);
    await tx.CommitAsync(ct);
});
```

## Safe Interpolated `FromSql` vs. `FromSqlRaw` SQLi

When CTEs, window functions, or full-text queries exceed LINQ, use
`FromSql($"...")`. It accepts `FormattableString` and emits `@p0`, `@p1` SQL
parameters automatically. **Never** pass an interpolated string to
`FromSqlRaw($"...")` -- C# compiles it into a raw concatenated `string` causing
critical SQL injection.

```csharp
// SAFE: FormattableString parameterizes tenantId and minTotal as SQL parameters.
var rows = await db.Orders
    .FromSql($"SELECT * FROM orders WHERE tenant_id = {tenantId} AND total >= {minTotal}")
    .AsNoTracking()
    .Select(o => new OrderSummaryDto(o.Id, o.Total, o.Status))
    .ToListAsync(ct);

// Dynamic sort column: SQL parameters cannot bind identifiers -- allowlist via switch.
var orderColumn = sortKey switch
{
    "total" => "total",
    "created" => "created_at",
    _ => throw new ArgumentOutOfRangeException(nameof(sortKey))
};
```

## Bad -> Good Diffs

```diff
- var stale = await db.Orders.Where(o => o.CreatedAt < cutoff).ToListAsync(ct);
- foreach (var o in stale) o.Status = OrderStatus.Expired;
- await db.SaveChangesAsync(ct);
+ var now = clock.GetUtcNow();
+ await db.Orders.Where(o => o.CreatedAt < cutoff)
+     .ExecuteUpdateAsync(s => s
+         .SetProperty(o => o.Status, OrderStatus.Expired)
+         .SetProperty(o => o.UpdatedAt, now), ct);
```

```diff
- await using var tx = await db.Database.BeginTransactionAsync(ct); // Fails with retry!
+ await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
+ {
+     await using var tx = await db.Database.BeginTransactionAsync(ct);
+     await db.SaveChangesAsync(ct);
+     await tx.CommitAsync(ct);
+ });
```

```diff
- db.Orders.FromSqlRaw($"SELECT * FROM orders WHERE customer_email = '{email}'");
+ db.Orders.FromSql($"SELECT * FROM orders WHERE customer_email = {email}").AsNoTracking();
```

## Checklist

- [ ] `SaveChangesInterceptor` injects `TimeProvider` and is registered via DI.
- [ ] `ExecuteUpdateAsync` explicitly stamps `UpdatedAt` (interceptor does not run).
- [ ] Manual transactions execute inside `CreateExecutionStrategy.ExecuteAsync(...)` and make zero external network calls.
- [ ] Zero `FromSqlRaw($"...")` or `ExecuteSqlRaw($"...")` calls exist anywhere.
- [ ] Dynamic SQL identifiers map through exhaustive `switch` allowlists.
