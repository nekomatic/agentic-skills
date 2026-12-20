# 08. Endpoint Frameworks: FastEndpoints REPR Slices (.NET 8--10)

Use `FastEndpoints` on 30+ endpoint APIs that want vertical-slice REPR
scaffolding, integrated FluentValidation, pre-/post-processors, job queues, or
idempotency guards with full Native AOT support.

## 1. REPR Endpoint & Co-Located Validator

Co-locate Request, Response, `Validator<TReq>`, and `Endpoint<TReq, TRes>` inside
one feature folder. Prefer lambda property expressions (`AddError(r => r.Prop,
...)`) over magic string keys so refactors never break client contracts:

```csharp
internal sealed record CreateOrderRequest
{
    public required string Email { get; init; }
    public required string Sku { get; init; }
    public required int Quantity { get; init; }
}

internal sealed record CreateOrderResponse(Guid OrderId, string Message);

internal sealed class CreateOrderValidator : Validator<CreateOrderRequest>
{
    public CreateOrderValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Sku).NotEmpty().Length(2, 64);
        RuleFor(x => x.Quantity).InclusiveBetween(1, 500);
    }
}

internal sealed class CreateOrderEndpoint(IOrderWriter writer)
    : Endpoint<CreateOrderRequest, CreateOrderResponse>
{
    public override void Configure()
    {
        Post("/api/orders");
        Policies("OrdersWrite");
    }

    public override async Task HandleAsync(CreateOrderRequest req, CancellationToken ct)
    {
        var id = await writer.CreateAsync(req, ct);
        await Send.CreatedAtAsync<GetOrderEndpoint>(
            new { id },
            new CreateOrderResponse(id, "Created"),
            cancellation: ct);
    }
}
```

## 2. Multi-Source Binding & Custom AOT-Safe Binders

Use `[FromHeader("X-Tenant-Id")]` and `[BindFrom("pageSize")]` explicitly.
**Security rule**: always cross-check header-bound tenant or user IDs against
authenticated `User` claims before querying data. In custom `RequestBinder<T>`
implementations, bound parsed collection sizes (`<= 100`) before allocating.

## 3. Native AOT (`DiscoveredTypes.All`) & SSE Contexts

Eliminate assembly scanning under `<PublishAot>true</PublishAot>` by passing
source-generated discovery lists:

```csharp
var builder = WebApplication.CreateSlimBuilder(args);
builder.WebHost.UseKestrelHttpsConfiguration();

builder.Services.AddFastEndpoints(o =>
{
    o.SourceGeneratorDiscoveredTypes = DiscoveredTypes.All;
    o.GenericProcessorTypes = GenericProcessorTypes.All;
});

var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();
app.UseFastEndpoints(c =>
    c.Serializer.Options.TypeInfoResolverChain.Insert(0, ApiJsonContext.Default));
app.Run();
```

For enum-keyed dictionaries, nested generic wrappers, referenced-project DTOs,
or SSE event types, attach `SerializerContext<T>()` inside `Configure()` and
register `[JsonSerializable(typeof(T))]` explicitly.

## 4. `JobQueues` & `FinancialIdempotency`

- Back `IJobStorageProvider<T>` with durable storage (Postgres/SQL/Redis) in
  production. Return `202 Accepted` (`Send.AcceptedAtAsync`) instead of polling
  in a `while (...) Task.Delay(50)` loop on the HTTP request thread.
- Enable `FinancialIdempotency()` only alongside strict `Policies(...)` and a
  durable distributed idempotency store scoped per tenant/user.
- Never register demo payment facilitators outside `Testing` environments.

## 5. Silent-Failure Checklist

| Silent Failure | Why It Hides | Fix |
| --- | --- | --- |
| Missing `Group<TGroup>()` in `Configure()` | Route mounts at `/` instead of `/api/<feature>` with zero compiler error | Add route-prefix smoke test |
| Missing `return;` after `await Send.NotFoundAsync(ct)` | Falls through to `Send.OkAsync(...)`, causing double-response corruption | Always terminate error branches with `return;` |
| `static` mutable counters/config in endpoints | Leaks across concurrent requests and parallel `WebApplicationFactory` hosts | Use DI services and `IOptions<T>` |
| Unallowlisted dynamic sort columns | Triggers runtime query exceptions or schema probing | Validate sort keys against an explicit allowlist |
| Cross-slice imports | Erodes vertical-slice boundaries silently | Enforce via architecture unit tests |

## Checklist

- `[ ]` Endpoints declare explicit `Policies(...)` / `Roles(...)` (never `AllowAnonymous` on mutating/charge/job routes).
- `[ ]` `DiscoveredTypes.All` passed under `<PublishAot>true</PublishAot>`.
- `[ ]` Every `Send.NotFoundAsync` / `Send.ErrorsAsync` / `Send.ForbiddenAsync` branch ends with `return;`.
- `[ ]` Zero `static` mutable state inside endpoints, processors, or middleware.
- `[ ]` Header-bound tenant IDs are verified against authenticated claims.
