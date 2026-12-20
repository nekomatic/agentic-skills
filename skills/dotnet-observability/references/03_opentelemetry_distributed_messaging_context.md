# 03. Distributed Messaging Trace Context Propagation

HTTP and gRPC instrumentation propagate W3C `traceparent` automatically. Message
brokers (such as RabbitMQ) require explicit `TextMapPropagator` injection on the
producer and extraction plus ambient baggage restoration on the consumer.

## 1. Producer: Injecting W3C Context

When the producer span is suppressed by sampling, fall back to
`Activity.Current?.Context` so downstream lineage stays intact. Tag only
OpenTelemetry messaging metadata -- never raw message bodies.

```csharp
using System.Diagnostics;
using OpenTelemetry;
using OpenTelemetry.Context.Propagation;
using RabbitMQ.Client;

internal sealed class TracingPublisher(IChannel channel)
{
    private static readonly ActivitySource Source = new("Orders.Messaging.Producer");
    private static readonly TextMapPropagator Propagator = Propagators.DefaultTextMapPropagator;

    public async Task PublishAsync(
        string queueName,
        ReadOnlyMemory<byte> payload,
        CancellationToken ct)
    {
        using var activity = Source.StartActivity($"publish {queueName}", ActivityKind.Producer);
        var props = new BasicProperties { Headers = new Dictionary<string, object?>() };

        ActivityContext contextToInject = activity?.Context ?? Activity.Current?.Context ?? default;
        Propagator.Inject(
            new PropagationContext(contextToInject, Baggage.Current),
            props,
            static (p, key, value) =>
            {
                p.Headers ??= new Dictionary<string, object?>();
                p.Headers[key] = value;
            });

        if (activity?.IsAllDataRequested is true)
        {
            activity.SetTag("messaging.system", "rabbitmq");
            activity.SetTag("messaging.destination.name", queueName);
            activity.SetTag("messaging.operation.name", "publish");
            activity.SetTag("messaging.message.body.size", payload.Length);
        }

        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: queueName,
            mandatory: false,
            basicProperties: props,
            body: payload,
            cancellationToken: ct).ConfigureAwait(false);
    }
}
```

## 2. Consumer: Extracting Context and Restoring Baggage

Brokers often deliver header strings as `byte[]`. Validate the type safely
(`is byte[] bytes`), cap header byte length to prevent memory spikes from
poisoned messages, and **always restore `Baggage.Current` in `finally`** so
baggage does not leak across pooled worker invocations.

```csharp
using System.Diagnostics;
using System.Text;
using OpenTelemetry;
using OpenTelemetry.Context.Propagation;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

internal sealed class TracingConsumer
{
    private const int MaxHeaderBytes = 4_096;
    private static readonly ActivitySource Source = new("Orders.Messaging.Consumer");
    private static readonly TextMapPropagator Propagator = Propagators.DefaultTextMapPropagator;

    public async Task HandleAsync(
        BasicDeliverEventArgs args,
        Func<CancellationToken, Task> work,
        CancellationToken ct)
    {
        var parentContext = Propagator.Extract(default, args.BasicProperties, ExtractHeader);
        Baggage previousBaggage = Baggage.Current;
        Baggage.Current = parentContext.Baggage;

        try
        {
            using var activity = Source.StartActivity(
                $"process {args.RoutingKey}",
                ActivityKind.Consumer,
                parentContext.ActivityContext);

            if (activity?.IsAllDataRequested is true)
            {
                activity.SetTag("messaging.system", "rabbitmq");
                activity.SetTag("messaging.destination.name", args.RoutingKey);
                activity.SetTag("messaging.operation.name", "process");
                activity.SetTag("messaging.message.body.size", args.Body.Length);
                if (!string.IsNullOrEmpty(args.BasicProperties.MessageId))
                {
                    activity.SetTag("messaging.message.id", args.BasicProperties.MessageId);
                }
            }

            await work(ct).ConfigureAwait(false);
        }
        finally
        {
            Baggage.Current = previousBaggage;
        }
    }

    private static IEnumerable<string> ExtractHeader(IReadOnlyBasicProperties props, string key)
    {
        if (props.Headers?.TryGetValue(key, out var raw) is true
            && raw is byte[] bytes
            && bytes.Length <= MaxHeaderBytes)
        {
            return [Encoding.UTF8.GetString(bytes)];
        }

        return [];
    }
}
```

## 3. Registering Both Sources

Subscribe the OpenTelemetry tracer provider to both producer and consumer source
names:

```csharp
builder.Services.AddOpenTelemetry()
    .WithTracing(t => t
        .AddSource("Orders.Messaging.Producer", "Orders.Messaging.Consumer")
        .AddOtlpExporter());
```

## Checklist

- [+] Fall back to `Activity.Current?.Context` when producer span is unsampled.
- [+] Restore `Baggage.Current` in `finally` on every consumer invocation.
- [+] Check `raw is byte[] bytes` with a byte-length cap; never cast blindly.
- [-] Never tag raw message payloads (`activity.SetTag("message", body)`) or secrets in baggage.
