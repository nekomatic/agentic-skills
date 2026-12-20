# 08. Endpoint Frameworks: WolverineFx.Http (.NET 8--10)

`WolverineFx.Http` fits services that already run Wolverine durable messaging,
Marten, or EF Core transactional outbox workflows and want HTTP handlers compiled
into static Roslyn code without reflection per request.

## 1. Host Wiring & Fail-Closed Attributes

Always call `opts.RequireAuthorizeOnAll()` inside `MapWolverineEndpoints` so
unannotated endpoints fail closed. Prefer injecting `ClaimsPrincipal` directly
for pure unit testing without mocking `HttpContext`:

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.Host.UseWolverine();
builder.Services.AddWolverineHttp();

var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();
app.MapWolverineEndpoints(opts =>
{
    opts.RequireAuthorizeOnAll();
});
app.Run();

internal static class ItemEndpoints
{
    [WolverineGet("/api/me/items")]
    public static async Task<IResult> ListMine(
        ClaimsPrincipal user, IItemReader reader, CancellationToken ct)
    {
        var subject = user.FindFirst("sub")?.Value;
        if (string.IsNullOrEmpty(subject))
        {
            return TypedResults.Unauthorized();
        }
        return TypedResults.Ok(await reader.ListForSubjectAsync(subject, ct));
    }
}
```

## 2. Compound Handlers (`LoadAsync`, `Validate`) & Ownership

Separate async I/O loading (`LoadAsync`), non-throwing validation (`Validate`
returning `ProblemDetails` or `WolverineContinue.NoProblems`), and pure domain
logic (`Post`/`Put`). Verify resource ownership from authenticated claims --
never trust spoofable headers like `x-tenant`:

```csharp
internal static class CompleteOrderEndpoint
{
    public static Task<OrderRecord?> LoadAsync(Guid id, IOrderRepository repo, CancellationToken ct) =>
        repo.FindAsync(id, ct);

    public static ProblemDetails Validate(CompleteOrderRequest req) =>
        req.Confirmed
            ? WolverineContinue.NoProblems
            : new ProblemDetails { Status = StatusCodes.Status400BadRequest, Title = "Confirmation required." };

    [Authorize("OrdersWrite")]
    [WolverinePost("/api/orders/{id:guid}/complete")]
    public static Results<Ok<OrderDto>, NotFound, Conflict<ProblemDetails>> Post(
        OrderRecord? order, ClaimsPrincipal user)
    {
        if (order is null) return TypedResults.NotFound();
        if (!string.Equals(order.OwnerSub, user.FindFirst("sub")?.Value, StringComparison.Ordinal))
        {
            return TypedResults.NotFound(); // Avoid disclosing existence across users
        }
        if (order.IsCompleted)
        {
            return TypedResults.Conflict(new ProblemDetails { Status = StatusCodes.Status409Conflict, Title = "Already completed." });
        }

        order.MarkCompleted();
        return TypedResults.Ok(new OrderDto(order.Id, order.IsCompleted));
    }
}
```

## 3. Conditional Requests (`[ConditionalRequest]`, ETag, `304`/`412`/`428`)

Annotate versioned endpoints with `[ConditionalRequest]` for automatic `ETag` /
`304 Not Modified` / `412 Precondition Failed`. Set `RequireIfMatch = true` on
destructive writes so missing `If-Match` returns `428 Precondition Required`.

## 4. Cascading Messages, Transactional Outbox & Keyed DI

Return `(response, outgoingEvent)` tuples so Wolverine commits the EF Core or
Marten transaction and outbox envelope atomically, eliminating dual-write drift:

```csharp
[Authorize("OrdersWrite")]
[WolverinePost("/api/orders")]
public static (OrderCreatedResponse, OrderPlacedEvent) Post(
    PlaceOrderRequest req, OrdersDbContext db)
{
    var order = new OrderEntity { Id = Guid.NewGuid(), Sku = req.Sku, Qty = req.Qty };
    db.Orders.Add(order);
    return (new OrderCreatedResponse(order.Id), new OrderPlacedEvent(order.Id, order.Sku));
}
```

Pair with `UseEntityFrameworkCoreTransactions()` and
`opts.Policies.AutoApplyTransactions()`. Reuse `[Middleware(typeof(...))]` for
claim-based `Before` guards and `[FromKeyedServices("readonly")]` for read
replicas.

## 5. Safe `JsonPatch`, `TypeLoadMode.Static` & `AdminApi`

- Apply `JsonPatchDocument<T>` strictly against a dedicated patch DTO and an
  explicit lowercase path allowlist (e.g., `/title`, `/description`) -- never
  directly onto persistence entities.
- Pre-generate Wolverine handler code in CI and set
  `opts.CodeGeneration.TypeLoadMode = TypeLoadMode.Static` in production to
  eliminate runtime Roslyn compilation latency and memory spikes.
- Isolate `Wolverine.AdminApi` dead-letter/replay routes on an internal listener
  with strict admin authorization.
- Avoid `WolverineFx.Http` for strict single-file Native AOT binaries unless
  pre-generated static output is explicitly verified on the target RID.

## Checklist

- `[ ]` `opts.RequireAuthorizeOnAll()` enabled on `MapWolverineEndpoints`.
- `[ ]` Tenant/owner checks read authenticated `ClaimsPrincipal` claims, never raw headers.
- `[ ]` `JsonPatch` uses an explicit DTO path allowlist; `[ConditionalRequest(RequireIfMatch = true)]` guards concurrent writes.
- `[ ]` Production containers run with `TypeLoadMode.Static`; `AdminApi` is internal-only.
- `[ ]` File upload handlers enforce full validation and byte limits (zero empty validation stubs).
