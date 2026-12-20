# EF Core, Repositories, Specifications & DapperAOT

- **Domain**: `data-and-serialization`
- **Target Scope**: `.NET 8.0` / `.NET 9.0` / `.NET 10.0` (Max `.NET 10` cap)
- **Side**: ASP.NET Core Server + Background Workers
- **Justification Rubric**: [5-Pillar Methodology](../../methodology.md)
- **Primary Evidence**: `INV-005/02`, `INV-007/01`

## 1. Context & When to Apply

Apply this guide when choosing data-access lifetimes, query abstractions, bulk write strategies, and Native AOT SQL paths in ASP.NET Core services and background workers.

- **Standard OLTP Writes & Aggregates**: EF Core (`AddDbContext` / `AddDbContextPool`) with explicit Unit of Work boundaries and `ExecuteUpdateAsync` / `ExecuteDeleteAsync` for set-based mutations.
- **Reusable Query Composition**: `ardalis/Specification` to encapsulate filtering, paging, and DTO projections without leaking `IQueryable<T>` across layers.
- **Hot-Path Reads & Native AOT Services**: `DapperLib/DapperAOT` (`[DapperAot]`) source-generated parameterized SQL instead of reflection-heavy micro-ORMs.

## 2. Decision & Justification Matrix (`[+]` vs. `[ ]` vs. `[-]`)

| ID | Status | Pattern / Practice | Correctness | Security | Perf / Memory | Maintainability / AOT | Ops / Licensing |
| --- | --- | --- | --- | --- | --- | --- | --- |
| BP-01 | `[+]` | `AddDbContext` / `AddDbContextPool` / `AddDbContextFactory` Lifetimes | Prevents cross-thread state corruption | Avoids tenant-state bleed in pooled contexts | Pooling reuses context shells cheaply | Explicit factory for `BackgroundService` | Fewer `InvalidOperationException` outages |
| BP-02 | `[+]` | `AsNoTracking()` + SQL DTO Projection (`Select` / `Mapperly`) | Never mutates stale read snapshots | Blocks over-exposure & mass assignment | Fetches only needed columns; zero tracker alloc | Compile-time mapping (`Mapperly`) | Lower DB I/O & egress cost |
| BP-03 | `[+]` | `SaveChangesInterceptor`, `ExecuteUpdateAsync` & `EnableRetryOnFailure` | Atomic audit stamps & transient retry | Server-side parameterized SQL | Zero entity load for bulk updates | Single cross-cutting audit hook | Resilient cloud DB failover |
| BP-04 | `[+]` | `ardalis/Specification` + Read/Write Repository Separation | Encapsulates filter/paging invariants | Enforces tenant & max-page caps in one place | Translates cleanly to SQL | MIT, unit-testable specs | Prevents ad-hoc duplicate queries |
| BP-05 | `[+]` | `DapperLib/DapperAOT` Compile-Time Parameterized SQL | Compile-time SQL/param diagnostics | Parameterized queries block SQLi | Zero runtime IL emit / reflection | Apache-2.0, Native AOT ready | Lower cold-start memory |
| CP-01 | `[ ]` | `OrderingContext` Unit of Work & Explicit Transactions | Atomic multi-aggregate + outbox commits | Guards invariant checks under isolation | Holds DB locks longer if misused | Keep transactions short & local | Avoid distributed 2PC across services |
| CP-02 | `[ ]` | EF Core `FromSql` Interpolated Raw SQL | Strict `FormattableString` parameterization | Safe ONLY with `FromSql` (never `FromSqlRaw` + `$""`) | Unlocks window funcs/CTEs | Tied to DB dialect | Review every raw SQL query |
| AP-01 | `[-]` | Exposing Raw EF Entities & Unbounded `ids.Contains(...)` (`eShop`) | Navigation cycles / schema coupling | Mass assignment & huge `IN (...)` DoS | Tracks read-only entities needlessly | Fragile API contracts | DB CPU spikes |
| AP-02 | `[-]` | Injecting Scoped `DbContext` into Singletons or `Task.WhenAll` | Race conditions & disposed contexts | Potential cross-request data leak | Memory leaks if never disposed | Intermittent prod crashes | High MTTR debugging |
| AP-03 | `[-]` | String-Interpolated `FromSqlRaw($"...")` / Unparameterized SQL | Runtime syntax errors on quotes | **Critical SQL Injection (SQLi)** | Defeats SQL plan cache | Fails static analyzers | Security blocker |

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### BP-01: `[+]` `AddDbContext` / `AddDbContextPool` / `AddDbContextFactory` Lifetimes

- **Why Best Practice**: `DbContext` is **not** thread-safe (`INV-005/02` P05). Use scoped `AddDbContext` for normal HTTP requests, `AddDbContextPool` when per-request context initialization is hot and no scoped state is stored on the context, and `IDbContextFactory<T>` inside `BackgroundService`, Blazor Server, or parallel tasks so each unit of work owns and disposes its own instance.
- **Why Not Alternatives**: Sharing one `DbContext` across `Task.WhenAll` throws concurrency exceptions or silently corrupts change-tracker state; capturing a scoped `DbContext` in a singleton leaks connections.

```csharp
// Scoped pooled DbContext for HTTP requests (keep context stateless per request!)
builder.Services.AddDbContextPool<AppDbContext>(options =>
    options.UseNpgsql(connString, npgsql =>
        npgsql.EnableRetryOnFailure(maxRetryCount: 3)));

// Dedicated factory for BackgroundService / parallel work
builder.Services.AddDbContextFactory<AppDbContext>(options =>
    options.UseNpgsql(connString));

await using var db = await contextFactory.CreateDbContextAsync(ct);
```

### BP-02: `[+]` `AsNoTracking()` + SQL DTO Projection (`Select` / `Mapperly`)

- **Why Best Practice**: Projecting directly to record DTOs inside `.Select(...)` (or via compile-time `Mapperly` `IQueryable` projections) paired with `.AsNoTracking()` fetches only required columns, skips change-tracker snapshot allocations, and eliminates mass-assignment and accidental sensitive-column exposure (`INV-005/02` P06). Always pair batch `ids.Contains(...)` queries with a strict `ids.Length` limit and explicit paging.
- **Why Not Alternatives**: Loading full entity graphs and serializing them leaks internal fields (`PasswordHash`, audit columns), wastes memory tracking read-only rows, and causes circular JSON serialization failures.

```csharp
public async Task<IReadOnlyList<ProductDto>> GetBatchAsync(
    IReadOnlyCollection<ProductId> ids, CancellationToken ct)
{
    if (ids.Count is 0 or > 100)
        throw new ArgumentOutOfRangeException(nameof(ids), "Batch size must be 1..100.");

    return await db.Products
        .AsNoTracking()
        .Where(p => ids.Contains(p.Id))
        .Select(p => new ProductDto(p.Id, p.Name, p.Price))
        .ToListAsync(ct);
}
```

### BP-03: `[+]` `SaveChangesInterceptor`, `ExecuteUpdateAsync` & `EnableRetryOnFailure`

- **Why Best Practice**: `SaveChangesInterceptor` centralizes audit metadata (`UpdatedAt`, `TenantId`) across every write path, `ExecuteUpdateAsync` / `ExecuteDeleteAsync` execute set-based SQL without materializing rows into memory, and `EnableRetryOnFailure` handles transient cloud DB blips when wrapped in `CreateExecutionStrategy()` for manual transactions (`INV-005/02` P07).
- **Why Not Alternatives**: Fetching 10,000 entities into memory just to flip a boolean wastes GC/DB round-trips; scattering audit stamps across controllers invites forgotten fields.

```csharp
public sealed class AuditInterceptor(TimeProvider clock) : SaveChangesInterceptor
{
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        foreach (var entry in eventData.Context!.ChangeTracker.Entries<IAuditable>())
        {
            if (entry.State == EntityState.Added) entry.Entity.CreatedAt = now;
            if (entry.State is EntityState.Added or EntityState.Modified) entry.Entity.UpdatedAt = now;
        }
        return base.SavingChangesAsync(eventData, result, ct);
    }
}

// Set-based bulk update -- zero entity materialization.
await db.Orders
    .Where(o => o.Status == OrderStatus.Pending && o.CreatedAt < cutoff)
    .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, OrderStatus.Expired), ct);
```

### BP-04: `[+]` `ardalis/Specification` + Read/Write Repository Separation

- **Why Best Practice**: `ardalis/Specification` (`INV-005/02` P08) separates read queries (`IReadRepositoryBase<T>`) from mutating operations (`IRepositoryBase<T>`), centralizing `Where`, `OrderBy`, `Skip`/`Take`, `AsNoTracking`, and `Select` projections in cohesive, unit-testable specification classes while keeping tenant filters impossible to forget.
- **Why Not Alternatives**: Hand-rolled generic repositories with `GetAll()` leak entire tables; exposing raw `DbSet<T>` everywhere duplicates security predicates (`Where(x => x.TenantId == current)`).

```csharp
public sealed class ActiveTenantOrdersSpec : Specification<Order, OrderSummaryDto>
{
    public ActiveTenantOrdersSpec(TenantId tenantId, int page, int pageSize)
    {
        var clampedSize = Math.Clamp(pageSize, 1, 100);
        Query.AsNoTracking()
             .Where(o => o.TenantId == tenantId && o.Status != OrderStatus.Cancelled)
             .OrderByDescending(o => o.CreatedAt)
             .Skip(Math.Max(0, page - 1) * clampedSize)
             .Take(clampedSize)
             .Select(o => new OrderSummaryDto(o.Id, o.Total, o.Status));
    }
}
```

### BP-05: `[+]` `DapperLib/DapperAOT` Compile-Time Parameterized SQL

- **Why Best Practice**: `[DapperAot]` (`INV-005/02` P09) replaces classic Dapper's runtime IL emit with Roslyn compile-time interceptors that emit direct `DbCommand` / `DbDataReader` code -- giving Native AOT compatibility, faster cold starts, compile-time SQL/parameter analyzers, and zero reflection.
- **Why Not Alternatives**: Classic Dapper emits dynamic IL per query shape (blocked under Native AOT and slower startup); hand-written `DbDataReader` loops are verbose and error-prone.

```csharp
[DapperAot]
public sealed class InvoiceQueries(DbConnection connection)
{
    public Task<InvoiceSummary?> GetByIdAsync(Guid tenantId, Guid invoiceId, CancellationToken ct)
        => connection.QuerySingleOrDefaultAsync<InvoiceSummary>(
            new CommandDefinition(
                "SELECT id, total, status FROM invoices WHERE tenant_id = @tenantId AND id = @invoiceId",
                new { tenantId, invoiceId },
                cancellationToken: ct));
}
```

### CP-01: `[ ]` `OrderingContext` Unit of Work & Explicit Transactions

- **Apply Only When**: Updating multiple tables/aggregates atomically (e.g., domain row + transactional outbox row) inside a single database.
- **Do NOT Apply When**: Holding transactions open across external HTTP/gRPC calls or trying to span multiple databases with distributed locks.
- **Why Conditional**: `OrderingContext` (`INV-005/02` P10) demonstrates clean transaction boundaries, but pairing explicit transactions with `EnableRetryOnFailure()` requires wrapping the entire unit of work in `db.Database.CreateExecutionStrategy().ExecuteAsync(...)`.

### CP-02: `[ ]` EF Core `FromSql` Interpolated Raw SQL

- **Apply Only When**: Expressing DB-specific SQL features (CTEs, window functions, full-text search) that LINQ cannot translate cleanly.
- **Do NOT Apply When**: Standard filtering/joining suffices or dynamic column/table names are built from user input (allowlist identifiers explicitly).
- **Why Conditional**: `FromSql($"... {param}")` accepts `FormattableString` and automatically emits `@p0` SQL parameters (`INV-005/02` P10); never substitute `FromSqlRaw($"...")`.

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### AP-01: `[-]` Exposing Raw EF Entities & Unbounded `ids.Contains(...)` (`eShop` Critique)

- **What It Looks Like**: `dotnet/eShop` `CatalogApi.cs` (`INV-005/02` P06) returns `CatalogItem` entities directly, omits `AsNoTracking()` on read queries, and passes caller-supplied `ids` straight to `ids.Contains(...)` without a batch cap.
- **Why It Is a Bad Practice**: Leaks schema/navigation properties, enables mass assignment on writes, wastes change-tracker RAM on reads, and allows huge `IN (...)` clauses to degrade DB CPU/memory.
- **Replace With**: BP-02 (`AsNoTracking()`, explicit DTO projection, `ids.Count <= 100` cap, and `Mapperly` for request-to-entity mapping).

### AP-02: `[-]` Injecting Scoped `DbContext` into Singletons or `Task.WhenAll`

- **What It Looks Like**: Running `await Task.WhenAll(repoA.GetAsync(id), repoB.GetAsync(id))` against the same scoped `DbContext`, or capturing a scoped `DbContext` inside a `BackgroundService` constructor.
- **Why It Is a Bad Practice**: `DbContext` is single-threaded; concurrent calls throw `InvalidOperationException` or corrupt internal buffers.
- **Replace With**: BP-01 (`IDbContextFactory<T>` with `await using` per concurrent operation or sequential awaits).

### AP-03: `[-]` String-Interpolated `FromSqlRaw($"...")` / Concatenated SQL

- **What It Looks Like**: Calling `db.Users.FromSqlRaw($"SELECT * FROM users WHERE name = '{name}'")` or `connection.Query($"... {input}")` using plain string interpolation.
- **Why It Is a Bad Practice**: **Critical SQL Injection** vulnerability enabling arbitrary data theft/destruction and bypassing query-plan caching.
- **Replace With**: CP-02 (`FromSql` `FormattableString`) or BP-05 (`DapperAOT` parameterized `CommandDefinition`).

## 5. Production Hardening & Review Checklist

- `[ ]` Verify every read query uses `AsNoTracking()` and projects directly to DTOs (never return raw EF entities).
- `[ ]` Cap all batch `IN (...)` / `Contains(...)` filters and enforce `pageSize <= 100` on list endpoints.
- `[ ]` Never share a `DbContext` across `Task.WhenAll` or capture scoped `DbContext` inside singletons.
- `[ ]` Use `IDbContextFactory<T>` with `await using` inside `BackgroundService` loops.
- `[ ]` Wrap manual transactions with `CreateExecutionStrategy().ExecuteAsync(...)` when `EnableRetryOnFailure` is enabled.
- `[ ]` Use `FromSql` (interpolated `FormattableString`) or `[DapperAot]` parameters -- ban `FromSqlRaw($"...")`.
- `[ ]` Enforce tenant filters globally (`HasQueryFilter`) or via mandatory `Specification<T>` constructors.
- `[ ]` Use `Vogen` value converters (`INV-007/01` P02) to prevent swapped primitive IDs.

## 6. Source Citations

- `INV-005/02`: INV-005/02: Serializers, Deserializers & EF Core Mapping
- `INV-007/01`: INV-007/01: Framework Enablers Catalog
