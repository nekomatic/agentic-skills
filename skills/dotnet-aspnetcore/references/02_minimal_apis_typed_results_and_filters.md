# 02. Minimal APIs: TypedResults Unions & Endpoint Filters (.NET 8--10)

Return concrete `Results<...>` unions for compile-time contract checking and
OpenAPI fidelity, and write type-safe `IEndpointFilterFactory` filters without
positional argument assumptions.

## 1. `Results<...>` Unions vs Untyped `IResult`

Declaring exact `Results<...>` return unions guarantees that the compiler
verifies every branch and `Microsoft.AspNetCore.OpenApi` infers accurate status
codes and schemas automatically without `.Produces<T>` drift.

```csharp
private static async Task<Results<Ok<TodoDto>, NotFound, Conflict<ProblemDetails>>> UpdateAsync(
    int id,
    UpdateTodoRequest request,
    ITodoRepository repo,
    CancellationToken ct)
{
    var existing = await repo.FindOwnedAsync(id, ct);
    if (existing is null)
    {
        return TypedResults.NotFound();
    }

    if (existing.Version != request.ExpectedVersion)
    {
        return TypedResults.Conflict(new ProblemDetails
        {
            Status = StatusCodes.Status409Conflict,
            Title = "Todo version conflict."
        });
    }

    var updated = await repo.UpdateAsync(existing, request, ct);
    return TypedResults.Ok(updated);
}
```

Keep unions concise (`<= 5` distinct branches). For unexpected or domain
mappings on `.NET 9+`, prefer `TypedResults.InternalServerError`,
`TypedResults.NoContent`, and `TypedResults.UnprocessableEntity` over magic
integer literals:

```csharp
internal static Results<NoContent, NotFound, UnprocessableEntity<ProblemDetails>> MapDelete(
    DeleteOutcome outcome) => outcome switch
{
    DeleteOutcome.Deleted => TypedResults.NoContent(),
    DeleteOutcome.Missing => TypedResults.NotFound(),
    DeleteOutcome.HasChildren => TypedResults.UnprocessableEntity(new ProblemDetails
    {
        Status = StatusCodes.Status422UnprocessableEntity,
        Title = "Cannot delete item with active children."
    }),
    _ => TypedResults.NotFound()
};
```

## 2. Direct Unit Testing Without `TestServer`

Concrete `TypedResults` types allow fast unit assertions on `result.Result`
with zero HTTP host overhead:

```csharp
var response = await UpdateAsync(42, new UpdateTodoRequest("Done", 1), fakeRepo, CancellationToken.None);
var ok = Assert.IsType<Ok<TodoDto>>(response.Result);
Assert.Equal("Done", ok.Value?.Title);
```

## 3. Type-Safe `IEndpointFilterFactory`

When custom filter logic is needed beyond `.NET 10` `AddValidation`, resolve the
target DTO parameter index **once at route-build time** via
`factoryContext.MethodInfo.GetParameters()`. Never hardcode
`ctx.GetArgument<T>(0)` -- reordering handler parameters causes runtime
`InvalidCastException`.

```csharp
internal static class EndpointFilterExtensions
{
    public static RouteHandlerBuilder AddPayloadGuard<T>(
        this RouteHandlerBuilder builder,
        Func<T, string?> validate,
        ILoggerFactory loggers)
    {
        return builder.AddEndpointFilterFactory((factoryCtx, next) =>
        {
            var paramIndex = Array.FindIndex(
                factoryCtx.MethodInfo.GetParameters(),
                p => typeof(T).IsAssignableFrom(p.ParameterType));

            if (paramIndex < 0)
            {
                return next;
            }

            var log = loggers.CreateLogger("PayloadGuard");
            return ctx =>
            {
                var arg = ctx.GetArgument<T>(paramIndex);
                var error = arg is null ? "Payload is required." : validate(arg);
                if (error is not null)
                {
                    log.LogWarning(
                        "Rejected request on {Path}: {Reason}",
                        ctx.HttpContext.Request.Path,
                        error);

                    return ValueTask.FromResult<object?>(
                        Results.Problem(
                            detail: error,
                            statusCode: StatusCodes.Status400BadRequest));
                }

                return next(ctx);
            };
        });
    }
}
```

## 4. Bad -> Good Diff: Positional Index & Log Injection

```diff
- app.MapPost("/items", (ILogger<Program> log, CreateItemDto dto) => Results.Ok(dto))
-    .AddEndpointFilter(async (ctx, next) => {
-        var dto = ctx.GetArgument<CreateItemDto>(0); // Crashes! Index 0 is ILogger!
-        log.LogWarning($"Bad item: {dto.Name}");     // Log injection / format risk!
-        return Results.Problem("Invalid");           // Defaults to HTTP 500!
-    });
+ // Use AddEndpointFilterFactory (Array.FindIndex on MethodInfo.GetParameters())
+ // Log with structured placeholders: log.LogWarning("Rejected {Path}: {Reason}", path, error);
+ // Always pass explicit statusCode: StatusCodes.Status400BadRequest
```

## Checklist

- `[ ]` Handlers return exact `Results<...>` unions (`<= 5` branches) rather than untyped `IResult`.
- `[ ]` Expected `404` / `409` / `422` outcomes return `TypedResults` instead of throwing exceptions.
- `[ ]` Endpoint filters use `AddEndpointFilterFactory` + `MethodInfo.GetParameters()` (zero hardcoded index `0`).
- `[ ]` Filter errors log structured placeholders (`{Reason}`), never raw interpolated user text.
- `[ ]` Every `Results.Problem(...)` specifies an explicit HTTP `statusCode`.
