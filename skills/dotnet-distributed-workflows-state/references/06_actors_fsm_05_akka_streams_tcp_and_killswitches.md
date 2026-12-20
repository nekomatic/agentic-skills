# Akka.Streams, TcpEchoService & KillSwitches

## Context

`Akka.Streams` (`akkadotnet/akka.net`, `dev @ 534fb68`, Apache-2.0) implements demand-driven reactive streams with dynamic backpressure, supervision deciders, and graceful shutdown via `KillSwitches`. Upstream examples inspected: `src/examples/Streams/`, `src/examples/TcpEchoService.Server/Actors.cs`, and `src/examples/Stocks/`.

## 1. Demand-Driven Graph with `Buffer`, `GroupedWithin` & `KillSwitch`

Wire a `UniqueKillSwitch` (or `SharedKillSwitch` for multiple graphs) so host shutdown completes in-flight elements gracefully before terminating the `ActorSystem`.

```csharp
using Akka.Actor;
using Akka.Streams;
using Akka.Streams.Dsl;

internal sealed record MetricEvent(string Key, double Value);

internal static class MetricsStreamPipeline
{
    public static (IUniqueKillSwitch KillSwitch, Task Completion) Start(
        ActorSystem system,
        Source<MetricEvent, Akka.NotUsed> source,
        Func<IEnumerable<MetricEvent>, Task> flushBatchAsync)
    {
        var decider = Supervision.Decider(ex => ex switch
        {
            FormatException => Supervision.Directive.Resume,
            _ => Supervision.Directive.Restart
        });

        var settings = ActorMaterializerSettings.Create(system)
            .WithSupervisionStrategy(decider)
            .WithInputBuffer(initialSize: 16, maxSize: 64);

        var materializer = system.Materializer(settings);

        return source
            .ViaMaterialized(KillSwitches.Single<MetricEvent>(), Keep.Right)
            .Buffer(size: 128, OverflowStrategy.Backpressure)
            .Throttle(elements: 500, per: TimeSpan.FromSeconds(1), maximumBurst: 100, ThrottleMode.Shaping)
            .GroupedWithin(n: 50, duration: TimeSpan.FromSeconds(2))
            .SelectAsync(parallelism: 2, async batch =>
            {
                await flushBatchAsync(batch);
                return Akka.Done.Instance;
            })
            .ToMaterialized(Sink.Ignore<Akka.Done>(), Keep.Both)
            .Run(materializer);
    }
}
```

## 2. Hardened TCP Actor Server (`TcpEchoService.Server` Pattern)

Upstream `src/examples/TcpEchoService.Server/Actors.cs` registers one child `EchoConnectionHandler` per `Tcp.Connected` event and watches the connection actor for cleanup. In production, enforce a **maximum concurrent connection cap** and **frame length limit** so slow or flooding clients cannot exhaust memory.

```csharp
using System.Net;
using Akka.Actor;
using Akka.IO;

internal sealed class BoundedTcpServer : ReceiveActor
{
    private readonly int _maxConnections;
    private readonly HashSet<IActorRef> _handlers = [];
    private IActorRef? _listener;

    public BoundedTcpServer(EndPoint endpoint, int maxConnections = 1024)
    {
        _maxConnections = maxConnections;
        Context.System.Tcp().Tell(new Tcp.Bind(Self, endpoint));

        Receive<Tcp.Bound>(_ => _listener = Sender);

        Receive<Tcp.Connected>(_ =>
        {
            if (_handlers.Count >= _maxConnections)
            {
                Sender.Tell(Tcp.Abort.Instance); // Shed excess connections immediately
                return;
            }

            var handler = Context.ActorOf(Props.Create(() => new EchoHandler(Sender)));
            _handlers.Add(handler);
            Context.Watch(handler);
            Sender.Tell(new Tcp.Register(handler));
        });

        Receive<Terminated>(t => _handlers.Remove(t.ActorRef));

        Receive<Tcp.Unbound>(_ => Context.Stop(Self));
    }

    protected override void PostStop()
    {
        _listener?.Tell(Tcp.Unbind.Instance);
        base.PostStop();
    }
}

internal sealed class EchoHandler : ReceiveActor
{
    private const int MaxFrameBytes = 64 * 1024;
    private readonly IActorRef _connection;

    public EchoHandler(IActorRef connection)
    {
        _connection = connection;
        Context.Watch(connection);

        Receive<Tcp.Received>(msg =>
        {
            if (msg.Data.Count > MaxFrameBytes)
            {
                _connection.Tell(Tcp.Abort.Instance);
                Context.Stop(Self);
                return;
            }
            _connection.Tell(Tcp.Write.Create(msg.Data));
        });

        Receive<Tcp.ConnectionClosed>(_ => Context.Stop(Self));
        Receive<Terminated>(_ => Context.Stop(Self));
    }
}
```

## Checklist

- `[+]` Always attach `KillSwitches.Single` or `KillSwitches.Shared` to infinite streams and call `killSwitch.Shutdown` during `IHostedService.StopAsync`.
- `[+]` Prefer `OverflowStrategy.Backpressure` for lossless stages; emit a drop metric if choosing `DropHead`/`DropNew`.
- `[+]` Cap concurrent TCP child actors and per-frame byte lengths (`MaxFrameBytes`) to prevent DoS.
- `[-]` Do not call `msg.Data.ToArray` + `Console.WriteLine` per TCP packet on hot paths (allocates per chunk and stalls stdout).
