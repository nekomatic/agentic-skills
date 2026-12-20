# 02. Minimal APIs: MapGroup, Routing & LinkGenerator (.NET 8--10)

## Contents

- [1. Cohesive `MapGroup` with Fail-Closed Defaults](#1-cohesive-mapgroup-with-fail-closed-defaults)
- [2. Static Handlers & `LinkGenerator.GetPathByName`](#2-static-handlers--linkgeneratorgetpathbyname)
- [3. Route Constraints, Pagination Clamping & Batch Caps](#3-route-constraints-pagination-clamping--batch-caps)
- [4. Custom Query Binding via `IParsable<T>`](#4-custom-query-binding-via-iparsablet)
- [5. Bad -> Good Diff: Closure State & Open Group](#5-bad---good-diff-closure-state--open-group)
- [Checklist](#checklist)

Structure Minimal APIs using cohesive `RouteGroupBuilder` extensions, `static`
handlers, strict route constraints, `LinkGenerator` canonical URLs, and hard
pagination/batch limits.

## 1. Cohesive `MapGroup` with Fail-Closed Defaults

Attach tags, authorization, and rate-limiting policies once at the group level
so every route added later inherits the security posture automatically. Pair
with a global `AuthorizationOptions.FallbackPolicy` so forgotten endpoints fail
closed.

```csharp
internal static class OrdersEndpoints
{
    internal static RouteGroupBuilder MapOrdersApi(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/orders")
            .WithTags("Orders")
            .RequireAuthorization("OrdersAccess")
            .RequireRateLimiting("PerUser");

        group.MapGet("/", ListAsync).WithName("ListOrders");
        group.MapGet("/{id:int:min(1)}", GetByIdAsync).WithName("GetOrderById");
        group.MapGet("/by-ids", GetBatchAsync).WithName("GetOrdersByIds");
        group.MapPost("/", CreateAsync).WithName("CreateOrder");
        return group;
    }
}
```

## 2. Static Handlers & `LinkGenerator.GetPathByName`

Make handlers `static` so closures cannot capture mutable startup or request
state across concurrent calls. Build `Location` headers with `LinkGenerator`
instead of fragile string concatenation.

```csharp
private static async Task<Created<OrderDto>> CreateAsync(
    CreateOrderRequest request,
    IOrderStore store,
    LinkGenerator links,
    HttpContext http,
    CancellationToken ct)
{
    var created = await store.CreateAsync(request, ct);
    var location = links.GetPathByName(http, "GetOrderById", new { id = created.Id })
        ?? $"/api/orders/{created.Id}";
    return TypedResults.Created(location, created);
}

private static async Task<Results<Ok<OrderDto>, NotFound>> GetByIdAsync(
    int id,
    IOrderStore store,
    CancellationToken ct)
{
    var order = await store.FindOwnedAsync(id, ct);
    return order is null ? TypedResults.NotFound() : TypedResults.Ok(order);
}
```

## 3. Route Constraints, Pagination Clamping & Batch Caps

Route constraints (`{id:int:min(1)}`, `{slug:minlength(2):maxlength(64)}`)
reject malformed segments with `404` before handler code or database queries
execute. Always clamp `pageSize` and cap batch query arrays (`ids[]`).

```csharp
private static async Task<Results<Ok<PagedResult<OrderDto>>, BadRequest<ProblemDetails>>> ListAsync(
    IOrderStore store,
    int page = 1,
    int pageSize = 25,
    CancellationToken ct = default)
{
    if (page < 1)
    {
        return TypedResults.BadRequest(new ProblemDetails
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Query parameter 'page' must be >= 1."
        });
    }

    var safeSize = Math.Clamp(pageSize, 1, 100);
    return TypedResults.Ok(await store.ListOwnedAsync(page, safeSize, ct));
}

private static async Task<Results<Ok<IReadOnlyList<OrderDto>>, BadRequest<ProblemDetails>>> GetBatchAsync(
    int[] ids,
    IOrderStore store,
    CancellationToken ct)
{
    const int MaxBatchSize = 100;
    if (ids.Length is 0 or > MaxBatchSize)
    {
        return TypedResults.BadRequest(new ProblemDetails
        {
            Status = StatusCodes.Status400BadRequest,
            Title = $"Supply between 1 and {MaxBatchSize} IDs."
        });
    }

    return TypedResults.Ok(await store.GetOwnedByIdsAsync(ids, ct));
}
```

Note: `CreateSlimBuilder` omits regex route constraints (`{slug:regex(...)}`)
to remain trim-safe. Validate regex patterns inside handlers using
`[GeneratedRegex]` instead.

## 4. Custom Query Binding via `IParsable<T>`

Implement `IParsable<T>` for compact, strongly typed query tokens with strict
field allowlists (prevents dynamic `OrderBy` injection):

```csharp
internal readonly record struct SortSpec(string Field, bool Descending) : IParsable<SortSpec>
{
    public static SortSpec Parse(string s, IFormatProvider? provider) =>
        TryParse(s, provider, out var parsed)
            ? parsed
            : throw new FormatException("Invalid sort specification.");

    public static bool TryParse(string? s, IFormatProvider? provider, out SortSpec result)
    {
        result = default;
        if (string.IsNullOrWhiteSpace(s))
        {
            return false;
        }

        var desc = s.StartsWith('-');
        var field = desc ? s[1..] : s;
        if (field is not ("created" or "name" or "total"))
        {
            return false;
        }

        result = new SortSpec(field, desc);
        return true;
    }
}
```

## 5. Bad -> Good Diff: Closure State & Open Group

```diff
- var hits = 0; // Concurrent data race!
- var group = app.MapGroup("/api/orders"); // Anonymous write surface!
- group.MapPost("/", async (CreateOrderRequest r, IOrderStore s) => {
-     hits++;
-     return Results.Created("/api/orders/" + (await s.CreateAsync(r)).Id, r);
- });
+ var group = app.MapGroup("/api/orders").RequireAuthorization("OrdersAccess");
+ group.MapPost("/", CreateAsync); // static handler + LinkGenerator + CancellationToken
```

## Checklist

- `[ ]` Every route group sets `.RequireAuthorization(...)` or inherits a fail-closed `FallbackPolicy`.
- `[ ]` Handlers are `static` and forward `CancellationToken` to every async call.
- `[ ]` `pageSize` is clamped (`<= 100`) and batch `ids[]` arrays reject `0` or `> 100` entries.
- `[ ]` `Location` headers use `LinkGenerator.GetPathByName` with unique `.WithName(...)` route names.
- `[ ]` Sort fields and filter keys validate against explicit allowlists.
