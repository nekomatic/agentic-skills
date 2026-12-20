# Akka .NET Actors, Akka.Hosting & ASP.NET Core Integration

## Context

`akkadotnet/akka.net` (`dev @ 534fb68`, Apache-2.0) pairs naturally with `Akka.Hosting` so actors participate cleanly in .NET `IServiceCollection` DI, structured logging, health checks, and graceful host shutdown. Upstream examples inspected: `src/examples/HelloAkka/`, `src/examples/Hosting/`, and `src/examples/AspNetCore/`.

## 1. Non-Blocking `ReceiveActor` with `PipeTo`

Never block inside `ReceiveAsync` or call `.Result`/`.Wait` inside `Receive`. Start async I/O and pipe the immutable result message back to `Self` so the actor stays responsive to other messages and supervision.

```csharp
using Akka.Actor;
using Akka.Event;

internal sealed record LookupOrder(string OrderId);
internal sealed record OrderLoaded(string OrderId, string Status);
internal sealed record OrderLoadFailed(string OrderId, string Error);

public interface IOrderStatusClient
{
    Task<string> FetchStatusAsync(string orderId, CancellationToken ct);
}

internal sealed class OrderCoordinatorActor : ReceiveActor
{
    private readonly ILoggingAdapter _log = Context.GetLogger();
    private readonly IOrderStatusClient _client;
    private readonly Dictionary<string, string> _cache = [];

    public OrderCoordinatorActor(IOrderStatusClient client)
    {
        _client = client;

        Receive<LookupOrder>(msg =>
        {
            if (_cache.TryGetValue(msg.OrderId, out var status))
            {
                Sender.Tell(new OrderLoaded(msg.OrderId, status));
                return;
            }

            var replyTo = Sender; // Capture Sender BEFORE leaving synchronous handler!
            _client.FetchStatusAsync(msg.OrderId, CancellationToken.None)
                .PipeTo(
                    recipient: Self,
                    success: s => new OrderLoaded(msg.OrderId, s),
                    failure: ex => new OrderLoadFailed(msg.OrderId, ex.Message));

            _log.Debug("Dispatched async lookup for {0} requested by {1}", msg.OrderId, replyTo);
        });

        Receive<OrderLoaded>(msg =>
        {
            _cache[msg.OrderId] = msg.Status;
            _log.Info("Cached order {0} -> {1}", msg.OrderId, msg.Status);
        });

        Receive<OrderLoadFailed>(msg =>
            _log.Warning("Lookup failed for {0}: {1}", msg.OrderId, msg.Error));
    }
}
```

## 2. `Akka.Hosting` + ASP.NET Core Minimal API Wiring

Use `AddAkka(...)` with `WithActors(...)` and register typed actor keys in `ActorRegistry`. Endpoints inject `IRequiredActor<TKey>` and pass explicit request timeouts to `Ask`.

```csharp
using Akka.Actor;
using Akka.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

internal sealed class OrderActorKey;

internal static class AkkaWebSetup
{
    public static void Configure(WebApplicationBuilder builder)
    {
        builder.Services.AddSingleton<IOrderStatusClient, HttpOrderStatusClient>();
        builder.Services.AddAkka("OrdersSystem", config =>
        {
            config.WithActors((system, registry, resolver) =>
            {
                // Resolve DI services via IDependencyResolver (never capture scoped DbContext!):
                var props = resolver.Props<OrderCoordinatorActor>();
                var actor = system.ActorOf(props, "order-coordinator");
                registry.Register<OrderActorKey>(actor);
            });
        });
    }

    public static void MapEndpoints(WebApplication app)
    {
        app.MapGet("/orders/{id}/status", async (
            string id,
            IRequiredActor<OrderActorKey> required,
            CancellationToken ct) =>
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(3));

            var reply = await required.ActorRef.Ask<object>(new LookupOrder(id), cts.Token);
            return reply switch
            {
                OrderLoaded loaded => Results.Ok(loaded),
                OrderLoadFailed failed => Results.Problem(failed.Error, statusCode: 502),
                _ => Results.StatusCode(500)
            };
        });
    }
}

internal sealed class HttpOrderStatusClient : IOrderStatusClient
{
    public Task<string> FetchStatusAsync(string orderId, CancellationToken ct) =>
        Task.FromResult("Confirmed");
}
```

## Checklist

- `[+]` Always capture `var replyTo = Sender;` synchronously before starting async work; `Sender` changes on the next message.
- `[+]` Always pass a bounded `TimeSpan` or `CancellationToken` to `Ask<T>(msg, ct)` from HTTP endpoints.
- `[+]` Use `resolver.Props<TActor>` from `Akka.Hosting` for singleton/transient DI dependencies.
- `[-]` Never inject a scoped EF Core `DbContext` into a long-lived actor constructor; create an `IServiceScopeFactory.CreateAsyncScope` inside short-lived async helpers instead.
