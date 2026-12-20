# 01. EF Core Lifetimes, Pooling, Factory & Migrations (.NET 8--10)

`DbContext` is **not** thread-safe and represents a single short-lived unit of
work. Choosing the right registration pattern prevents concurrency corruption,
captive dependencies, and unnecessary allocation overhead.

## Lifetime Selection Matrix

| Registration | DI Lifetime | When to Use | Critical Constraint |
| --- | --- | --- | --- |
| `AddDbContext<T>` | Scoped | Standard HTTP requests needing scoped DI services (e.g., `ITenantAccessor`) | Single-threaded per request; never capture in singletons |
| `AddDbContextPool<T>` | Pooled per scope | High-RPS stateless HTTP requests with zero per-request fields | **Do NOT** store mutable tenant/user fields on the context |
| `AddDbContextFactory<T>` | Singleton factory | `BackgroundService`, Blazor Server, GraphQL DataLoaders, parallel `Task.WhenAll` | Caller MUST dispose via `await using var db = await factory.CreateDbContextAsync(ct)` |

## Host Registration (HTTP Pool + Worker Factory)

Register pooled contexts for HTTP requests and a factory for background workers,
DataLoaders, or parallel query branches. When using both together, keep the
`DbContext` constructor free of scoped dependencies.

```csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

internal static class DataRegistration
{
    public static IServiceCollection AddDataContexts(
        this IServiceCollection services,
        string connectionString)
    {
        services.AddDbContextPool<AppDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql =>
                npgsql.EnableRetryOnFailure(maxRetryCount: 3)));

        services.AddDbContextFactory<AppDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql =>
                npgsql.EnableRetryOnFailure(maxRetryCount: 3)));

        return services;
    }
}
```

## Safe `BackgroundService` Loop with `IDbContextFactory<T>`

Create and dispose a fresh `DbContext` on each timer tick so the change tracker
never grows unboundedly and transient connections return promptly to the pool.

```csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;

internal sealed class InvoiceSweepWorker(
    IDbContextFactory<AppDbContext> dbFactory,
    TimeProvider clock) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1), clock);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await using var db = await dbFactory.CreateDbContextAsync(stoppingToken);
            var now = clock.GetUtcNow();
            await db.Invoices
                .Where(i => i.DueAt < now && i.Status == InvoiceStatus.Open)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(i => i.Status, InvoiceStatus.Overdue)
                    .SetProperty(i => i.UpdatedAt, now),
                    stoppingToken);
        }
    }
}
```

## Concurrent Branches (`Task.WhenAll`)

Never launch two EF Core operations concurrently on one `DbContext` instance.
Acquire a separate context per branch from `IDbContextFactory<T>`:

```diff
- var a = db.Orders.CountAsync(ct);
- var b = db.Customers.CountAsync(ct);
- await Task.WhenAll(a, b); // Throws InvalidOperationException or corrupts state!
+ await using var db1 = await factory.CreateDbContextAsync(ct);
+ await using var db2 = await factory.CreateDbContextAsync(ct);
+ await Task.WhenAll(db1.Orders.CountAsync(ct), db2.Customers.CountAsync(ct));
```

## Compiled Models (`OptimizeDbContext`)

For large schemas (dozens to hundreds of entities) with cold-start pressure:

- Pre-generate the runtime model at build time using EF Core tooling
  (`dotnet ef dbcontext optimize`) and wire it via
  `options.UseModel(AppDbContextModel.Instance)`.
- **Limitations**: Compiled models do not support lazy-loading proxies or
  dynamic runtime model changes. Re-run optimization in CI whenever entity
  mappings change so the compiled model cannot drift from migrations.
- **Native AOT caveat**: Even with compiled models, Microsoft advises against
  production Native AOT deployments with EF Core. Use `Dapper.AOT` for AOT
  services.

## Migrations Overview (Expand-and-Contract)

- Prefer **expand -> dual-write/backfill -> switch reads -> contract** across
  separate deployments instead of single-step destructive DDL.
- Treat `context.Database.MigrateAsync` at multi-replica app startup as risky
  (concurrent lock contention, missing rollback control); run migrations as an
  explicit deployment step or idempotent SQL script.
- Verify migrations `up -> down -> up` against a pinned real DB engine
  (`Testcontainers`), never solely against `UseInMemoryDatabase`.
- See [16_migration_and_delivery_pipeline.md](16_migration_and_delivery_pipeline.md)
  for full stop-gates and rollback checklists.

## Checklist

- [ ] Pooled `DbContext` stores zero mutable per-request or tenant fields.
- [ ] `BackgroundService`, Blazor Server, and DataLoaders use `IDbContextFactory<T>` with `await using`.
- [ ] Zero `Task.WhenAll` branches share a single `DbContext` instance.
- [ ] Compiled models (if enabled) are regenerated in CI on model changes.
- [ ] Production schema changes run via controlled expand-and-contract deployment steps.
