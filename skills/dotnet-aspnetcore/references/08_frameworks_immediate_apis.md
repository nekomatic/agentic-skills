# 08. Endpoint Frameworks: Immediate.Apis & Zero-Reflection Triad (.NET 8--10)

`Immediate.Apis` turns static single-file vertical-slice handlers into plain
Minimal API `MapGet`/`MapPost`/`MapPut` calls at compile time with zero runtime
reflection and built-in Roslyn analyzers.

## 1. `[Handler]`, HTTP Verbs & `TransformResult`

Mark handlers `internal static partial`, supply explicit `[Authorize("...")]`
metadata, and convert domain outputs to `Results<...>` unions via
`TransformResult`:

```csharp
[Handler]
[MapGet("/api/items/{id:int:min(1)}")]
[Authorize("ItemsRead")]
internal static partial class GetItemEndpoint
{
    internal sealed record Query(int Id);
    internal sealed record ItemDto(int Id, string Name);

    internal static Results<Ok<ItemDto>, NotFound> TransformResult(ItemDto? item) =>
        item is null ? TypedResults.NotFound() : TypedResults.Ok(item);

    private static ValueTask<ItemDto?> Handle(
        Query query, IItemReader reader, CancellationToken ct) =>
        reader.FindAsync(query.Id, ct);
}
```

Use `CustomizeEndpoint(RouteHandlerBuilder builder)` to attach tags, OpenAPI
descriptions, and rate-limit policies:

```csharp
[Handler]
[MapPut("/api/items/{id:int:min(1)}")]
[Authorize("ItemsWrite")]
internal static partial class UpdateItemEndpoint
{
    internal sealed record Command(int Id, string Name);

    internal static void CustomizeEndpoint(RouteHandlerBuilder builder) =>
        builder.WithTags("Items").RequireRateLimiting("PerUser");

    private static async ValueTask<Results<NoContent, NotFound>> Handle(
        Command cmd, IItemWriter writer, CancellationToken ct) =>
        await writer.RenameAsync(cmd.Id, cmd.Name, ct)
            ? TypedResults.NoContent()
            : TypedResults.NotFound();
}
```

## 2. Analyzers, CodeFixes & Dev-Only Scalar UI

Bundled analyzers flag duplicate routes, missing `[Handler]`, invalid
`TransformResult` signatures, and misplaced `[Authorize]` attributes at build
time with IDE code fixes. Treat them as warnings/errors in CI:

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddOpenApi();
builder.Services.AddHandlers();

var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();
app.MapMyApiEndpoints();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference(); // Strictly Dev-only interactive UI
}
app.Run();
```

## 3. Pairing with `Mediator` & `Riok.Mapperly`

Combine three MIT / Apache-2.0 source generators for zero-reflection backends
and `ConsoleAOT` workers:

- `Immediate.Apis`: compile-time endpoint registration + route analyzers.
- `martinothamar/Mediator`: source-gen `ValueTask<T>` requests, notifications,
  streaming, and pipeline behaviors (`IsAotCompatible=true`).
- `Riok.Mapperly`: compile-time entity-to-DTO projections using
  `[Mapper(EnumMappingStrategy = EnumMappingStrategy.ByName)]`.

Keep Blazor/MassTransit/scoped-state lifetimes aligned with `AddMediator(o =>
o.ServiceLifetime = ServiceLifetime.Scoped)` whenever handlers depend on scoped
repositories or DbContexts.

## Checklist

- `[ ]` Handlers registered with `AddHandlers()` and mapped with generated `Map<Assembly>Endpoints()`.
- `[ ]` Every mutating handler declares explicit `[Authorize("...")]` and `RequireRateLimiting(...)`.
- `[ ]` `MapOpenApi()` and `MapScalarApiReference()` are strictly gated to `IsDevelopment()`.
- `[ ]` `Immediate.Apis` analyzer diagnostics fail CI builds on errors.
