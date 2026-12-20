# 10. GraphQL: Hot Chocolate, DataLoaders & StrawberryShake (.NET 8--10)

## Contents

- [Server Setup & Security Posture](#server-setup--security-posture)
- [Queries, Cursor Paging & Restricted Filtering](#queries-cursor-paging--restricted-filtering)
- [Mutations with Typed `UserError` Payloads](#mutations-with-typed-usererror-payloads)
- [DataLoaders for N+1 Prevention (`GreenDonut`)](#dataloaders-for-n1-prevention-greendonut)
- [Subscriptions & Diagnostics](#subscriptions--diagnostics)
- [StrawberryShake Typed Clients](#strawberryshake-typed-clients)
- [GraphQL vs. REST Comparison](#graphql-vs-rest-comparison)
- [Checklist](#checklist)

## Server Setup & Security Posture

Hot Chocolate (MIT) integrates code-first GraphQL schemas with ASP.NET Core and
EF Core. Always register `AddDbContextFactory<T>` (not just scoped
`AddDbContext<T>`) because `BatchDataLoader` instances coordinate across
resolver branches and outlive individual resolver executions.

```csharp
builder.Services.AddDbContextFactory<CatalogDbContext>(options =>
    options.UseNpgsql(connectionString));

builder.Services
    .AddGraphQLServer()
    .AddAuthorization()
    .AddQueryType<Query>()
    .AddMutationType<Mutation>()
    .AddTypeExtension<ProductExtensions>()
    .AddDataLoader<CategoryBatchDataLoader>()
    .AddFiltering()
    .AddSorting()
    .AddProjections()
    .ModifyCostOptions(o => o.EnforceCostLimits = true);

app.MapGraphQL("/graphql");
```

Apply `[Authorize]` / policy attributes on resolvers rather than checking
`ClaimsPrincipal` manually inside every field, and enforce query cost/depth
limits so nested GraphQL queries cannot amplify into DB DoS.

## Queries, Cursor Paging & Restricted Filtering

Prefer cursor-based pagination (`[UsePaging]`) with a deterministic maximum page
size over offset pagination so concurrent inserts never skip or duplicate rows.
Combine `[UseProjection]` with `AsNoTracking()` so Hot Chocolate translates only
client-requested fields into SQL `SELECT` columns.

**Security trap**: never expose unrestricted `[UseFiltering]` directly on raw
EF entities with sensitive columns (`PasswordHash`, internal flags). Always
bind an explicit `FilterInputType<T>` allowlist and project to DTOs:

```csharp
internal sealed class ProductFilterType : FilterInputType<Product>
{
    protected override void Configure(IFilterInputTypeDescriptor<Product> descriptor)
    {
        descriptor.BindFieldsExplicitly();
        descriptor.Field(p => p.Name);
        descriptor.Field(p => p.Price);
        descriptor.Field(p => p.CategoryId);
    }
}
```

## Mutations with Typed `UserError` Payloads

Follow GraphQL convention by defining explicit `Input` and `Payload` records
with typed `UserError` entries for expected domain failures instead of throwing
transport-level exceptions.

```csharp
internal sealed record CreateProductInput(string Name, decimal Price, int CategoryId);
internal sealed record UserError(string Message, string Code);
internal sealed record CreateProductPayload(ProductDto? Product, IReadOnlyList<UserError> Errors);
```

## DataLoaders for N+1 Prevention (`GreenDonut`)

Batch foreign-key lookups through `BatchDataLoader<TKey, TValue>` so resolving
categories for 50 products issues one `WHERE Id IN (...)` query instead of 50
round-trips. Always create and dispose a `DbContext` via `IDbContextFactory<T>`,
apply `AsNoTracking()`, project to immutable DTOs, and forward
`CancellationToken`.

```csharp
using GreenDonut;
using Microsoft.EntityFrameworkCore;

internal sealed class CategoryBatchDataLoader(
    IDbContextFactory<CatalogDbContext> contextFactory,
    IBatchScheduler batchScheduler,
    DataLoaderOptions options)
    : BatchDataLoader<int, CategoryDto>(batchScheduler, options)
{
    protected override async Task<IReadOnlyDictionary<int, CategoryDto>> LoadBatchAsync(
        IReadOnlyList<int> keys,
        CancellationToken cancellationToken)
    {
        if (keys.Count == 0)
            return new Dictionary<int, CategoryDto>();

        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await db.Categories
            .AsNoTracking()
            .Where(c => keys.Contains(c.Id))
            .Select(c => new CategoryDto(c.Id, c.Name))
            .ToDictionaryAsync(c => c.Id, cancellationToken);
    }
}
```

Note: configure `DataLoaderOptions.MaxBatchSize` (e.g., `100`) so adversarial
queries cannot produce oversized SQL `IN (...)` clauses.

## Subscriptions & Diagnostics

- Use Hot Chocolate's `ITopicEventSender` and `ITopicEventReceiver` (backed by
  in-memory for single-node dev or Redis for multi-replica production) instead
  of hand-rolling WebSocket loops.
- Instrument slow resolvers via `IExecutionDiagnosticEvents` and log operations
  exceeding a latency budget (e.g., `500 ms`).

## StrawberryShake Typed Clients

`StrawberryShake` (MIT) generates strongly typed, DI-ready C# GraphQL clients
from `.graphql` operation documents and schema snapshots at build time:

- Pin the checked-in schema SDL and regenerate clients in CI so breaking server
  changes fail the build immediately.
- Configure `HttpClient` timeouts, resilience handlers, and authorization
  headers through `IHttpClientFactory` (never `new HttpClient()` per call).
- Request only required fields in operation documents and forward
  `CancellationToken` on every `ExecuteAsync(ct)` call.

## GraphQL vs. REST Comparison

| Feature | GraphQL (Hot Chocolate) | REST (ASP.NET Core) |
| --- | --- | --- |
| Data fetching | Client specifies exact fields | Server defines fixed DTO shape |
| Over/under-fetching | Eliminated by query shape | Mitigated via tailored DTOs or `?fields=` |
| Versioning | Additive schema evolution | URL or header versioning |
| HTTP caching | Per-field / persisted queries (complex) | Native CDN / `OutputCache` / `ETag` |
| File uploads | Multipart spec (complex) | Native `MultipartReader` streaming |
| Real-time | WebSocket subscriptions | SSE / SignalR |
| Security surface | Must enforce depth, cost, and filter allowlists | Endpoint-level policies + validation |

## Checklist

- [ ] `AddDbContextFactory<T>` registered for all DataLoaders and parallel resolvers.
- [ ] `BatchDataLoader` uses `AsNoTracking()`, DTO projection, `MaxBatchSize`, and `CancellationToken`.
- [ ] Filtering/sorting bind explicit `BindFieldsExplicitly()` allowlists (no sensitive columns).
- [ ] List fields use cursor paging (`[UsePaging]`) with bounded page sizes.
- [ ] Query depth/cost limits and `[Authorize]` policies are enforced.
- [ ] Mutations return typed `Payload` + `UserError` records for domain failures.
- [ ] Slow resolvers monitored via `IExecutionDiagnosticEvents`.
