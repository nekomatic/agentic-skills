# NATS JetStream Durable Pull Consumers

## Contents

- [When to Apply](#when-to-apply)
- [1. Creating Stream & Durable Pull Consumer](#1-creating-stream--durable-pull-consumer)
- [2. Continuous ConsumeAsync Loop with Explicit Ack/Nak/Term](#2-continuous-consumeasync-loop-with-explicit-acknakterm)
- [3. Bounded Batch FetchAsync & Single-Message NextAsync](#3-bounded-batch-fetchasync--single-message-nextasync)
- [4. Hardening Diff: Ack-Before-Work & Unhandled Poison Loops](#4-hardening-diff-ack-before-work--unhandled-poison-loops)
- [Checklist & Source Attribution](#checklist--source-attribution)

## When to Apply

Use **JetStream** (`NATS.Client.JetStream`) whenever messages require persistence, replay, at-least-once delivery, backpressure, or consumer restart durability. Prefer **pull consumers** over push consumers for `.NET` services so each worker pulls only what it has capacity to process.

## 1. Creating Stream & Durable Pull Consumer

Create or update the stream and durable consumer idempotently on startup (or via provisioning automation) with explicit `AckWait`, `MaxDeliver`, and `FilterSubject`.

```csharp
using NATS.Client.Core;
using NATS.Client.JetStream;
using NATS.Client.JetStream.Models;

public static async Task<INatsJSConsumer> EnsureOrdersConsumerAsync(
    INatsConnection nats,
    CancellationToken ct)
{
    var js = new NatsJSContext(nats);

    await js.CreateStreamAsync(new StreamConfig("ORDERS", ["orders.>"])
    {
        Retention = StreamConfigRetention.Limits,
        Storage = StreamConfigStorage.File,
        NumReplicas = 3, // set 1 only in single-node dev
        MaxAge = TimeSpan.FromDays(7),
    }, ct);

    return await js.CreateOrUpdateConsumerAsync(
        stream: "ORDERS",
        config: new ConsumerConfig("orders-billing-worker")
        {
            DurableName = "orders-billing-worker",
            FilterSubject = "orders.placed.>",
            AckPolicy = ConsumerConfigAckPolicy.Explicit,
            AckWait = TimeSpan.FromSeconds(30),
            MaxDeliver = 5,
            MaxAckPending = 256,
        },
        cancellationToken: ct);
}
```

## 2. Continuous ConsumeAsync Loop with Explicit Ack/Nak/Term

Use `ConsumeAsync<T>` for steady-state workers. Handle the four explicit acknowledgment verbs verified on `NatsJSMsg<T>`:

- `AckAsync`: processing succeeded.
- `NakAsync(delay)`: transient failure, retry after backoff delay.
- `AckProgressAsync`: extend `AckWait` lease during long-running work.
- `AckTerminateAsync`: permanent poison/invalid message; stop redelivery.

```csharp
using NATS.Client.JetStream;

public static async Task RunPullWorkerAsync(
    INatsJSConsumer consumer,
    Func<OrderPlaced, CancellationToken, Task> handleAsync,
    ILogger logger,
    CancellationToken ct)
{
    var opts = new NatsJSConsumeOpts
    {
        MaxMsgs = 32,
        Expires = TimeSpan.FromSeconds(30),
        IdleHeartbeat = TimeSpan.FromSeconds(5),
    };

    while (!ct.IsCancellationRequested)
    {
        try
        {
            await foreach (var msg in consumer.ConsumeAsync<OrderPlaced>(opts, cancellationToken: ct))
            {
                if (msg.Data is null)
                {
                    await msg.AckTerminateAsync(cancellationToken: ct);
                    continue;
                }

                try
                {
                    await handleAsync(msg.Data, ct);
                    await msg.AckAsync(cancellationToken: ct);
                }
                catch (FormatException ex)
                {
                    logger.LogError(ex, "Poison payload on {Subject}; terminating", msg.Subject);
                    await msg.AckTerminateAsync(cancellationToken: ct);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Transient failure on {Subject}; naking with backoff", msg.Subject);
                    await msg.NakAsync(delay: TimeSpan.FromSeconds(5), cancellationToken: ct);
                }
            }
        }
        catch (NatsJSProtocolException ex)
        {
            logger.LogWarning("JetStream protocol event: {Message}", ex.Message);
        }
        catch (NatsJSException ex)
        {
            logger.LogError(ex, "JetStream consumer error; backing off");
            await Task.Delay(TimeSpan.FromSeconds(1), ct);
        }
    }
}

public sealed record OrderPlaced(Guid OrderId, decimal Total);
```

## 3. Bounded Batch FetchAsync & Single-Message NextAsync

Use `FetchAsync<T>` for scheduled batch jobs (process up to `MaxMsgs`, then exit or sleep), or `NextAsync<T>` when strictly handling one message at a time. Call `await consumer.RefreshAsync(ct)` before batch fetches to ensure cached consumer info stays valid.

```csharp
var fetchOpts = new NatsJSFetchOpts
{
    MaxMsgs = 50,
    Expires = TimeSpan.FromSeconds(10),
    IdleHeartbeat = TimeSpan.FromSeconds(5),
};

await consumer.RefreshAsync(ct);
await foreach (var msg in consumer.FetchAsync<NatsMemoryOwner<byte>>(fetchOpts, cancellationToken: ct))
{
    using (msg.Data)
    {
        await ProcessBytesAsync(msg.Data.Memory, ct);
    }
    await msg.AckAsync(cancellationToken: ct);
}
```

## 4. Hardening Diff: Ack-Before-Work & Unhandled Poison Loops

```csharp
// [-] BAD: acks before work finishes (loses msg on crash) + ignores MaxDeliver/AckWait
await foreach (var msg in consumer.ConsumeAsync<OrderPlaced>(cancellationToken: ct))
{
    await msg.AckAsync(cancellationToken: ct);
    await ChargeCustomerAsync(msg.Data!, ct);
}

// [+] GOOD: work completes before AckAsync; AckProgressAsync if > AckWait; Nak/Term on failure
await foreach (var msg in consumer.ConsumeAsync<OrderPlaced>(opts, cancellationToken: ct))
{
    try
    {
        await msg.AckProgressAsync(cancellationToken: ct); // optional heartbeat for long jobs
        if (msg.Data is null)
        {
            await msg.AckTerminateAsync(cancellationToken: ct);
            continue;
        }
        await ChargeCustomerAsync(msg.Data, ct);
        await msg.AckAsync(cancellationToken: ct);
    }
    catch (TransientBillingException)
    {
        await msg.NakAsync(delay: TimeSpan.FromSeconds(10), cancellationToken: ct);
    }
    catch (InvalidOrderException)
    {
        await msg.AckTerminateAsync(cancellationToken: ct);
    }
}
```

## Checklist & Source Attribution

- [+] Set `DurableName`, `AckPolicy = ConsumerConfigAckPolicy.Explicit`, `MaxDeliver`, and `MaxAckPending` on every production consumer.
- [+] Use `Storage = StreamConfigStorage.File` and `NumReplicas = 3` for HA production streams.
- [+] Make downstream handlers idempotent -- JetStream guarantees at-least-once delivery.
- [+] Call `AckAsync` only **after** side effects commit; use `AckOpts { DoubleAck = true }` when stricter server ack confirmation is required.
- [+] Handle `NatsJSProtocolException` and `NatsJSException` inside the outer loop so transient disconnects self-heal.
- **Upstream basis**: `nats-io/nats.net.v2` (`main @ 557f845`, Apache-2.0): `examples/Example.JetStream.PullConsumer/Program.cs`, `src/NATS.Client.JetStream/NatsJSMsg.cs`, `src/NATS.Client.JetStream/NatsJSExtensions.cs`.
