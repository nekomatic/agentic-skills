// Original .NET 10 MIT illustration.
// TypedResults.ServerSentEvents with X-Accel-Buffering: no, Last-Event-ID, bounded IObservable bridge,
// and SseParser client consumer with ResponseHeadersRead and jittered backoff.

using System.Net.Http.Headers;
using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Example.Realtime.Streaming;

internal static class SseEndpointsAndClient
{
    private const int BridgeCapacity = 64;

    public static void MapSseEndpoints(WebApplication app)
    {
        app.MapGet("/events/orders", (HttpContext http, IOrderEventFeed feed, CancellationToken ct) =>
        {
            http.Response.Headers["Cache-Control"] = "no-cache";
            http.Response.Headers["X-Accel-Buffering"] = "no";
            var lastEventId = http.Request.Headers["Last-Event-ID"].FirstOrDefault();
            return TypedResults.ServerSentEvents(StreamOrdersAsync(feed, lastEventId, ct), eventType: "order");
        })
        .RequireAuthorization();
    }

    public static async IAsyncEnumerable<SseItem<OrderEventDto>> BridgeObservableBoundedAsync(
        IObservable<OrderEventDto> source,
        [EnumeratorCancellation] CancellationToken ct)
    {
        var channel = Channel.CreateBounded<OrderEventDto>(new BoundedChannelOptions(BridgeCapacity)
        {
            SingleReader = true,
            FullMode = BoundedChannelFullMode.DropOldest
        });

        using var subscription = source.Subscribe(
            onNext: item => channel.Writer.TryWrite(item),
            onError: ex => channel.Writer.TryComplete(ex),
            onCompleted: () => channel.Writer.TryComplete());

        await foreach (var item in channel.Reader.ReadAllAsync(ct))
        {
            yield return new SseItem<OrderEventDto>(item, eventType: "order")
            {
                EventId = item.SequenceId,
                ReconnectionInterval = TimeSpan.FromSeconds(5)
            };
        }
    }

    private static async IAsyncEnumerable<SseItem<OrderEventDto>> StreamOrdersAsync(
        IOrderEventFeed feed,
        string? lastEventId,
        [EnumeratorCancellation] CancellationToken ct)
    {
        await foreach (var evt in feed.ReadFromAsync(lastEventId, ct))
        {
            yield return new SseItem<OrderEventDto>(evt, eventType: "order")
            {
                EventId = evt.SequenceId,
                ReconnectionInterval = TimeSpan.FromSeconds(5)
            };
        }
    }

    public static async Task ConsumeSseAsync(
        HttpClient httpClient,
        Uri endpoint,
        Func<OrderEventDto, CancellationToken, ValueTask> onEvent,
        CancellationToken ct)
    {
        string? lastEventId = null;
        var attempt = 0;

        while (!ct.IsCancellationRequested)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, endpoint);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
            if (lastEventId is not null)
            {
                request.Headers.TryAddWithoutValidation("Last-Event-ID", lastEventId);
            }

            try
            {
                using var response = await httpClient.SendAsync(
                    request,
                    HttpCompletionOption.ResponseHeadersRead,
                    ct);
                response.EnsureSuccessStatusCode();
                attempt = 0;

                await using var stream = await response.Content.ReadAsStreamAsync(ct);
                var parser = SseParser.Create(stream, (_, bytes) =>
                    JsonSerializer.Deserialize(bytes, EventsJsonContext.Default.OrderEventDto));

                await foreach (var item in parser.EnumerateAsync(ct))
                {
                    if (!string.IsNullOrEmpty(item.EventId))
                    {
                        lastEventId = item.EventId;
                    }

                    if (item.Data is not null)
                    {
                        await onEvent(item.Data, ct);
                    }
                }
            }
            catch (Exception ex) when (ex is HttpRequestException or IOException && !ct.IsCancellationRequested)
            {
                var delaySeconds = Math.Min(Math.Pow(2, ++attempt), 30);
                var jitter = TimeSpan.FromMilliseconds(Random.Shared.Next(0, 500));
                await Task.Delay(TimeSpan.FromSeconds(delaySeconds) + jitter, ct);
            }
        }
    }
}
