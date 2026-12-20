// MIT License - Original .NET 9 example skeleton
using MassTransit;

namespace Contoso.Messaging.Orders;

internal sealed class OrderStateMachine : MassTransitStateMachine<OrderSagaState>
{
    public OrderStateMachine()
    {
        InstanceState(x => x.CurrentState);

        Event(() => OrderSubmitted, cfg => cfg.CorrelateById(ctx => ctx.Message.OrderId));
        Event(() => OrderReserved, cfg => cfg.CorrelateById(ctx => ctx.Message.OrderId));

        Initially(
            When(OrderSubmitted)
                .Then(ctx =>
                {
                    ctx.Saga.CustomerCode = ctx.Message.CustomerCode;
                    ctx.Saga.TotalAmount = ctx.Message.TotalAmount;
                })
                .TransitionTo(PendingReservation));

        During(PendingReservation,
            When(OrderReserved)
                .Then(ctx => ctx.Saga.ReservedAt = ctx.Message.ReservedAt)
                .Finalize());

        SetCompletedWhenFinalized();
    }

    public State? PendingReservation { get; private set; }
    public Event<OrderSubmitted>? OrderSubmitted { get; private set; }
    public Event<OrderReserved>? OrderReserved { get; private set; }
}
