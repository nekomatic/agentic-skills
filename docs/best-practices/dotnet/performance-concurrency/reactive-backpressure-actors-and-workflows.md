# Reactive Backpressure, Actors & Durable Workflows (<= .NET 10)

- **Domain**: `design-patterns-and-reactive`
- **Target Scope**: `.NET 8`, `.NET 9`, `.NET 10` (no `.NET 11`-only APIs or monikers)
- **Side**: Server-side ASP.NET Core C# + Worker / Actor / Orchestrator C#
- **Justification Rubric**: [5-Pillar Methodology](../../methodology.md) (`Correctness/Concurrency`, `Security`, `Performance/Memory`, `Maintainability/AOT`, `Ops/Licensing/Cost`)
- **Primary Evidence**: `INV-006/02`, `INV-006/03`, `INV-004/04`, `INV-013/02`, `INV-013/04`

## 1. Context & When to Apply

Apply these practices when processing asynchronous event streams with bursty producers, bridging push-based Rx.NET observables into pull-based `IAsyncEnumerable<T>`, modeling stateful single-threaded mailboxes/actors (`Channel<T>`, `Orleans`, `Akka.NET`), or orchestrating durable multi-step workflows that survive pod restarts (`Temporal`, `Durable Task`, `Elsa`, `Dapr Workflows`).

**Core tension:** Unbounded queues convert temporary downstream slowdowns into OOM crashes; code-replay workflow engines break catastrophically on non-deterministic calls (`DateTime.Now`, `Guid.NewGuid()`, raw HTTP); and workflow histories persist sensitive arguments indefinitely unless scrubbed.

## 2. Decision & Justification Matrix (`[+]` vs. `[ ]` vs. `[-]`)

| ID | Class | Pattern / Practice | Correctness | Security | Perf / Mem | Maint / AOT | Ops / License / Cost | Primary Evidence |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| `BP-01` | `[+]` | Bounded `Channel<T>` + `itemDropped` Telemetry | Explicit backpressure | Mitigates OOM DoS | Zero-lock fast path | Built-in, AOT-safe | Drop-rate alerts | `INV-006/02` P03, P04 |
| `BP-02` | `[+]` | Bounded Bridge: Rx.NET -> `Channel<T>` -> `IAsyncEnumerable<T>` | Clean cancellation | Bounded RAM | Pull-driven pacing | Composable async | Predictable memory | `INV-006/02` P08 |
| `BP-03` | `[+]` | Deterministic Replay Discipline (`Temporal` / `Durable Task`) | Safe crash recovery | Replay-safe loggers | Cheap history replay | Explicit Activity split | Avoids stuck runs | `INV-006/03` P06-P08 |
| `BP-04` | `[+]` | End-to-End Cross-Boundary Backpressure | No hidden queue blowup | Limits attack RAM | Balanced producer/sink | Clear capacity knobs | Stable tail latency | `INV-006/02` P09 |
| `BP-05` | `[+]` | Lightweight Local `Channel<T>` Mailbox Actor | Single-writer safety | Bounded queue cap | Tiny heap footprint | Zero 3rd-party dep | Simple debugging | `INV-006/03` P05 |
| `CP-01` | `[ ]` | `TPL Dataflow` Bounded Mesh / `Orleans` Virtual Actors | High-level DAG/grain | Auth at ingress | Great cluster scale | Higher conceptual model | Check grain RAM/silo | `INV-006/02` P01; `INV-006/03` P04 |
| `CP-02` | `[ ]` | `Akka.NET` / `Akka.Streams` Supervision & `KillSwitches` | Mature actor model | Isolate failure domain | High throughput | Apache-2.0; steep curve | Cluster ops burden | `INV-006/02` P05, P06; `INV-006/03` P01-P03 |
| `CP-03` | `[ ]` | `Elsa` Activity-Graph / `Dapr Workflows` | No code-replay trap | Lock down Studio/APIs | DB bookmark overhead | Low-code / polyglot | MIT / Apache-2.0 | `INV-006/03` P09, P10 |
| `CP-04` | `[ ]` | `Cysharp/R3` (`1.3.1`, MIT) vs. `Rx.NET` Push Engine | `OnErrorResume` avoids silent kill | `ObservableTracker` catches leaks | Low alloc; `AwaitOperation` | `TimeProvider`/`FrameProvider` | Must call `Synchronize()` | `INV-013/02`, `04` |
| `AP-01` | `[-]` | Unbounded Queues (`CreateUnbounded` / Unbounded `Buffer`) | Hides saturation | Memory-exhaustion DoS | Unbounded heap growth | Masks slow sinks | Sudden OOM kills | `INV-006/02` P01, P03 |
| `AP-02` | `[-]` | Naive `BroadcastBlock` Overwrites / Dataflow Deadlocks | Silent item drops | Missing audit msgs | Subtle hangs | Hard-to-diagnose stall | Incomplete pipelines | `INV-006/02` P02 |
| `AP-03` | `[-]` | Non-Deterministic Code Inside Replay Orchestrators | Breaks replay history | Duplicate side effects | Retry storms | Brittle upgrades | Wedged prod workflows | `INV-006/03` P07, P08 |
| `AP-04` | `[-]` | Unauthenticated Workflow Starters / `Query.Contains` & PII History | Exposed triggers/data | Unauth RCE/trigger/PII | History bloat cost | Compliance failure | Audit violation | `INV-006/03` P08 (`ApprovalOrchestratorStarter`) |
| `AP-05` | `[-]` | Untrusted Dynamic Expressions in `Elsa` Workflows | Arbitrary logic exec | Expression injection | CPU exhaustion | Unauditable scripts | Security incident | `INV-006/03` P09 |

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### `BP-01` `[+]` Bounded `System.Threading.Channels` with `itemDropped` Telemetry

- **Why Best Practice**: Forces explicit capacity and overflow strategy (`BoundedChannelFullMode.Wait` for lossless backpressure, or `DropOldest`/`DropNewest` with an `itemDropped` callback incrementing an OTel counter). Prevents producer bursts from exhausting pod memory (`Security`/`Performance`), avoids lock contention (`Correctness`), and provides immediate ops visibility when shedding load (`Ops`).
- **Why Not Alternatives**: `Channel.CreateUnbounded<T>()` pushes backpressure straight to the OS OOM killer (`AP-01`). Raw `ConcurrentQueue<T>` with `Task.Delay` polling wastes CPU and lacks async wakeup.

```csharp
// Original .NET 8-10 bounded channel with explicit drop telemetry
var droppedCounter = meter.CreateCounter<long>("pipeline.items.dropped");
var channel = Channel.CreateBounded<TelemetryEvent>(
    new BoundedChannelOptions(capacity: 1024)
    {
        FullMode = BoundedChannelFullMode.DropOldest,
        SingleReader = true,
        SingleWriter = false
    },
    itemDropped: _ => droppedCounter.Add(1));
```

### `BP-02` `[+]` Safe Rx.NET -> `IAsyncEnumerable<T>` Bridge via Bounded `Channel<T>`

- **Why Best Practice**: Bridges push-based `IObservable<T>` (e.g., `Throttle`, `Sample`, `Switch`) into consumer-paced `IAsyncEnumerable<T>` using a bounded `Channel<T>` that forwards `OnCompleted`/`OnError` and disposes the subscription when `CancellationToken` fires. Avoids unbounded buffering (`Performance`/`Security`) and cleanly handles client disconnects (`Correctness`).
- **Why Not Alternatives**: Built-in `ToAsyncEnumerable()` patterns backed by unbounded `ConcurrentQueue<T>` (`INV-003/04` / `INV-006/02`) let fast publishers OOM slow HTTP/gRPC consumers.

### `BP-03` `[+]` Deterministic Replay Discipline (`Temporal` / `Durable Task`)

- **Why Best Practice**: Keeps orchestrator/workflow functions pure and deterministic: perform all I/O, randomness, and wall-clock reads inside **Activities**, use workflow-provided clocks (`Workflow.UtcNow` / `context.CurrentUtcDateTime`) and `CreateReplaySafeLogger`, and use version gates for in-flight workflow edits. Ensures crash/restart recovery replays identically (`Correctness`), prevents duplicate charges (`Security`), and keeps workers reliable (`Ops`).
- **Why Not Alternatives**: Calling `DateTime.UtcNow`, `Guid.NewGuid()`, or `HttpClient` directly inside an orchestrator corrupts replay history and triggers non-determinism failures (`AP-03`).

```csharp
// Original conceptual Durable Task replay-safe orchestrator pattern
[DurableTask(nameof(OrderApprovalOrchestrator))]
public sealed class OrderApprovalOrchestrator : TaskOrchestrator<OrderInput, string>
{
    public override async Task<string> RunAsync(TaskOrchestrationContext context, OrderInput input)
    {
        var logger = context.CreateReplaySafeLogger<OrderApprovalOrchestrator>();
        var requestId = context.NewGuid(); // Deterministic across replays
        var deadline = context.CurrentUtcDateTime.AddHours(24);
        logger.LogInformation("Waiting approval for {RequestId} until {Deadline}", requestId, deadline);

        using var cts = new CancellationTokenSource();
        var approval = context.WaitForExternalEvent<bool>("Approved");
        var timeout = context.CreateTimer(deadline, cts.Token);
        var winner = await Task.WhenAny(approval, timeout);
        if (winner == approval) { cts.Cancel(); return await approval ? "Approved" : "Rejected"; }
        return "TimedOut";
    }
}
```

### `BP-04` `[+]` End-to-End Cross-Boundary Backpressure

- **Why Best Practice**: Aligns capacity knobs across every hop: Kestrel/`PipeOptions.PauseWriterThreshold`, HTTP/2 flow-control windows, broker `PrefetchCount` (RabbitMQ/Service Bus), and internal `Channel<T>` bounds. Prevents shifting the bottleneck into an unbounded buffer one layer upstream (`Performance`/`Security`/`Ops`).
- **Why Not Alternatives**: Bounding only one internal queue while leaving `PrefetchCount` unlimited still buffers tens of thousands of messages in process RAM.

### `BP-05` `[+]` Lightweight Local `Channel<T>` Mailbox Actor

- **Why Best Practice**: When you only need single-node serialized state mutation (no cluster sharding or durable reminders), a single `Channel<T>` reader loop gives actor semantics (lock-free, sequential state access) with zero external packages, minimal memory, and full Native AOT compatibility.
- **Why Not Alternatives**: Adopting full distributed Akka/Orleans clustering for single-node serialization adds massive operational complexity (`Ops/Cost`).

### `CP-01` `[ ]` `TPL Dataflow` Bounded Mesh or `Microsoft Orleans` Virtual Actors

- **Apply Only When**: Complex in-process DAG fan-out/join (`TPL Dataflow` with explicit `BoundedCapacity` + `MaxDegreeOfParallelism`), or high-scale distributed entity state with durable reminders (`Orleans` `UseOrleans` + `[PersistentState]` + `IRemindable`).
- **Do NOT Apply When**: Simple producer-consumer queues (`BP-01` `Channel<T>` is faster and simpler), or Orleans without silo membership/storage HA configured.
- **Why Conditional**: High expressive power for meshes and virtual actors, traded against Dataflow deadlock subtlety (`AP-02`) or Orleans cluster operational footprint.

### `CP-02` `[ ]` `Akka.NET` / `Akka.Streams` Supervision & `KillSwitches`

- **Apply Only When**: Teams already comfortable with classic actor supervision (`OneForOneStrategy`), cluster sharding, and demand-driven stream graphs (`Throttle`, `GroupedWithin`, graceful `KillSwitches`).
- **Do NOT Apply When**: Standard CRUD web apps or teams unwilling to adopt HOCON/actor-lifecycle operational discipline.
- **Why Conditional**: Apache-2.0 and battle-tested for high-throughput reactive systems, with a steeper learning curve and cluster management overhead.

### `CP-03` `[ ]` `Elsa` Activity-Graph or `Dapr Workflows`

- **Apply Only When**: Long-lived business workflows where non-developers or polyglot K8s teams benefit from persisted activity graphs/bookmarks (`Elsa`, MIT) or Dapr sidecar workflow portability (`Dapr Workflows`, Apache-2.0).
- **Do NOT Apply When**: Exposing Elsa Studio/triggers publicly without strict authZ, or permitting untrusted users to author dynamic workflow expressions (`AP-05`).
- **Why Conditional**: Avoids replay-determinism traps by persisting graph bookmarks (`Correctness`), at the cost of bookmark DB/sidecar overhead and strict management-API lockdown (`Security`).

### `CP-04` `[ ]` `Cysharp/R3` (`1.3.1`, MIT) vs. `Rx.NET` for Push Reactive Pipelines

- **Apply Only When**: Building new `.NET 8--10` push-reactive pipelines, background event processors, or UI/MVVM streams that benefit from `TimeProvider` / `FrameProvider` integration (replacing `Rx.NET` `IScheduler`), non-terminating error handling (`OnErrorResume` + `OnCompleted(Result)`), explicit async backpressure (`AwaitOperation`), and `ObservableTracker` leak inspection (`INV-013/02`, `INV-013/04`).
- **Do NOT Apply When**: Deeply embedded in existing `Rx.NET` (`System.Reactive`) integrations without a migration budget, or expecting concurrent `Subject.OnNext` pushes to be thread-safe automatically (MUST apply `Synchronize()` explicitly when multiple threads push).
- **Why Conditional**: `R3` fixes long-standing `Rx.NET` error-termination and allocation traps (`Correctness`/`Performance`/`Ops`) with MIT licensing, but uses renamed operators (`Where`/`Select` parity, `Debounce` vs. `Throttle`, `OnErrorResume` vs. `OnError`) and requires explicit `Synchronize()` discipline for multi-producer sources.

| Dimension | `Rx.NET` (`System.Reactive`) | `R3` (`Cysharp/R3` `1.3.1`, MIT) |
| --- | --- | --- |
| Error semantics | `OnError` **terminates** subscription | `OnErrorResume` keeps stream alive; `OnCompleted(Result)` signals finish |
| Time / scheduling | `IScheduler` (`TestScheduler`) | `.NET 8+` `TimeProvider` / `FrameProvider` (`FakeTimeProvider`) |
| Async backpressure | Unbounded by default | Explicit `AwaitOperation` (`Sequential`, `Drop`, `Switch`, `Parallel`) |
| Leak diagnostics | Manual tracking | Built-in `ObservableTracker` active-subscription inspection |
| Thread safety | Subject locking rules | Explicit `Synchronize()` required for concurrent pushes |

```csharp
// Original .NET 8-10 R3 push pipeline using TimeProvider & explicit async backpressure
// using R3;
using var sub = events
    .Debounce(TimeSpan.FromMilliseconds(250), timeProvider)
    .SubscribeAwait(
        async (evt, ct) => await handler.ProcessAsync(evt, ct),
        awaitOperation: AwaitOperation.Drop); // explicit backpressure policy
```

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### `AP-01` `[-]` Unbounded Queues (`CreateUnbounded` / Default Dataflow Capacity)

- **What It Looks Like**: Using `Channel.CreateUnbounded<T>()`, omitting `BoundedCapacity` on TPL Dataflow blocks (defaults to unbounded!), or leaving `ConcurrentQueue<T>` uncapped behind an async consumer.
- **Why It Is a Bad Practice**: Violates **Performance**, **Security**, and **Ops** -- a slow downstream DB or traffic burst grows heap silently until the container is OOM-killed, losing every queued item.
- **Replace With**: Explicit `Channel.CreateBounded<T>` with overflow mode and `itemDropped` metrics (`BP-01`).

### `AP-02` `[-]` Naive `BroadcastBlock` Overwrites & Unpropagated Dataflow Completion

- **What It Looks Like**: Using `BroadcastBlock<T>` expecting every downstream consumer to receive every message, or forgetting `PropagateCompletion = true` in linked Dataflow blocks (`INV-006/02` P02).
- **Why It Is a Bad Practice**: Violates **Correctness** -- `BroadcastBlock` only retains the **latest** item and silently overwrites unread values when a target is busy; missing `PropagateCompletion` causes shutdown deadlocks.
- **Replace With**: Fan-out via per-consumer bounded `Channel<T>` (`BP-01`) or explicit `ActionBlock` + `PropagateCompletion = true` and `BoundedCapacity`.

### `AP-03` `[-]` Non-Deterministic Code Inside Replay Workflow Orchestrators

- **What It Looks Like**: Using `DateTime.UtcNow`, `Random`, `Guid.NewGuid()`, static mutable state, or direct `HttpClient`/DB calls inside `Temporal` `[Workflow]` or `Durable Task` `[DurableTask]` orchestrators (`INV-006/03` P07, P08).
- **Why It Is a Bad Practice**: Violates **Correctness** and **Security** -- replay diverges from persisted history, wedging workflows or executing duplicate payments/emails.
- **Replace With**: Move I/O into Activities and use `context.NewGuid()` / `context.CurrentUtcDateTime` / `Workflow.UtcNow` (`BP-03`).

### `AP-04` `[-]` Anonymous Workflow Triggers, Raw Query Matching & PII in History

- **What It Looks Like**: Leaving `AuthorizationLevel.Anonymous` and unvalidated `Query.Contains(...)` parsing on HTTP workflow starters (as flagged in `durabletask-dotnet` `ApprovalOrchestratorStarter`, `INV-006/03` P08), or passing raw SSNs/tokens as workflow input parameters.
- **Why It Is a Bad Practice**: Violates **Security** and **Cost** -- anyone can trigger/spoof workflows, and raw PII persists unencrypted in append-only workflow history tables for months.
- **Replace With**: Authenticated/authorized starter endpoints, strict typed DTO validation, encrypted payload codecs (e.g., Temporal payload converter) or Claim Check references holding opaque IDs only.

### `AP-05` `[-]` Evaluating Untrusted Dynamic Expressions in `Elsa` Workflows

- **What It Looks Like**: Allowing end users or external payloads to inject arbitrary C#/JS/Liquid expressions into `Elsa` workflow definitions without sandboxing and authorization (`INV-006/03` P09).
- **Why It Is a Bad Practice**: Violates **Security** -- untrusted expression evaluation enables sandbox escapes, secret disclosure, and CPU DoS.
- **Replace With**: Restrict expression authoring to authenticated admins, enforce strict script timeouts/memory limits, and use strongly typed code-first `WorkflowBase` activities for core business logic.

## 5. Production Hardening & Review Checklist

- [ ] Every in-memory queue (`Channel<T>`, Dataflow, Rx bridge) is explicitly bounded with overflow telemetry (`BP-01`, `BP-02`, `AP-01`).
- [ ] Cross-boundary limits (`PipeOptions`, broker `PrefetchCount`, HTTP/2 windows) align end to end (`BP-04`).
- [ ] `BroadcastBlock` is never used where lossless delivery to every subscriber is required (`AP-02`).
- [ ] Replay orchestrators contain zero raw I/O, `DateTime.UtcNow`, `Random`, or `Guid.NewGuid()` calls (`BP-03`, `AP-03`).
- [ ] Workflow starter HTTP endpoints enforce authZ, typed request validation, and exclude raw PII/secrets from persisted history (`AP-04`).
- [ ] `Elsa` Studio/management APIs require strong auth and disallow untrusted expression evaluation (`CP-03`, `AP-05`).
- [ ] Graceful shutdown drains `Channel<T>` / `KillSwitches` before host termination (`INV-006/02` P06).
- [ ] When choosing `R3` over `Rx.NET`, use `TimeProvider`, `AwaitOperation`, `OnErrorResume`, `ObservableTracker` in tests, and `Synchronize()` for concurrent producers (`CP-04`).

## 6. Source Citations

- `INV-006/02`: INV-006/02: Reactive Stream Processing & Backpressure (`TPL Dataflow`, `System.Threading.Channels`, `Akka.Streams`, `Rx.NET`)
- `INV-006/03`: INV-006/03: Actor Model & Workflow Orchestration (`Akka.NET`, `Orleans`, `Temporal`, `Durable Task`/`ApprovalOrchestratorStarter`, `Elsa`, `Dapr Workflows`)
- `INV-004/04`: INV-004/04: Multi-Node Shared State & Scale-Out (`Orleans` co-hosting)
- `INV-013/02`: INV-013/02: Functional C# Skills & Frameworks Audit (`R3 1.3.1` vs. `Rx.NET`)
- `INV-013/04`: INV-013/04: Cross-Style Gap Analysis & Enrichment Blueprint
- [5-Pillar Stage 3 Methodology](../../methodology.md)
