# Antipatterns: Stateless Races, Blocking Actors & KillSwitch Diffs

## Context

This reference collects the highest-impact bugs and security traps when using `Stateless` or `Akka .NET`, with concise bad-to-good `.NET 8/9/10` hardening diffs.

## 1. Diff: Singleton `Stateless.StateMachine` Race

```csharp
// [-] BAD: Singleton FSM shared across concurrent HTTP requests -> corrupted transitions!
builder.Services.AddSingleton<OrderStateMachine>();

// [+] GOOD: Scoped per request/entity, initialized from persisted state + optimistic concurrency
builder.Services.AddScoped<OrderStateMachine>();
// Or instantiate inside domain aggregate constructor:
public static SupportTicket Load(TicketRow row) => new(row.State, row.Assignee);
```

## 2. Diff: Blocking `.Result` / `.Wait` Inside Actor `Receive`

Blocking inside `Receive<T>` pins an Akka dispatcher thread and can starve the entire `ActorSystem` (or deadlock when awaiting `Ask` back to a busy parent).

```csharp
// [-] BAD: Thread-pool starvation + sender lost if mixed with async
Receive<LoadOrder>(msg =>
{
    var status = _http.GetStringAsync(msg.Url).Result; // BLOCKS dispatcher thread!
    Sender.Tell(status);
});

// [+] GOOD: Non-blocking PipeTo with captured recipient
Receive<LoadOrder>(msg =>
{
    var replyTo = Sender;
    _http.GetStringAsync(msg.Url)
        .PipeTo(replyTo, success: body => body, failure: ex => new Status.Failure(ex));
});
```

## 3. Diff: Capturing `Sender` Inside an Async Continuation

```csharp
// [-] BAD: Sender is mutated to ActorRefs.NoSender (or another actor!) after await
ReceiveAsync<LoadOrder>(async msg =>
{
    var status = await _http.GetStringAsync(msg.Url);
    Sender.Tell(status); // Wrong recipient or deadLetters!
});

// [+] GOOD: Capture replyTo before the first await
ReceiveAsync<LoadOrder>(async msg =>
{
    var replyTo = Sender;
    var status = await _http.GetStringAsync(msg.Url);
    replyTo.Tell(status);
});
```

## 4. Diff: Missing `KillSwitch` on Infinite `Akka.Streams` Graph

```csharp
// [-] BAD: Stream cannot be cleanly drained on SIGTERM; buffered items vanish on exit
source.GroupedWithin(50, TimeSpan.FromSeconds(1))
    .RunForeach(batch => SaveBatch(batch), materializer);

// [+] GOOD: Materialize a UniqueKillSwitch and invoke Shutdown() in StopAsync
var (killSwitch, done) = source
    .ViaMaterialized(KillSwitches.Single<string>(), Keep.Right)
    .GroupedWithin(50, TimeSpan.FromSeconds(1))
    .ToMaterialized(Sink.ForEachAsync<IEnumerable<string>>(1, SaveBatchAsync), Keep.Both)
    .Run(materializer);

// On graceful shutdown:
killSwitch.Shutdown();
await done.WaitAsync(TimeSpan.FromSeconds(10));
```

## Quick Triage Table

| Symptom | Root Cause | Fix |
| --- | --- | --- |
| Intermittent `InvalidOperationException` in `Stateless` | Shared singleton or timer callback race | Scope per entity; serialize transitions |
| `ActorSystem` stalls under load with low CPU | `.Result`/`.Wait` inside `Receive` | Switch to `PipeTo` |
| `Ask` replies never arrive (go to `deadLetters`) | Captured `Sender` after `await` | Save `var replyTo = Sender;` before async call |
| Deploys drop in-flight stream batches | Missing `KillSwitch` drain | Wire `KillSwitches.Single` + `StopAsync` |
| OOM during TCP port scan/flood | Unbounded child actor creation | Cap `_handlers.Count` + `MaxFrameBytes` |
