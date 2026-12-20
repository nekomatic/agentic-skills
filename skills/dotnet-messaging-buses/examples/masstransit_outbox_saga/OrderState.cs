// MIT License - Original .NET 9 example skeleton
using MassTransit;

namespace Contoso.Messaging.Orders;

public sealed record OrderSubmitted(Guid OrderId, string CustomerCode, decimal TotalAmount, DateTimeOffset SubmittedAt);

public sealed record OrderReserved(Guid OrderId, DateTimeOffset ReservedAt);

internal sealed class OrderSagaState : SagaStateMachineInstance
{
    public Guid CorrelationId { get; set; }
    public string CurrentState { get; set; } = "Initial";
    public string CustomerCode { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public DateTimeOffset? ReservedAt { get; set; }
    public int RowVersion { get; set; }
}
