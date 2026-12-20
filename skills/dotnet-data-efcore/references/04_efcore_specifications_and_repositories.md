# 04. Specifications, Read/Write Repositories & Query Tags (.NET 8--10)

## Contents

- [Decision Table](#decision-table)
- [Encapsulated Specification with Tenant & Paging Guards](#encapsulated-specification-with-tenant--paging-guards)
- [Single-Result Spec & Extension Methods](#single-result-spec--extension-methods)
- [Read/Write Repository Split & Clamped Pagination](#readwrite-repository-split--clamped-pagination)
- [Custom `SpecificationEvaluator` & `QueryTagEvaluator`](#custom-specificationevaluator--querytagevaluator)
- [Global Tenant Filters & Defense-in-Depth](#global-tenant-filters--defense-in-depth)
- [Unit & Integration Testing](#unit--integration-testing)
- [Checklist](#checklist)

## Decision Table

| Option | Apply When | Do NOT Apply When | Trade-Off |
| --- | --- | --- | --- |
| `ardalis/Specification` | Domain queries need reusable filters, paging caps, tenant guards, and unit tests | Trivial one-off PK lookup or complex reporting CTE (`Dapper.AOT`) | Clean SQL translation; MIT license |
| Split `IReadRepository<T>` / `IRepository<T>` | CQRS-lite separation preventing accidental writes in query handlers | Forcing write repos onto read-only endpoints | Enforced at DI / compile boundary |
| Global `HasQueryFilter` + Spec parameter | Multi-tenant SaaS where missing a tenant predicate causes IDOR | Unreviewed `IgnoreQueryFilters` calls on admin endpoints | Defense-in-depth isolation |
| Generic `GetAll` repository | **Never** in production APIs | Any table with unbounded growth | Leaks RAM, DB CPU, and tenant rows |

## Encapsulated Specification with Tenant & Paging Guards

Embed tenant isolation, `AsNoTracking`, deterministic ordering with a unique
tie-breaker, clamped page size, and DTO projection inside the specification
constructor so callers cannot accidentally drop an invariant.

```csharp
using Ardalis.Specification;

internal sealed class ActiveTenantOrdersSpec : Specification<Order, OrderSummaryDto>
{
    public ActiveTenantOrdersSpec(Guid tenantId, int page, int pageSize)
    {
        var safePage = Math.Max(1, page);
        var clampedSize = Math.Clamp(pageSize, 1, 100);

        Query.AsNoTracking()
            .Where(o => o.TenantId == tenantId && o.Status != OrderStatus.Cancelled)
            .OrderByDescending(o => o.CreatedAt)
            .ThenBy(o => o.Id)
            .Skip((safePage - 1) * clampedSize)
            .Take(clampedSize)
            .Select(o => new OrderSummaryDto(o.Id, o.Total, o.Status));
    }
}
```

## Single-Result Spec & Extension Methods

Use `ISingleResultSpecification<T>` for by-ID lookups and compose reusable
predicates via extension methods on `ISpecificationBuilder<T>`:

```csharp
internal sealed class OrderByTenantAndIdSpec
    : Specification<Order, OrderSummaryDto>, ISingleResultSpecification<Order>
{
    public OrderByTenantAndIdSpec(Guid tenantId, Guid orderId)
    {
        Query.AsNoTracking()
            .Where(o => o.TenantId == tenantId && o.Id == orderId)
            .Select(o => new OrderSummaryDto(o.Id, o.Total, o.Status));
    }
}

internal static class OrderSpecExtensions
{
    public static ISpecificationBuilder<Order> Recent(
        this ISpecificationBuilder<Order> builder,
        DateTimeOffset sinceUtc) =>
        builder.Where(o => o.CreatedAt >= sinceUtc);
}
```

## Read/Write Repository Split & Clamped Pagination

Expose `IReadRepository<T>` to query handlers (zero mutation methods) and
`IRepository<T>` strictly to command handlers. Never leak `IQueryable<T>` across
application layers.

```csharp
using Ardalis.Specification;
using Ardalis.Specification.EntityFrameworkCore;

internal interface IReadRepository<T> : IReadRepositoryBase<T> where T : class;
internal interface IRepository<T> : IRepositoryBase<T> where T : class;

internal sealed class EfRepository<T>(AppDbContext db)
    : RepositoryBase<T>(db, AppSpecificationEvaluator.Instance),
      IReadRepository<T>,
      IRepository<T>
    where T : class;

internal sealed record PagedResponse<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount)
{
    public bool HasNext => Page * PageSize < TotalCount;
}
```

Keep the count specification filter-only (no `Skip`, `Take`, `OrderBy`, or
`Include`) so `CountAsync` produces a minimal SQL `SELECT COUNT(*)`.

```diff
- public IQueryable<Order> GetOrders() => db.Orders; // Callers forget tenant/paging/AsNoTracking!
+ public Task<List<OrderSummaryDto>> ListAsync(ActiveTenantOrdersSpec spec, CancellationToken ct)
+     => readRepo.ListAsync(spec, ct);
```

## Custom `SpecificationEvaluator` & `QueryTagEvaluator`

Attach static SQL query tags (`-- Spec: ActiveTenantOrdersSpec`) so DBAs and
slow-query telemetry trace SQL back to the exact C# specification without
leaking user input or blowing up plan caches.

```csharp
using Ardalis.Specification;
using Ardalis.Specification.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

internal sealed class QueryTagEvaluator : IEvaluator
{
    public static QueryTagEvaluator Instance { get; } = new();
    public bool IsCriteriaEvaluator => false;

    public IQueryable<T> GetQuery<T>(IQueryable<T> query, ISpecification<T> spec)
        where T : class =>
        query.TagWith($"Spec: {spec.GetType().Name}");
}

internal sealed class AppSpecificationEvaluator : SpecificationEvaluator
{
    public static AppSpecificationEvaluator Instance { get; } = new();

    private AppSpecificationEvaluator()
    {
        Evaluators.Add(QueryTagEvaluator.Instance);
    }
}
```

**Security trap**: never pass untrusted search terms or PII to `TagWith(...)`.

## Global Tenant Filters & Defense-in-Depth

Combine mandatory `tenantId` constructor arguments on specifications with EF
Core global `HasQueryFilter` on multi-tenant entities. Audit every
`IgnoreQueryFilters()` call explicitly for admin authorization and logging.

## Unit & Integration Testing

- Evaluate filter, ordering, and paging clamping quickly in-memory with
  `spec.Evaluate(sampleOrders).ToList()`.
- Verify real SQL translation, unique indexes, foreign keys, and tenant filters
  with at least one `Testcontainers` integration test against the production
  DB engine (never rely solely on `UseInMemoryDatabase`).

## Checklist

- [ ] Query handlers inject `IReadRepository<T>`, never `IRepository<T>` or raw `DbSet<T>`.
- [ ] Every list spec clamps `pageSize <= 100`, enforces `AsNoTracking`, and includes a unique `ThenBy` tie-breaker.
- [ ] `CountAsync` uses a filter-only spec (no `Skip`/`Take`/`Include`).
- [ ] `QueryTagEvaluator` emits static specification type names only (zero user input/PII).
- [ ] `AppSpecificationEvaluator.Instance` is reused as a stateless singleton.
- [ ] No generic `GetAll` repository method exists.
