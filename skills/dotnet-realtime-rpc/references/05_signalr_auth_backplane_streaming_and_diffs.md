# 05: SignalR Auth, Keyed DI, Backplane, Streaming & Diffs (.NET 8--10)

- **Side**: Server + Client (`S+C`)
- **Upstream Baseline**: `nenoNaninu/TypedSignalR.Client` (`master @ bb3f74c`, MIT) and ASP.NET Core SignalR

## Contents

- [1. Hub Limits, Keyed DI, Query-Token Auth & Backplane](#1-hub-limits-keyed-di-query-token-auth--backplane)
- [2. Dynamic AccessTokenProvider & MessagePack](#2-dynamic-accesstokenprovider--messagepack)
- [3. Bounded IAsyncEnumerable & ChannelReader Streaming](#3-bounded-iasyncenumerable--channelreader-streaming)
- [4. Security Risk Matrix & Hardening Diffs](#4-security-risk-matrix--hardening-diffs)

## 1. Hub Limits, Keyed DI, Query-Token Auth & Backplane

Always cap `MaximumReceiveMessageSize`, `StreamBufferCapacity`, and
`MaximumParallelInvocationsPerClient`. Add a Redis backplane (with TLS + ACLs)
or Azure SignalR Service whenever scaling past 1 node. Scope browser WebSocket
`?access_token=` extraction strictly to hub route prefixes and scrub the query
parameter from ASP.NET Core and reverse-proxy access logs.

```csharp
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddKeyedScoped<IMessagePublisher, AuditPublisher>("audit");

var redisConnection = builder.Configuration.GetConnectionString("Redis")
    ?? throw new InvalidOperationException("Missing connection string 'Redis'.");

builder.Services.AddSignalR(options =>
{
    options.MaximumReceiveMessageSize = 64 * 1024;
    options.StreamBufferCapacity = 32;
    options.MaximumParallelInvocationsPerClient = 4;
    options.KeepAliveInterval = TimeSpan.FromSeconds(15);
    options.ClientTimeoutInterval = TimeSpan.FromSeconds(30);
    options.EnableDetailedErrors = builder.Environment.IsDevelopment();
})
.AddMessagePackProtocol()
.AddStackExchangeRedis(redisConnection);

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Authority = builder.Configuration["Auth:Authority"];
        options.Audience = builder.Configuration["Auth:Audience"];
        options.RequireHttpsMetadata = true;
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var token = context.Request.Query["access_token"];
                if (!string.IsNullOrEmpty(token) &&
                    context.HttpContext.Request.Path.StartsWithSegments("/hubs/chat"))
                {
                    context.Token = token;
                }
                return Task.CompletedTask;
            }
        };
    });

[Authorize]
internal sealed class SupportHub : Hub
{
    public Task SubmitAsync(
        string text,
        [FromKeyedServices("audit")] IMessagePublisher publisher) =>
        publisher.PublishAsync(text, Context.ConnectionAborted);
}
```

> Configure sticky sessions or WebSocket-only transport when using the Redis
> backplane behind load balancers.

## 2. Dynamic AccessTokenProvider & MessagePack

Never bake a static `Authorization` header onto `HubConnection` -- tokens expire
and break automatic reconnects. Supply `options.AccessTokenProvider` so every
reconnect fetches a fresh short-lived JWT, and pair with `AddMessagePackProtocol`
to shrink binary frame sizes.

```csharp
using Microsoft.AspNetCore.SignalR.Client;

await using var connection = new HubConnectionBuilder()
    .WithUrl("https://api.example.com/hubs/chat", options =>
    {
        options.AccessTokenProvider = async () => await tokenService.GetFreshAccessTokenAsync();
    })
    .AddMessagePackProtocol()
    .WithAutomaticReconnect([
        TimeSpan.Zero,
        TimeSpan.FromSeconds(2),
        TimeSpan.FromSeconds(10),
        TimeSpan.FromSeconds(30)
    ])
    .Build();
```

## 3. Bounded IAsyncEnumerable & ChannelReader Streaming

Decorate server-streaming `CancellationToken` parameters with
`[EnumeratorCancellation]`, cap client-to-server uploaded item counts, and
always use `Channel.CreateBounded<T>` completed in `finally`.

```csharp
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

internal sealed record MetricPoint(double Value);

[Authorize]
internal sealed class TelemetryHub(IMetricSource metrics) : Hub
{
    private const int MaxClientItemsPerStream = 1000;

    public async IAsyncEnumerable<MetricPoint> SubscribeAsync(
        string deviceId,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await foreach (var point in metrics.ReadAsync(deviceId, cancellationToken))
        {
            yield return point;
        }
    }

    public async Task UploadBatchAsync(ChannelReader<MetricPoint> stream)
    {
        var count = 0;
        while (await stream.WaitToReadAsync(Context.ConnectionAborted))
        {
            while (stream.TryRead(out var item))
            {
                if (++count > MaxClientItemsPerStream)
                    throw new HubException("Stream item limit exceeded.");
                _ = item; // persist safely
            }
        }
    }
}
```

C# client streaming consumer and bounded producer:

```csharp
using System.Threading.Channels;
using Microsoft.AspNetCore.SignalR.Client;

public static async Task StreamBothWaysAsync(HubConnection conn, CancellationToken ct)
{
    await foreach (var point in conn.StreamAsync<MetricPoint>("SubscribeAsync", "dev-1", ct))
    {
        Console.WriteLine(point.Value);
    }

    var channel = Channel.CreateBounded<MetricPoint>(new BoundedChannelOptions(64)
    {
        SingleReader = true,
        FullMode = BoundedChannelFullMode.Wait
    });

    var sendTask = conn.SendAsync("UploadBatchAsync", channel.Reader, ct);
    try
    {
        await channel.Writer.WriteAsync(new MetricPoint(42.0), ct);
    }
    finally
    {
        channel.Writer.TryComplete();
    }
    await sendTask;
}
```

## 4. Security Risk Matrix & Hardening Diffs

| Risk | Anti-Pattern | Hardened Pattern | Impact |
| --- | --- | --- | --- |
| Silent break | Magic-string `SendAsync("Recieve")` | `Hub<TReceiver>` + `TypedSignalR.Client` | `[ ]` -> `[+]` |
| Auth bypass | Unauthenticated hub or unchecked `JoinTenant(id)` | `[Authorize]` + verify caller `tid` claim | `[-]` -> `[+]` |
| Token leak | Reading `?access_token` globally or logging query | Scope to `/hubs/*` + scrub access logs | `[-]` -> `[+]` |
| Stale auth | Static `Authorization` header on client | Dynamic `options.AccessTokenProvider` | `[-]` -> `[+]` |
| Memory DoS | `MaximumReceiveMessageSize = null` | Explicit `64 KiB` + `StreamBufferCapacity` | `[-]` -> `[+]` |
| Hardcoded key | Dev JWT signing keys in source/config | Externalized OIDC/JWT `Authority` + `Audience` | `[-]` -> `[+]` |

```diff
- // BAD: Allows any authenticated user to join any tenant group verbatim.
- public Task JoinTenant(string tenantId) =>
-     Groups.AddToGroupAsync(Context.ConnectionId, tenantId);
+ // GOOD: Verifies caller tenant claim matches requested group before joining.
+ public Task JoinTenant(string tenantId)
+ {
+     var callerTenant = Context.User?.FindFirst("tenant_id")?.Value;
+     if (callerTenant is null || !string.Equals(callerTenant, tenantId, StringComparison.Ordinal))
+         throw new HubException("Forbidden.");
+     return Groups.AddToGroupAsync(Context.ConnectionId, $"tenant:{callerTenant}", Context.ConnectionAborted);
+ }
```

```diff
- // BAD: Unbounded payload size, detailed errors enabled, global query-token read.
- options.MaximumReceiveMessageSize = null;
- options.EnableDetailedErrors = true;
- if (!string.IsNullOrEmpty(context.Request.Query["access_token"]))
-     context.Token = context.Request.Query["access_token"];
+ // GOOD: Tight bounds, env-gated errors, path-scoped token extraction.
+ options.MaximumReceiveMessageSize = 64 * 1024;
+ options.MaximumParallelInvocationsPerClient = 4;
+ options.StreamBufferCapacity = 32;
+ options.EnableDetailedErrors = builder.Environment.IsDevelopment();
+ if (!string.IsNullOrEmpty(token) && context.HttpContext.Request.Path.StartsWithSegments("/hubs/chat"))
+     context.Token = token;
```

- [ ] `[Authorize]` enforced at hub class level (or global `FallbackPolicy`).
- [ ] Every `Groups.AddToGroupAsync` validates caller tenant/room claim ownership.
- [ ] `MaximumReceiveMessageSize`, `StreamBufferCapacity`, `MaximumParallelInvocationsPerClient`, and keep-alives set explicitly.
- [ ] Query-string `access_token` extraction scoped to hub paths and scrubbed from logs.
- [ ] C# clients use dynamic `AccessTokenProvider` and `AddMessagePackProtocol` where appropriate.
- [ ] Multi-node deployments enable Redis backplane (TLS + ACL) or Azure SignalR Service.
