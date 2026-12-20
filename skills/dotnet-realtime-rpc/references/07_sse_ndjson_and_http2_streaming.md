# 07: SSE, NDJSON & HTTP/2 Streaming (.NET 8--10)

- **Side**: Server + Client (`S+C`)
- **Upstream Baseline**: Native `.NET 8/9/10` APIs (note: `davidfowl/StreamingSample` has **no LICENSE** and targets EOL `net5.0` -- concept-only distillation, zero code copied)

## Contents

- [1. Transport Selection Matrix](#1-transport-selection-matrix)
- [2. .NET 10 SSE Server Endpoints & Last-Event-ID](#2-net-10-sse-server-endpoints--last-event-id)
- [3. C# SSE Client Parsing (SseParser) & Reconnect](#3-c-sse-client-parsing-sseparser--reconnect)
- [4. HTTP/2 Full-Duplex Echo & Streaming HttpContent](#4-http2-full-duplex-echo--streaming-httpcontent)
- [5. NDJSON & IAsyncEnumerable Streaming](#5-ndjson--iasyncenumerable-streaming)
- [6. Heartbeats, Bounded Channels, Proxies & Results.Stream Safety](#6-heartbeats-bounded-channels-proxies--resultsstream-safety)
- [7. Anti-Patterns & DoS Hardening Diffs](#7-anti-patterns--dos-hardening-diffs)

## 1. Transport Selection Matrix

| Option | Apply When | Do NOT Apply When | Trade-Off |
| --- | --- | --- | --- |
| `.NET 10` `TypedResults.ServerSentEvents` | One-way browser/C# feeds, AI tokens, `Last-Event-ID` resume | Bidirectional client streaming | Native framing; proxy-friendly over HTTP/1.1 or HTTP/2 |
| `application/x-ndjson` + `IAsyncEnumerable<T>` | Large typed record exports to CLI/service clients | Huge static files (use `PhysicalFile` / `Range`) | Constant O(item) RAM; standard HTTP status |
| Raw HTTP/2 full-duplex | Unframed bidirectional byte stream over HTTP/2 without gRPC/WS | Typed RPC or pub/sub messaging | Manual framing and flushing; requires `RequestVersionExact` |
| `observable.ToAsyncEnumerable()` | **Never** on server endpoints | Push-based `IObservable<T>` feeds | Unbounded `ConcurrentQueue` OOM DoS |

## 2. .NET 10 SSE Server Endpoints & Last-Event-ID

Use `TypedResults.ServerSentEvents` with `SseItem<T>` (`.NET 10+`) instead of
manual `"data:...\n\n"` concatenation. Always set `Cache-Control: no-cache`,
`X-Accel-Buffering: no`, require authorization, and enforce a max duration /
concurrent connection cap.

```csharp
using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

internal sealed record OrderEventDto(string SequenceId, string OrderId, string Status);

[JsonSerializable(typeof(OrderEventDto))]
internal partial class EventsJsonContext : JsonSerializerContext { }

var builder = WebApplication.CreateBuilder(args);
builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.TypeInfoResolverChain.Insert(0, EventsJsonContext.Default);
});

var app = builder.Build();
app.MapGet("/events/orders", (HttpContext http, IOrderEventFeed feed, CancellationToken ct) =>
{
    http.Response.Headers["Cache-Control"] = "no-cache";
    http.Response.Headers["X-Accel-Buffering"] = "no";
    var lastEventId = http.Request.Headers["Last-Event-ID"].FirstOrDefault();
    return TypedResults.ServerSentEvents(StreamAsync(feed, lastEventId, ct), eventType: "order");
})
.RequireAuthorization();

static async IAsyncEnumerable<SseItem<OrderEventDto>> StreamAsync(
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
```

## 3. C# SSE Client Parsing (SseParser) & Reconnect

Always pass `HttpCompletionOption.ResponseHeadersRead` so `HttpClient` does
not buffer an infinite response body. Track `EventId` for `Last-Event-ID`
resumption and use bounded exponential backoff with jitter. Set
`HttpClient.Timeout = Timeout.InfiniteTimeSpan` only on dedicated streaming
clients while keeping `SocketsHttpHandler.ConnectTimeout` finite.

```csharp
using System.Net.Http.Headers;
using System.Net.ServerSentEvents;
using System.Text.Json;

internal sealed class SseFeedClient(HttpClient httpClient)
{
    public async Task ConsumeAsync(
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
                request.Headers.TryAddWithoutValidation("Last-Event-ID", lastEventId);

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
                        lastEventId = item.EventId;
                    if (item.Data is not null)
                        await onEvent(item.Data, ct);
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
```

## 4. HTTP/2 Full-Duplex Echo & Streaming HttpContent

Require `HttpProtocol.Http2`, apply a per-endpoint `IHttpMaxRequestBodySizeFeature`
cap (never disable Kestrel limits globally), call `StartAsync` early, and set
`VersionPolicy = HttpVersionPolicy.RequestVersionExact` on clients.

```csharp
using System.Net;
using Microsoft.AspNetCore.Http.Features;

app.MapPost("/duplex/echo", async (HttpContext context, CancellationToken ct) =>
{
    const long maxTotalBytes = 10 * 1024 * 1024;
    if (context.Request.Protocol != HttpProtocol.Http2)
        return Results.StatusCode(StatusCodes.Status426UpgradeRequired);

    var bodyLimit = context.Features.Get<IHttpMaxRequestBodySizeFeature>();
    if (bodyLimit is { IsReadOnly: false })
        bodyLimit.MaxRequestBodySize = maxTotalBytes;

    context.Response.ContentType = "application/octet-stream";
    await context.Response.StartAsync(ct);

    var buffer = new byte[16 * 1024];
    long total = 0;
    int read;
    while ((read = await context.Request.Body.ReadAsync(buffer, ct)) > 0)
    {
        total = checked(total + read);
        if (total > maxTotalBytes)
            throw new BadHttpRequestException("Stream limit exceeded.", StatusCodes.Status413PayloadTooLarge);

        await context.Response.Body.WriteAsync(buffer.AsMemory(0, read), ct);
        await context.Response.Body.FlushAsync(ct);
    }

    return Results.Empty;
}).RequireAuthorization();

internal sealed class ChannelStreamContent(Func<Stream, CancellationToken, Task> writer, CancellationToken ct)
    : HttpContent
{
    protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => writer(stream, ct);
    protected override bool TryComputeLength(out long length)
    {
        length = 0;
        return false;
    }
}
```

## 5. NDJSON & IAsyncEnumerable Streaming

Use a static cached newline byte array, flush periodically (e.g., every 64
records), pair with `JsonSerializerContext`, and enforce a max line length on
untrusted client NDJSON reads.

```csharp
using System.Runtime.CompilerServices;
using System.Text.Json;

static readonly ReadOnlyMemory<byte> NewLineBytes = new[] { (byte)'\n' };

app.MapGet("/exports/audit.ndjson", async (HttpContext ctx, IAuditRepository repo, CancellationToken ct) =>
{
    ctx.Response.ContentType = "application/x-ndjson; charset=utf-8";
    ctx.Response.Headers["X-Accel-Buffering"] = "no";
    await ctx.Response.StartAsync(ct);

    var count = 0;
    await foreach (var entry in repo.StreamRecentAsync(limit: 10_000, ct))
    {
        await JsonSerializer.SerializeAsync(
            ctx.Response.Body, entry, EventsJsonContext.Default.OrderEventDto, ct);
        await ctx.Response.Body.WriteAsync(NewLineBytes, ct);
        if (++count % 64 == 0)
            await ctx.Response.Body.FlushAsync(ct);
    }
    await ctx.Response.Body.FlushAsync(ct);
}).RequireAuthorization("audit.read");
```

For JSON array streaming endpoints, use `[EnumeratorCancellation]` and avoid
buffering via `ToListAsync()`. On C# clients, consume with
`ReadFromJsonAsAsyncEnumerable<T>` and `ResponseHeadersRead`.

## 6. Heartbeats, Bounded Channels, Proxies & Results.Stream Safety

Emit periodic SSE comment heartbeats (`: keepalive\n\n` every 15--30s) with
`PeriodicTimer` so proxies (NGINX, Cloudflare, YARP) do not reap idle streams.
Bridge push `IObservable<T>` producers strictly via a bounded `Channel<T>`:

| Layer | Setting | Recommended Value |
| --- | --- | --- |
| ASP.NET Core | `Cache-Control` | `no-cache` |
| NGINX / Ingress | `X-Accel-Buffering` | `no` |
| Channel producer | `BoundedChannelOptions` | `64--256` cap; `DropOldest` (ticks) or `Wait` (lossless) |
| Heartbeat | `: keepalive\n\n` | `15--30s` (below proxy idle timeout) |
| Kestrel | `MinResponseDataRate` | Override per endpoint only when intentionally idle |

For `TypedResults.Stream` file/media responses, allowlist IDs, verify canonical
`Path.GetFullPath(...).StartsWith(rootDir, StringComparison.Ordinal)`, and open
the stream **before** returning `TypedResults.Stream` so errors return `404`/`400`
rather than failing mid-stream after HTTP `200` is committed.

## 7. Anti-Patterns & DoS Hardening Diffs

| Risk | Anti-Pattern | Hardened Pattern | Impact |
| --- | --- | --- | --- |
| OOM DoS | `observable.ToAsyncEnumerable()` | `Channel.CreateBounded<T>` + `FullMode` | `[-]` -> `[+]` |
| Frame injection | Raw `WriteAsync($"data: {userText}\n\n")` | `SseItem<T>` or JSON-encoded payload | `[-]` -> `[+]` |
| Slow-loris DoS | Global `MaxRequestBodySize = null` / `MinRequestBodyDataRate = null` | Keep defaults; bound per endpoint | `[-]` -> `[+]` |
| Traversal / 200 error | `File.OpenRead($"wwwroot/img/{id}")` inside stream callback | Allowlist ID + canonical path + open before return | `[-]` -> `[+]` |
| EOL / License | Copying `net5.0` unlicensed `StreamingSample` | Original `.NET 8/9/10` implementation | `[-]` -> `[+]` |

```diff
- return TypedResults.ServerSentEvents(obs.ToAsyncEnumerable());
+ var ch = Channel.CreateBounded<OrderEventDto>(new BoundedChannelOptions(64)
+ {
+     FullMode = BoundedChannelFullMode.DropOldest,
+     SingleReader = true
+ });
+ using var sub = obs.Subscribe(item => ch.Writer.TryWrite(item));
+ return TypedResults.ServerSentEvents(ch.Reader.ReadAllAsync(ct));
```

- [ ] `Cache-Control: no-cache` and `X-Accel-Buffering: no` emitted on SSE/NDJSON endpoints.
- [ ] `[EnumeratorCancellation]` applied on all `IAsyncEnumerable<T>` producers.
- [ ] Zero `IObservable<T>.ToAsyncEnumerable()` bridges; bounded `Channel<T>` used instead.
- [ ] Clients use `HttpCompletionOption.ResponseHeadersRead` and bounded NDJSON line lengths.
- [ ] Zero global Kestrel limit removals (`MaxRequestBodySize = null`, `MinRequestBodyDataRate = null`).
- [ ] `Results.Stream` validates canonical paths and opens streams before committing HTTP `200`.
