# 04: SignalR Typed Hubs, TypedSignalR.Client & TSRC Rules (.NET 8--10)

- **Side**: Server + Client + Shared (`S+C+Shared`)
- **Upstream Baseline**: `nenoNaninu/TypedSignalR.Client` (`master @ bb3f74c`, MIT)

## Contents

- [1. Shared Contracts & Strongly Typed Hub](#1-shared-contracts--strongly-typed-hub)
- [2. TypedSignalR.Client Source-Generated Proxies](#2-typedsignalrclient-source-generated-proxies)
- [3. IHubConnectionObserver & Jittered Reconnection](#3-ihubconnectionobserver--jittered-reconnection)
- [4. Analyzer Diagnostics (TSRC000--TSRC008) & Native AOT](#4-analyzer-diagnostics-tsrc000--tsrc008--native-aot)
- [5. Bad-to-Good Hardening Diffs & Checklist](#5-bad-to-good-hardening-diffs--checklist)

## 1. Shared Contracts & Strongly Typed Hub

Keep hub and receiver interfaces in a lightweight shared assembly free of
ASP.NET Core server packages so both `Hub<TReceiver>` and C# clients verify
method names and argument types at compile time.

```csharp
namespace MyApp.Realtime.Contracts;

public interface IChatHub
{
    Task JoinRoomAsync(string roomId);
    Task SendMessageAsync(string roomId, string message);
}

public interface IChatReceiver
{
    Task ReceiveMessageAsync(string senderId, string message);
}
```

Server hub implementation (`internal sealed`, `[Authorize]`, `HubException` for
safe client-facing errors):

```csharp
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using MyApp.Realtime.Contracts;

[Authorize]
internal sealed class ChatHub : Hub<IChatReceiver>, IChatHub
{
    public async Task JoinRoomAsync(string roomId)
    {
        if (string.IsNullOrWhiteSpace(roomId) || roomId.Length > 64)
            throw new HubException("Invalid room identifier.");

        await Groups.AddToGroupAsync(Context.ConnectionId, roomId, Context.ConnectionAborted);
    }

    public async Task SendMessageAsync(string roomId, string message)
    {
        if (string.IsNullOrWhiteSpace(message) || message.Length > 2048)
            throw new HubException("Message rejected.");

        var sender = Context.UserIdentifier ?? "anonymous";
        await Clients.Group(roomId).ReceiveMessageAsync(sender, message);
    }
}
```

> Always verify tenant or room claim ownership before calling
> `Groups.AddToGroupAsync` (see `05_signalr_auth_backplane_streaming_and_diffs.md`).

## 2. TypedSignalR.Client Source-Generated Proxies

Use `TypedSignalR.Client` in Console, Worker, WPF, MAUI, or test clients to
replace magic-string `InvokeAsync("...")` and `connection.On(...)` calls with
compile-time generated binders.

```csharp
using Microsoft.AspNetCore.SignalR.Client;
using MyApp.Realtime.Contracts;
using TypedSignalR.Client;

internal sealed class ConsoleChatReceiver : IChatReceiver
{
    public Task ReceiveMessageAsync(string senderId, string message)
    {
        Console.WriteLine($"[{senderId}] {message}");
        return Task.CompletedTask;
    }
}

public static async Task RunClientAsync(Uri hubUri, CancellationToken ct)
{
    await using var connection = new HubConnectionBuilder()
        .WithUrl(hubUri)
        .WithAutomaticReconnect()
        .Build();

    var proxy = connection.CreateHubProxy<IChatHub>(ct);
    using var subscription = connection.Register<IChatReceiver>(new ConsoleChatReceiver());

    await connection.StartAsync(ct);
    await proxy.JoinRoomAsync("general");
    await proxy.SendMessageAsync("general", "hello");
}
```

Optional `[Hub]` / `[Receiver]` attributes mark shared contracts explicitly for
tooling conventions:

```csharp
using TypedSignalR.Client;

[Hub]
public interface IOrderHub
{
    Task SubscribeAsync(string orderId);
}

[Receiver]
public interface IOrderReceiver
{
    Task OnStatusChangedAsync(string orderId, string status);
}
```

## 3. IHubConnectionObserver & Jittered Reconnection

Implement `IHubConnectionObserver` alongside the receiver interface to handle
`OnClosed`, `OnReconnecting`, and `OnReconnected` (group rejoin / state resync)
in one cohesive class. Pair with a bounded, jittered `IRetryPolicy` to avoid
thundering-herd reconnect storms.

```csharp
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.Logging;
using MyApp.Realtime.Contracts;
using TypedSignalR.Client;

internal sealed class RoomSessionObserver(
    ILogger<RoomSessionObserver> logger,
    Func<Task> rejoinAsync) : IChatReceiver, IHubConnectionObserver
{
    public Task ReceiveMessageAsync(string senderId, string message)
    {
        logger.LogInformation("Message received from {SenderId}", senderId);
        return Task.CompletedTask;
    }

    public Task OnClosed(Exception? exception)
    {
        logger.LogWarning(exception, "SignalR connection closed.");
        return Task.CompletedTask;
    }

    public Task OnReconnecting(Exception? exception)
    {
        logger.LogInformation(exception, "SignalR reconnecting.");
        return Task.CompletedTask;
    }

    public async Task OnReconnected(string? connectionId)
    {
        logger.LogInformation("SignalR reconnected ({ConnectionId}); rejoining groups.", connectionId);
        await rejoinAsync();
    }
}

internal sealed class JitteredRetryPolicy : IRetryPolicy
{
    private static readonly TimeSpan MaxDelay = TimeSpan.FromSeconds(30);

    public TimeSpan? NextRetryDelay(RetryContext retryContext)
    {
        if (retryContext.PreviousRetryCount >= 10)
            return null;

        var expSeconds = Math.Min(Math.Pow(2, retryContext.PreviousRetryCount), MaxDelay.TotalSeconds);
        var jitterMs = Random.Shared.Next(0, 1000);
        return TimeSpan.FromSeconds(expSeconds) + TimeSpan.FromMilliseconds(jitterMs);
    }
}
```

## 4. Analyzer Diagnostics (TSRC000--TSRC008) & Native AOT

| Rule ID | Severity | Requirement | Fix |
| --- | --- | --- | --- |
| `TSRC000` | Error | Unexpected generator exception | Inspect contract syntax or open repro |
| `TSRC001` | Error | Type argument must be an interface | Pass `interface`, not class or struct |
| `TSRC002` | Error | Only method definitions allowed | Remove properties, events, and fields |
| `TSRC003` | Error | Hub return type invalid | Use `Task`, `Task<T>`, `IAsyncEnumerable<T>`, `Task<IAsyncEnumerable<T>>`, or `Task<ChannelReader<T>>` |
| `TSRC004` | Error | Receiver return type invalid | Use `Task` or `Task<T>` only |
| `TSRC005` | Error | `CancellationToken` misuse | Allow `CancellationToken` only on server-to-client streaming hub methods |
| `TSRC006` | Error | Multiple `CancellationToken` params | Keep at most one `CancellationToken` |
| `TSRC007` | Error | Mixed streaming params | Do not pass `IAsyncEnumerable<T>` / `ChannelReader<T>` into server-streaming methods |
| `TSRC008` | Error | Client-streaming return type | Return `Task` (not `Task<T>`) for client-to-server streaming |

```csharp
using System.Threading.Channels;

// INVALID: Fails TSRC002 (property), TSRC003 (void), TSRC005 (CT on non-stream), TSRC008 (Task<int>).
public interface IBadHub
{
    string Name { get; }
    void Ping();
    Task SaveAsync(string x, CancellationToken ct);
    Task<int> UploadAsync(ChannelReader<byte[]> chunks);
}

// VALID: Passes all TSRC001--TSRC008 checks.
public interface IGoodHub
{
    Task PingAsync();
    Task SaveAsync(string x);
    IAsyncEnumerable<int> WatchAsync(string topic, CancellationToken ct);
    Task UploadAsync(ChannelReader<byte[]> chunks);
}
```

**Native AOT**: `TypedSignalR.Client` eliminates reflection for proxy dispatch
by emitting concrete binder types at compile time. Still register a
`System.Text.Json` `JsonSerializerContext` for trimmed or AOT JSON payloads:

```csharp
.AddJsonProtocol(o =>
    o.PayloadSerializerOptions.TypeInfoResolverChain.Insert(0, AppJsonContext.Default))
```

## 5. Bad-to-Good Hardening Diffs & Checklist

```diff
- // BAD: Magic strings, zero-delay reconnect storm, no disposal.
- var conn = new HubConnectionBuilder().WithUrl(hubUri)
-     .WithAutomaticReconnect(Enumerable.Repeat(TimeSpan.Zero, 100).ToArray()).Build();
- conn.On<string, string>("ReceiveMessage", (u, m) => Console.WriteLine(m));
- await conn.InvokeAsync("SendMsg", "general", "hello");
+ // GOOD: Source-gen proxy, jittered policy, scoped subscription, await using.
+ await using var conn = new HubConnectionBuilder().WithUrl(hubUri)
+     .WithAutomaticReconnect(new JitteredRetryPolicy()).Build();
+ var hub = conn.CreateHubProxy<IChatHub>(ct);
+ using var sub = conn.Register<IChatReceiver>(observer);
+ await conn.StartAsync(ct);
+ await hub.SendMessageAsync("general", "hello");
```

- [ ] Shared contract assembly contains methods-only interfaces with no server dependencies.
- [ ] Contracts satisfy `TSRC001`--`TSRC008` (`CancellationToken` on server-streaming methods only; unary CT passed to `CreateHubProxy<T>(ct)`).
- [ ] `HubConnection` uses `await using` and receiver `IDisposable` subscriptions are disposed cleanly.
- [ ] `OnReconnected` rejoins groups and resyncs missed state; `IRetryPolicy` uses jitter and returns `null` after max attempts.
- [ ] AOT/trimmed clients attach a `JsonSerializerContext` when using JSON protocol.
