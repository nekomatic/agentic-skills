# Streams, Pub/Sub Ordering, and Keyspace Notifications

> **Upstream attribution**: Patterns distilled from `StackExchange/StackExchange.Redis` (MIT, `main @ 4afd664`): `docs/Streams.md`, `docs/PubSubOrder.md`, `docs/KeyspaceNotifications.md`.

## Contents

- [When to Apply](#when-to-apply)
- [1. Producing to Redis Streams with Trimming and Idempotent IDs](#1-producing-to-redis-streams-with-trimming-and-idempotent-ids)
- [2. Consumer Group Worker with Zero-Copy Reply Disposal](#2-consumer-group-worker-with-zero-copy-reply-disposal)
- [3. Pub/Sub: Sequential vs Concurrent Handlers](#3-pubsub-sequential-vs-concurrent-handlers)
- [4. Strongly-Typed Keyspace Notifications (`KeyNotification`)](#4-strongly-typed-keyspace-notifications-keynotification)
- [5. Bad-to-Good Hardening Diff](#5-bad-to-good-hardening-diff)
- [Checklist](#checklist)

## When to Apply

Use Redis Streams (`db.Streams.*`) for durable append-only event logs with consumer groups and acknowledgments; use Pub/Sub only for ephemeral fan-out where message loss on disconnect is acceptable; use keyspace notifications cautiously for reactive cache invalidation or audit triggers.

## 1. Producing to Redis Streams with Trimming and Idempotent IDs

Always bound stream length with approximate trimming (`MaxLength` or `MinId`, `Approximate = true`). On Redis 8.6+, pass `StreamIdempotentId` to deduplicate producer retries server-side.

```csharp
using StackExchange.Redis;

internal sealed class OrderEventPublisher(IConnectionMultiplexer muxer)
{
    private const string StreamKey = "orders:events";

    public async Task<RedisValue> PublishAsync(
        string orderId,
        string eventType,
        string payloadJson,
        CancellationToken ct)
    {
        var db = muxer.GetDatabase();
        var fields = new NameValueEntry[]
        {
            new("order_id", orderId),
            new("type", eventType),
            new("payload", payloadJson)
        };

        var options = new StreamAddOptions
        {
            MaxLength = 100_000,
            Approximate = true, // Uses "~" trimming to avoid O(N) tail stalls.
            IdempotentId = new StreamIdempotentId("order-service")
        };

        return await db.Streams.AddAsync(StreamKey, fields, options, ct: ct);
    }
}
```

Note: `CreateStream = false` emits `NOMKSTREAM`, returning `RedisValue.Null` if the stream does not yet exist.

## 2. Consumer Group Worker with Zero-Copy Reply Disposal

In `StackExchange.Redis` v4+, grouped APIs (`db.Streams.ReadGroupAsync`, `RangeAsync`, `ClaimAsync`) return disposable pooled reply windows over network buffers. Always wrap replies in `using` and copy out any values that outlive the block (e.g., via `.AsRedisValue` or `ToArray`).

```csharp
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

internal sealed class OrderStreamWorker(
    IConnectionMultiplexer muxer,
    ILogger<OrderStreamWorker> logger) : BackgroundService
{
    private const string StreamKey = "orders:events";
    private const string GroupName = "billing-group";
    private readonly string _consumer = $"{Environment.MachineName}-{Guid.NewGuid():N}";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var db = muxer.GetDatabase();
        try
        {
            await db.Streams.CreateConsumerGroupAsync(
                StreamKey, GroupName, position: "0-0", createStream: true, ct: stoppingToken);
        }
        catch (RedisServerException ex) when (ex.Message.Contains("BUSYGROUP", StringComparison.Ordinal))
        {
            // Group already exists.
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            using var reply = await db.Streams.ReadGroupAsync(
                StreamKey, GroupName, _consumer, position: ">", count: 32, ct: stoppingToken);

            var processed = 0;
            foreach (var entry in reply.Entries)
            {
                processed++;
                var id = entry.Id.AsRedisValue();
                // Process fields before `reply` is disposed.
                logger.LogDebug("Processing stream entry {EntryId}", id);
                await db.Streams.AcknowledgeAsync(StreamKey, GroupName, id, ct: stoppingToken);
            }

            if (processed == 0)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(250), stoppingToken);
            }
        }
    }
}
```

## 3. Pub/Sub: Sequential vs Concurrent Handlers

Pub/Sub is **at-most-once** and offers no replay after disconnect. Pick the overload deliberately (`docs/PubSubOrder.md`):

```csharp
using StackExchange.Redis;

internal static class PubSubRegistration
{
    public static async Task<ChannelMessageQueue> SubscribeOrderedAsync(
        IConnectionMultiplexer muxer,
        Action<RedisValue> handle)
    {
        // Preserves receive order via internal queue; slow handlers delay subsequent messages.
        var queue = await muxer.GetSubscriber().SubscribeAsync(RedisChannel.Literal("cache:invalidate"));
        queue.OnMessage(msg => handle(msg.Message));
        return queue;
    }

    public static Task SubscribeConcurrentAsync(
        IConnectionMultiplexer muxer,
        Action<RedisChannel, RedisValue> handle)
    {
        // Maximum throughput; handler MUST be thread-safe and tolerate reordering.
        return muxer.GetSubscriber().SubscribeAsync(RedisChannel.Literal("metrics:ping"), handle);
    }
}
```

## 4. Strongly-Typed Keyspace Notifications (`KeyNotification`)

Keyspace notifications require server config (`notify-keyspace-events AKE`, or `AKESTIV` on Redis 8.8+ for hash sub-key notifications). **Cluster caveat**: keyspace notifications are NOT broadcast across cluster nodes; a listener only observes events emitted by the node it is connected to.

```csharp
using StackExchange.Redis;

internal static class KeyspaceWatcher
{
    public static bool IsConfigEnabled(IServer server)
    {
        var config = server.ConfigGet("notify-keyspace-events");
        return config.Length > 0 && !string.IsNullOrEmpty(config[0].Value);
    }
}
```

Prefer server-assisted `ClientSideCaching` (`references/02-client-side-caching-and-transactions.md`) over keyspace notifications whenever invalidating read caches on RESP3 connections.

## 5. Bad-to-Good Hardening Diff

```csharp
// BAD: Unbounded stream growth + leaking pooled reply + assuming Pub/Sub is durable.
await db.StreamAddAsync("orders:events", "id", orderId); // Never trimmed -> OOM risk!
var raw = await db.Streams.ReadAsync("orders:events", "0-0"); // Missing `using` leaks pooled buffer!
await muxer.GetSubscriber().PublishAsync(RedisChannel.Literal("billing:charge"), payload); // Lost on restart!

// GOOD: Approximate trimming + `using` disposal + durable Stream consumer group with ACK.
await db.Streams.AddAsync(
    "orders:events",
    "id",
    orderId,
    new StreamAddOptions { MaxLength = 100_000, Approximate = true },
    ct: ct);

using var batch = await db.Streams.ReadGroupAsync(
    "orders:events", "billing-group", consumerId, ">", count: 16, ct: ct);
foreach (var entry in batch.Entries)
{
    var id = entry.Id.AsRedisValue();
    await HandleAsync(entry, ct);
    await db.Streams.AcknowledgeAsync("orders:events", "billing-group", id, ct: ct);
}
```

## Checklist

- [ ] Every `XADD` producer bounds growth (`MaxLength` or `MinId` with `Approximate = true`).
- [ ] All grouped `db.Streams.*` replies are disposed with `using` and no buffer views escape disposal.
- [ ] Pub/Sub is never used for work that cannot tolerate silent loss during reconnects or restarts.
- [ ] Cluster deployments account for node-local keyspace notifications (subscribe per primary or prefer `CLIENT TRACKING`).
- [ ] Consumer groups handle `BUSYGROUP` idempotently and reclaim stalled pending entries with `ClaimAsync`/`AutoClaim`.
