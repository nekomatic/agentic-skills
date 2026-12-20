using FastEndpoints;
using FluentValidation;

namespace FastEndpointsSlice;

internal sealed record CreateOrderRequest
{
    public required string Email { get; init; }
    public required string Sku { get; init; }
    public required int Quantity { get; init; }
}

internal sealed record CreateOrderResponse(Guid OrderId, string Message);

internal interface IOrderWriter
{
    Task<Guid> CreateAsync(CreateOrderRequest request, CancellationToken ct);
}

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
        SerializerContext<OrdersSerializerContext>();
    }

    public override async Task HandleAsync(CreateOrderRequest req, CancellationToken ct)
    {
        var id = await writer.CreateAsync(req, ct);
        await Send.CreatedAtAsync(
            routeName: "GetOrderById",
            routeValues: new { id },
            responseBody: new CreateOrderResponse(id, "Created"),
            cancellation: ct);
    }
}
