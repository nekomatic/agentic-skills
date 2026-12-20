using System.Security.Claims;
using Asp.Versioning;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace MinimalApiAot;

internal static class OrdersEndpoints
{
    internal static IEndpointRouteBuilder MapOrdersApi(this IEndpointRouteBuilder app)
    {
        var versionSet = app.NewVersionedApi("Orders");

        var v1 = versionSet.MapGroup("/api/orders")
            .HasDeprecatedApiVersion(1, 0)
            .WithTags("Orders")
            .RequireAuthorization("OrdersAccess");

        var v2 = versionSet.MapGroup("/api/orders")
            .HasApiVersion(2, 0)
            .WithTags("Orders")
            .RequireAuthorization("OrdersAccess");

        v1.MapGet("/", ListAsync).WithName("ListOrdersV1");
        v2.MapGet("/", ListAsync).WithName("ListOrdersV2");
        v2.MapGet("/{id:int:min(1)}", GetByIdAsync).WithName("GetOrderByIdV2");
        v2.MapPost("/", CreateAsync).WithName("CreateOrderV2");

        return app;
    }

    private static async Task<Results<Ok<PagedResult<OrderDto>>, BadRequest<ProblemDetails>, UnauthorizedHttpResult>>
        ListAsync(
            ClaimsPrincipal user,
            IOrderStore store,
            int page = 1,
            int pageSize = 25,
            CancellationToken ct = default)
    {
        var subject = user.FindFirst("sub")?.Value;
        if (string.IsNullOrEmpty(subject))
        {
            return TypedResults.Unauthorized();
        }

        if (page < 1)
        {
            return TypedResults.BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Query parameter 'page' must be >= 1."
            });
        }

        var safeSize = Math.Clamp(pageSize, 1, 100);
        var result = await store.ListOwnedAsync(subject, page, safeSize, ct);
        return TypedResults.Ok(result);
    }

    private static async Task<Results<Ok<OrderDto>, NotFound, UnauthorizedHttpResult>>
        GetByIdAsync(
            int id,
            ClaimsPrincipal user,
            IOrderStore store,
            CancellationToken ct)
    {
        var subject = user.FindFirst("sub")?.Value;
        if (string.IsNullOrEmpty(subject))
        {
            return TypedResults.Unauthorized();
        }

        var order = await store.FindOwnedAsync(subject, id, ct);
        return order is null ? TypedResults.NotFound() : TypedResults.Ok(order);
    }

    private static async Task<Results<Created<OrderDto>, UnauthorizedHttpResult>>
        CreateAsync(
            CreateOrderRequest request,
            ClaimsPrincipal user,
            IOrderStore store,
            LinkGenerator links,
            HttpContext http,
            CancellationToken ct)
    {
        var subject = user.FindFirst("sub")?.Value;
        if (string.IsNullOrEmpty(subject))
        {
            return TypedResults.Unauthorized();
        }

        var created = await store.CreateAsync(subject, request, ct);
        var location = links.GetPathByName(http, "GetOrderByIdV2", new { id = created.Id })
            ?? $"/api/orders/{created.Id}";
        return TypedResults.Created(location, created);
    }
}
