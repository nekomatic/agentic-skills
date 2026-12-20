// MIT License - Original .NET 9 NATS JetStream durable pull consumer worker
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NATS.Client.Core;
using NATS.Client.JetStream;
using NATS.Client.JetStream.Models;

namespace Contoso.Messaging.Nats;

internal interface IOrderEventProcessor
{
    Task<bool> ProcessIdempotentAsync(OrderEvent orderEvent, CancellationToken cancellationToken);
}

internal sealed class JetStreamConsumerWorker(
    INatsConnection connection,
    IOrderEventProcessor processor,
    ILogger<JetStreamConsumerWorker> logger) : BackgroundService
{
    private const string StreamName = "ORDERS";
    private const string ConsumerName = "orders-worker-v1";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var js = new NatsJSContext(connection);
        var consumer = await js.CreateOrUpdateConsumerAsync(
            StreamName,
            new ConsumerConfig(ConsumerName)
            {
                AckPolicy = ConsumerConfigAckPolicy.Explicit,
                AckWait = TimeSpan.FromSeconds(30),
                MaxDeliver = 5,
                FilterSubject = "orders.created",
            },
            stoppingToken);

        var serializer = OrderEventSerializer.Create();
        await foreach (var msg in consumer.ConsumeAsync(serializer: serializer, cancellationToken: stoppingToken))
        {
            if (msg.Data is not { } payload)
            {
                await msg.AckTerminateAsync(cancellationToken: stoppingToken);
                continue;
            }

            try
            {
                var processed = await processor.ProcessIdempotentAsync(payload, stoppingToken);
                if (processed)
                {
                    await msg.AckAsync(cancellationToken: stoppingToken);
                }
                else
                {
                    await msg.NakAsync(delay: TimeSpan.FromSeconds(2), cancellationToken: stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Order event processing failed for {OrderId}; requesting redelivery.", payload.OrderId);
                await msg.NakAsync(delay: TimeSpan.FromSeconds(5), cancellationToken: stoppingToken);
            }
        }
    }
}
