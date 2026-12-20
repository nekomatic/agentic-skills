# 08. Endpoint Frameworks: Carter (JIT Legacy & Migration, .NET 8--10)

`Carter` organizes Minimal APIs into `ICarterModule` feature classes. Use it
only for **maintaining existing JIT `.NET 8--10` apps**; choose native
`MapGroup` extensions or source-generated REPR frameworks for greenfield or
Native AOT services.

## 1. Strict Package Pinning (`8.x`--`10.x`)

Pin `Carter` strictly to the major version matching the project TFM (`8.x`,
`9.x`, or `10.x`). Never reference unpinned `main` builds that drift past
`.NET 10`.

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddAuthorization();
builder.Services.AddCarter(configurator: c =>
{
    c.WithValidator<CreateActorValidator>();
    c.WithResponseNegotiator<PlainTextNegotiator>();
});

var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();
app.MapCarter();
app.Run();
```

## 2. `ICarterModule` Invariant: No Constructor DI

`Carter` instantiates `ICarterModule` classes once at startup via
`Activator.CreateInstance`. Put **all** DI dependencies on route handler
delegates, never in module constructors:

```csharp
internal sealed class OrdersModule : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/orders")
            .WithTags("Orders")
            .RequireAuthorization("OrdersAccess");

        group.MapGet("/{id:int:min(1)}", async (int id, IOrderStore store, CancellationToken ct) =>
            await store.FindOwnedAsync(id, ct) is { } order
                ? TypedResults.Ok(order)
                : TypedResults.NotFound());
    }
}
```

## 3. Content Negotiation (`IResponseNegotiator`)

Implement `IResponseNegotiator` when a module must return JSON, CSV, XML, or
plain text based on the `Accept` header. Set explicit `Content-Type` with
`charset=utf-8`, include `X-Content-Type-Options: nosniff`, return `406 Not
Acceptable` for unsupported media types, and never serialize raw exception
objects outside Development.

## 4. Native AOT Blocker (`DependencyContext` Reflection)

`DependencyContextAssemblyCatalog` scans loaded assemblies via reflection,
breaking `<PublishAot>true</PublishAot>` trimming. Migrate directly to native
`IEndpointRouteBuilder` extension methods:

```diff
- builder.Services.AddCarter();
- app.MapCarter();
- public sealed class ItemsModule : ICarterModule
- {
-     public void AddRoutes(IEndpointRouteBuilder app) =>
-         app.MapPut("/items/{id:int}", UpdateItemAsync); // Missing auth!
- }
+ app.MapItemsEndpoints();
+ internal static class ItemsEndpoints
+ {
+     internal static RouteGroupBuilder MapItemsEndpoints(this IEndpointRouteBuilder app)
+     {
+         var group = app.MapGroup("/items").RequireAuthorization("ItemsWrite");
+         group.MapPut("/{id:int:min(1)}", UpdateItemAsync);
+         return group;
+     }
+ }
```

## Checklist

- `[ ]` `Carter` package pinned strictly to `8.x`, `9.x`, or `10.x`.
- `[ ]` Excluded from all `<PublishAot>true</PublishAot>` and `<PublishTrimmed>true</PublishTrimmed>` projects.
- `[ ]` Zero constructor parameters on `ICarterModule` implementations.
- `[ ]` Every route group inside `AddRoutes` applies explicit `.RequireAuthorization(...)`.
