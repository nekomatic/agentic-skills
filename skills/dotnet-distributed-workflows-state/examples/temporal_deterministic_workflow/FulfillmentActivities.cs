// MIT License - Original .NET 9 Temporal idempotent activities skeleton
using Temporalio.Activities;

namespace Contoso.Distributed.Temporal;

public sealed record FulfillmentInput(Guid OrderId, string Sku, int Quantity);

public sealed record FulfillmentResult(Guid OrderId, string ReservationId, bool Shipped);

internal sealed class FulfillmentActivities
{
    [Activity]
    public Task<string> ReserveInventoryAsync(FulfillmentInput input)
    {
        // Use OrderId as the idempotency key against your backing inventory store.
        var reservationId = $"res-{input.OrderId:N}";
        return Task.FromResult(reservationId);
    }

    [Activity]
    public Task<bool> DispatchShipmentAsync(Guid orderId, string reservationId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reservationId);
        return Task.FromResult(orderId != Guid.Empty);
    }

    [Activity]
    public Task ReleaseInventoryAsync(string reservationId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reservationId);
        return Task.CompletedTask;
    }
}
