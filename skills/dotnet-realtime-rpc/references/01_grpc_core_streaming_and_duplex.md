# 01: gRPC Unary, Streaming, Bi-Di Duplex & Progress (.NET 8--10)

- **Side**: Server + Client (`S+C`)
- **Upstream Baseline**: `grpc/grpc-dotnet` (`master @ 7c1a477`, Apache-2.0)

## Contents

- [1. Transport & Call-Shape Selection](#1-transport--call-shape-selection)
- [2. Unary RPC Server & Typed Client Factory](#2-unary-rpc-server--typed-client-factory)
- [3. Server & Client Streaming with Upload Caps](#3-server--client-streaming-with-upload-caps)
- [4. Half-Duplex 32 KB Chunked Streaming](#4-half-duplex-32-kb-chunked-streaming)
- [5. Bidirectional Duplex Streaming via Bounded Channel](#5-bidirectional-duplex-streaming-via-bounded-channel)
- [6. Bad-to-Good Hardening Diffs & Checklist](#6-bad-to-good-hardening-diffs--checklist)

## 1. Transport & Call-Shape Selection

| Call Shape | Apply When | Do NOT Apply When | Trade-Off |
| --- | --- | --- | --- |
| Unary + `AddGrpcClient<T>` | Typed HTTP/2 request/response RPC with managed socket pooling | Browser calls without gRPC-Web proxy | Best latency and cross-language `.proto` contract |
| Server streaming | Ordered event feeds or modest internal downloads | Large public/CDN-cacheable blobs (use HTTP `Range` / pre-signed URLs) | Constant O(item) RAM; no byte-range resume |
| Client streaming | Batched uploads where one unary message would spike RAM | Multi-GB resumable uploads to object storage | Stream directly to sink with per-chunk and total caps |
| Bidirectional duplex | Independent concurrent exchange over one HTTP/2 stream | Standard one-way notifications (use SSE) | Requires single-reader bounded `Channel<T>` writer |

> **Note on `examples/Racer`**: In `grpc/grpc-dotnet`, `examples/Racer` is a
> bidirectional duplex streaming benchmark, not a request-hedging example. For
> request hedging or retries, use `ServiceConfig.HedgingPolicy` or
> `RetryPolicy` explicitly (see `02_grpc_interceptors_errors_resilience_and_security.md`).

## 2. Unary RPC Server & Typed Client Factory

Never construct a new `GrpcChannel` per request. Register typed clients via
`AddGrpcClient<T>`, enable `EnableMultipleHttp2Connections` for high
concurrency, configure HTTP/2 keep-alive pings, and bound message sizes on both
sides.

```csharp
using Grpc.Core;
using Microsoft.AspNetCore.Authorization;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddGrpc(options =>
{
    options.MaxReceiveMessageSize = 1 * 1024 * 1024;
    options.MaxSendMessageSize = 1 * 1024 * 1024;
    options.EnableDetailedErrors = builder.Environment.IsDevelopment();
});

var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();
app.MapGrpcService<OrdersGrpcService>();
app.Run();

[Authorize]
internal sealed class OrdersGrpcService(IOrderLookup lookup) : Orders.OrdersBase
{
    public override async Task<OrderReply> GetOrder(
        GetOrderRequest request,
        ServerCallContext context)
    {
        var order = await lookup.FindAsync(request.OrderId, context.CancellationToken);
        if (order is null)
        {
            throw new RpcException(new Status(StatusCode.NotFound, "Order not found."));
        }

        return new OrderReply { OrderId = order.Id, TotalCents = order.TotalCents };
    }
}
```

Client factory registration and worker call:

```csharp
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddGrpcClient<Orders.OrdersClient>(options =>
{
    options.Address = new Uri(
        builder.Configuration["Services:OrdersUrl"]
        ?? throw new InvalidOperationException("Missing config key 'Services:OrdersUrl'."));
})
.ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
{
    PooledConnectionIdleTimeout = Timeout.InfiniteTimeSpan,
    KeepAlivePingDelay = TimeSpan.FromSeconds(60),
    KeepAlivePingTimeout = TimeSpan.FromSeconds(30),
    EnableMultipleHttp2Connections = true
})
.ConfigureChannel(channel =>
{
    channel.MaxReceiveMessageSize = 1 * 1024 * 1024;
    channel.MaxSendMessageSize = 1 * 1024 * 1024;
});

internal sealed class OrderPollerWorker(Orders.OrdersClient client) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var call = client.GetOrderAsync(
            new GetOrderRequest { OrderId = "ord-100" },
            deadline: DateTime.UtcNow.AddSeconds(5),
            cancellationToken: stoppingToken);
        var reply = await call.ResponseAsync;
        _ = reply.TotalCents;
    }
}
```

## 3. Server & Client Streaming with Upload Caps

Enforce both per-chunk and cumulative byte limits on client uploads, and read
`ByteString.Memory` directly instead of calling `ToByteArray()`.

```csharp
using Grpc.Core;
using Microsoft.AspNetCore.Authorization;

[Authorize]
internal sealed class ArtifactService(IArtifactStore store) : Artifacts.ArtifactsBase
{
    private const int MaxChunkBytes = 64 * 1024;
    private const long MaxUploadBytes = 20 * 1024 * 1024;

    public override async Task StreamUpdates(
        SubscribeRequest request,
        IServerStreamWriter<StatusEvent> responseStream,
        ServerCallContext context)
    {
        var ct = context.CancellationToken;
        await foreach (var evt in store.WatchAsync(request.JobId, ct))
        {
            await responseStream.WriteAsync(evt, ct);
        }
    }

    public override async Task<UploadSummary> UploadBlob(
        IAsyncStreamReader<BlobChunk> requestStream,
        ServerCallContext context)
    {
        long total = 0;
        var ct = context.CancellationToken;
        await using var target = store.OpenWriteStream();

        await foreach (var chunk in requestStream.ReadAllAsync(ct))
        {
            if (chunk.Data.Length > MaxChunkBytes)
            {
                throw new RpcException(new Status(StatusCode.InvalidArgument, "Chunk too large."));
            }

            total = checked(total + chunk.Data.Length);
            if (total > MaxUploadBytes)
            {
                throw new RpcException(new Status(StatusCode.ResourceExhausted, "Upload exceeds cap."));
            }

            await target.WriteAsync(chunk.Data.Memory, ct);
        }

        return new UploadSummary { BytesWritten = total };
    }
}
```

Client streaming download (always wrap the call in `using`):

```csharp
public static async Task<long> DownloadToStreamAsync(
    Artifacts.ArtifactsClient client,
    string artifactId,
    Stream destination,
    CancellationToken ct)
{
    using var call = client.DownloadBlob(
        new DownloadRequest { ArtifactId = artifactId },
        deadline: DateTime.UtcNow.AddMinutes(2),
        cancellationToken: ct);

    long written = 0;
    await foreach (var chunk in call.ResponseStream.ReadAllAsync(ct))
    {
        await destination.WriteAsync(chunk.Data.Memory, ct);
        written = checked(written + chunk.Data.Length);
    }

    return written;
}
```

## 4. Half-Duplex 32 KB Chunked Streaming

When streaming modest dynamic internal binary payloads over an existing
authenticated gRPC channel, rent `32 KB` buffers from `ArrayPool<byte>.Shared`,
wrap them with `UnsafeByteOperations.UnsafeWrap` only for the lifetime of the
`WriteAsync` await, cap total bytes, and return the buffer in `finally`.

```csharp
using System.Buffers;
using Google.Protobuf;
using Grpc.Core;

public static async Task WriteFileChunksAsync(
    Stream source,
    IServerStreamWriter<FileChunk> responseStream,
    long maxTotalBytes,
    CancellationToken ct)
{
    const int chunkBytes = 32 * 1024;
    var buffer = ArrayPool<byte>.Shared.Rent(chunkBytes);
    long total = 0;
    try
    {
        int read;
        while ((read = await source.ReadAsync(buffer.AsMemory(0, chunkBytes), ct)) > 0)
        {
            total = checked(total + read);
            if (total > maxTotalBytes)
            {
                throw new RpcException(new Status(StatusCode.ResourceExhausted, "Stream exceeds limit."));
            }

            await responseStream.WriteAsync(
                new FileChunk { Data = UnsafeByteOperations.UnsafeWrap(buffer.AsMemory(0, read)) },
                ct);
        }
    }
    finally
    {
        ArrayPool<byte>.Shared.Return(buffer, clearArray: false);
    }
}
```

## 5. Bidirectional Duplex Streaming via Bounded Channel

`IServerStreamWriter<T>.WriteAsync` and `IClientStreamWriter<T>.WriteAsync` are
**not** thread-safe. Concurrent calls corrupt HTTP/2 frames or throw
`InvalidOperationException`. Funnel all outbound writes through a single-reader
bounded `Channel<T>`, complete the writer in `finally`, and await `writerTask`.

```csharp
using System.Threading.Channels;
using Grpc.Core;
using Microsoft.AspNetCore.Authorization;

[Authorize]
internal sealed class TelemetryDuplexService : Telemetry.TelemetryBase
{
    public override async Task StreamMetrics(
        IAsyncStreamReader<MetricSample> requestStream,
        IServerStreamWriter<MetricAck> responseStream,
        ServerCallContext context)
    {
        var ct = context.CancellationToken;
        var outbound = Channel.CreateBounded<MetricAck>(new BoundedChannelOptions(64)
        {
            SingleReader = true,
            SingleWriter = false,
            FullMode = BoundedChannelFullMode.Wait
        });

        var writerTask = Task.Run(async () =>
        {
            await foreach (var ack in outbound.Reader.ReadAllAsync(ct))
            {
                await responseStream.WriteAsync(ack, ct);
            }
        }, ct);

        try
        {
            await foreach (var sample in requestStream.ReadAllAsync(ct))
            {
                await outbound.Writer.WriteAsync(
                    new MetricAck { Sequence = sample.Sequence, Accepted = true },
                    ct);
            }
        }
        finally
        {
            outbound.Writer.TryComplete();
            await writerTask;
        }
    }
}
```

Client duplex loop with `IProgress<long>` reporting:

```csharp
public static async Task RunDuplexAsync(
    Telemetry.TelemetryClient client,
    IReadOnlyList<MetricSample> samples,
    IProgress<long> progress,
    CancellationToken ct)
{
    using var call = client.StreamMetrics(
        deadline: DateTime.UtcNow.AddMinutes(1),
        cancellationToken: ct);

    var readTask = Task.Run(async () =>
    {
        await foreach (var ack in call.ResponseStream.ReadAllAsync(ct))
        {
            progress.Report(ack.Sequence);
        }
    }, ct);

    foreach (var sample in samples)
    {
        await call.RequestStream.WriteAsync(sample, ct);
    }

    await call.RequestStream.CompleteAsync();
    await readTask;
}
```

## 6. Bad-to-Good Hardening Diffs & Checklist

```diff
- // BAD: New GrpcChannel per call, unbounded upload buffer, concurrent writes.
- using var channel = GrpcChannel.ForAddress(url);
- var client = new Orders.OrdersClient(channel);
- return await client.GetOrderAsync(new GetOrderRequest { OrderId = id });
+ // GOOD: DI-managed typed client with explicit deadline and CancellationToken.
+ using var call = client.GetOrderAsync(
+     new GetOrderRequest { OrderId = id },
+     deadline: DateTime.UtcNow.AddSeconds(5),
+     cancellationToken: ct);
+ return await call.ResponseAsync;
```

```diff
- // BAD: Unbounded Channel + concurrent responseStream.WriteAsync calls.
- var ch = Channel.CreateUnbounded<MetricAck>();
- _ = Task.Run(() => responseStream.WriteAsync(ack1, ct));
- _ = Task.Run(() => responseStream.WriteAsync(ack2, ct));
+ // GOOD: Single-reader bounded Channel draining exclusively into responseStream.
+ var ch = Channel.CreateBounded<MetricAck>(new BoundedChannelOptions(64)
+ {
+     SingleReader = true,
+     FullMode = BoundedChannelFullMode.Wait
+ });
```

- [ ] `[Authorize]` (or `FallbackPolicy`) enforced on every gRPC service.
- [ ] `MaxReceiveMessageSize` and `MaxSendMessageSize` explicitly bounded on server and client.
- [ ] `EnableDetailedErrors` kept `false` outside Development.
- [ ] `KeepAlivePingDelay`, `KeepAlivePingTimeout`, and `EnableMultipleHttp2Connections = true` configured on high-concurrency clients.
- [ ] Per-chunk and cumulative byte caps enforced on uploads; `ByteString.Memory` used instead of `ToByteArray()`.
- [ ] All concurrent bi-di `WriteAsync` calls serialized through a single-reader bounded `Channel<T>` completed in `finally`.
- [ ] Every streaming call handle is disposed via `using` and forwards `CancellationToken`.
