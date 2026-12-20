// MIT License - Original .NET 9 example skeleton
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Contoso.Messaging.Orders;

internal interface IOrderLedger
{
    Task<bool> TryRecordSubmissionAsync(OrderSubmitted message, CancellationToken cancellationToken);
}

internal sealed class OrderSubmittedConsumer(IOrderLedger ledger, TimeProvider timeProvider)
    : IConsumer<OrderSubmitted>
{
    public async Task Consume(ConsumeContext<OrderSubmitted> context)
    {
        var recorded = await ledger.TryRecordSubmissionAsync(
            context.Message,
            context.CancellationToken);

        if (!recorded)
        {
            return; // Duplicate delivery already recorded inside inbox transaction.
        }

        await context.Publish(
            new OrderReserved(context.Message.OrderId, timeProvider.GetUtcNow()),
            context.CancellationToken);
    }
}

internal static class MessagingServiceExtensions
{
    public static IServiceCollection AddOrderMessaging<TDbContext>(
        this IServiceCollection services,
        string brokerConnectionString)
        where TDbContext : DbContext
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(brokerConnectionString);

        // Verify pinned MassTransit major-version license terms before upgrading.
        services.AddMassTransit(cfg =>
        {
            cfg.AddConsumer<OrderSubmittedConsumer>();
            cfg.AddSagaStateMachine<OrderStateMachine, OrderSagaState>()
                .EntityFrameworkRepository(repo =>
                {
                    repo.ConcurrencyMode = ConcurrencyMode.Optimistic;
                    repo.ExistingDbContext<TDbContext>();
                    repo.UsePostgres();
                });

            cfg.AddEntityFrameworkOutbox<TDbContext>(outbox =>
            {
                outbox.UsePostgres();
                outbox.UseBusOutbox();
                outbox.QueryDelay = TimeSpan.FromSeconds(1);
            });

            cfg.UsingRabbitMq((context, rmq) =>
            {
                rmq.Host(new Uri(brokerConnectionString));
                rmq.UseMessageRetry(r => r.Exponential(
                    retryLimit: 5,
                    minInterval: TimeSpan.FromSeconds(1),
                    maxInterval: TimeSpan.FromSeconds(30),
                    intervalDelta: TimeSpan.FromSeconds(2)));
                rmq.ConfigureEndpoints(context);
            });
        });

        return services;
    }
}
