# Akka .NET Fault Tolerance, Supervision & Routing

## Context

Akka .NET's "let it crash" model isolates transient failures inside child actors supervised by parent strategies (`OneForOneStrategy`, `AllForOneStrategy`, `BackoffSupervisor`). Upstream examples inspected: `src/examples/FaultTolerance/Program.cs` and `src/examples/Routing/`.

## 1. Explicit `OneForOneStrategy` Supervision Tree

Override `SupervisorStrategy` on parent actors to separate transient recoverable faults (`Restart`), bad-message faults (`Resume`), and fatal unrecoverable corruption (`Stop`).

```csharp
using Akka.Actor;
using Akka.Event;

internal sealed class TransientDbException(string message) : Exception(message);
internal sealed class CorruptPayloadException(string message) : Exception(message);

internal sealed class JobSupervisor : ReceiveActor
{
    private readonly ILoggingAdapter _log = Context.GetLogger();
    private readonly IActorRef _worker;

    public JobSupervisor()
    {
        _worker = Context.ActorOf(Props.Create<WorkerActor>(), "worker");
        Context.Watch(_worker);

        Receive<string>(cmd => _worker.Forward(cmd));
        Receive<Terminated>(t =>
        {
            _log.Error("Worker {0} terminated permanently; escalating or alerting.", t.ActorRef.Path);
            Context.Stop(Self);
        });
    }

    protected override SupervisorStrategy SupervisorStrategy() =>
        new OneForOneStrategy(
            maxNrOfRetries: 5,
            withinTimeRange: TimeSpan.FromMinutes(1),
            localOnlyDecider: ex => ex switch
            {
                TransientDbException => Directive.Restart,
                CorruptPayloadException => Directive.Resume,
                _ => Directive.Escalate
            });
}

internal sealed class WorkerActor : ReceiveActor
{
    public WorkerActor()
    {
        Receive<string>(msg =>
        {
            if (msg == "poison") throw new CorruptPayloadException("Malformed input");
            if (msg == "blip") throw new TransientDbException("Connection reset");
            Sender.Tell($"ok:{msg}");
        });
    }
}
```

## 2. Exponential Backoff Supervisor for Flaky External Dependencies

Wrap actors talking to flaky databases or external APIs in `BackoffSupervisor` so rapid crashes do not create restart storms.

```csharp
using Akka.Actor;
using Akka.Pattern;

public static class BackoffFactory
{
    public static Props CreateBackedOffWorker(Props innerProps) =>
        BackoffSupervisor.Props(
            Backoff.OnFailure(
                childProps: innerProps,
                childName: "flaky-worker",
                minBackoff: TimeSpan.FromSeconds(1),
                maxBackoff: TimeSpan.FromSeconds(30),
                randomFactor: 0.2)
            .WithSupervisorStrategy(new OneForOneStrategy(ex => ex switch
            {
                TimeoutException => Directive.Restart,
                _ => Directive.Stop
            })));
}
```

## 3. Pool Routing with Bounded Throughput

Use `RoundRobinPool` or `SmallestMailboxPool` with explicit pool size and optional resizer to bound concurrency rather than spawning unbounded actors.

```csharp
using Akka.Actor;
using Akka.Routing;

public static class RouterFactory
{
    public static IActorRef CreateWorkerPool(ActorSystem system, Props workerProps)
    {
        var routerConfig = new SmallestMailboxPool(nrOfInstances: 4)
            .WithSupervisorStrategy(new OneForOneStrategy(
                maxNrOfRetries: 3,
                withinTimeRange: TimeSpan.FromSeconds(30),
                localOnlyDecider: _ => Directive.Restart));

        return system.ActorOf(workerProps.WithRouter(routerConfig), "worker-pool");
    }
}
```

## Checklist

- `[+]` Use `OneForOneStrategy` (default) when sibling children are independent; reserve `AllForOneStrategy` only when children share invariant state.
- `[+]` Bound `maxNrOfRetries` and `withinTimeRange` so permanent bugs stop instead of spinning CPU forever.
- `[+]` Wrap remote-IO actors with `Backoff.OnFailure(..., randomFactor: 0.2)` to add jitter against thundering herds.
- `[-]` Do not use `Directive.Resume` after catching `NullReferenceException` or corrupted internal fields -- restart cleanly instead.
