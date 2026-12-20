// Original .NET 8--10 MIT illustration.
// Serializes all outbound IServerStreamWriter writes through a single-reader bounded Channel.

using System.Threading.Channels;
using Grpc.Core;
using Microsoft.AspNetCore.Authorization;

namespace Example.Realtime.Grpc;

internal interface ITelemetrySink
{
    ValueTask RecordAsync(MetricSampleDto sample, CancellationToken ct);
}

[Authorize]
internal sealed class TelemetryDuplexService(ITelemetrySink sink)
{
    private const int OutboundChannelCapacity = 64;
    private const long MaxMessagesPerStream = 50_000;

    public async Task<TelemetrySummaryDto> StreamMetricsAsync(
        IAsyncStreamReader<MetricSampleDto> requestStream,
        IServerStreamWriter<MetricAckDto> responseStream,
        ServerCallContext context)
    {
        var ct = context.CancellationToken;
        var outbound = Channel.CreateBounded<MetricAckDto>(new BoundedChannelOptions(OutboundChannelCapacity)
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

        long count = 0;
        try
        {
            await foreach (var sample in requestStream.ReadAllAsync(ct))
            {
                if (++count > MaxMessagesPerStream)
                {
                    throw new RpcException(new Status(StatusCode.ResourceExhausted, "Stream message cap exceeded."));
                }

                await sink.RecordAsync(sample, ct);
                await outbound.Writer.WriteAsync(new MetricAckDto(sample.Sequence, Accepted: true), ct);
            }
        }
        finally
        {
            outbound.Writer.TryComplete();
            await writerTask;
        }

        return new TelemetrySummaryDto(count, BytesReceived: 0);
    }
}
