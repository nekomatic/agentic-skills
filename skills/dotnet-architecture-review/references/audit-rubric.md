# Architecture, Reactive & Workflows Audit Rubric (`.NET 8--10`)

Distilled from cross-source engineering best practices and official documentation.

## Contents

- [1. GoF, SOLID, VSA vs. Clean & YAGNI](#1-gof-solid-vsa-vs-clean--yagni)
- [2. Reactive Backpressure, Actors & Workflows](#2-reactive-backpressure-actors--workflows)
- [3. Conditional Boundary Checks](#3-conditional-boundary-checks)
- [4. Pass 2 False-Positive Filter Checklist](#4-pass-2-false-positive-filter-checklist)

## 1. GoF, SOLID, VSA vs. Clean & YAGNI

| Rule ID | Severity | Defect Pattern | Pass 2 Verification | Recommended Fix |
| --- | --- | --- | --- | --- |
| Anti-Pattern | `CONCERNS` | Premature 5-project layering (`Core`/`Domain`/`Application`/`Contracts`/`Infrastructure`), single-implementation `IRepository<T>` pass-throughs, and `MediatR`+`AutoMapper` glue on trivial CRUD (*Grug* / *Boring Tech*), OR mixing contradictory VSA and Clean layer rules without `ArchUnitNET` | Confirm domain lacks rich invariants or multiple delivery hosts justifying concentric inversion | Start with single-project Vertical Slice (`MapGroup`, `TypedResults`, `DbContext`, `AddValidation`); extract layers only when justified and enforce via `ArchUnitNET` |
| Anti-Pattern | `CONCERNS` | `Scrutor.Scan`/`DispatchProxy` under Native AOT, `DateTime.UtcNow` / `new HttpClient` directly in domain services, or `record with` shallow-copying mutable `List<T>`/`Dictionary<K,V>` | Check `.csproj` AOT setting and nested property mutability | Explicit DI registration, `TimeProvider`, `IHttpClientFactory`, `ImmutableArray<T>`/`ImmutableDictionary<K,V>` |
| Anti-Pattern | `BLOCK` | Holding a `Stateless` `StateMachine<TState, TTrigger>` in a singleton or concurrent static field | Check DI lifetime (`AddSingleton` vs. scoped/per-request) | Instantiate per request from persisted state, or serialize via `Channel<T>` mailbox / DB lock |

## 2. Reactive Backpressure, Actors & Workflows

| Rule ID | Severity | Defect Pattern | Pass 2 Verification | Recommended Fix |
| --- | --- | --- | --- | --- |
| Anti-Pattern | `BLOCK` | `Channel.CreateUnbounded<T>`, TPL Dataflow blocks without `BoundedCapacity`, or uncapped `ConcurrentQueue<T>` behind async consumers | Confirm whether consumer rate can lag burst producer rate | `Channel.CreateBounded<T>` / `ExecutionDataflowBlockOptions { BoundedCapacity = N }` + drop/wait telemetry |
| Anti-Pattern | `BLOCK` | Using `BroadcastBlock<T>` expecting lossless delivery to all targets, or forgetting `PropagateCompletion = true` on linked Dataflow blocks | Trace `LinkTo` options and shutdown path | Fan-out via per-consumer bounded `Channel<T>` or `ActionBlock` with `PropagateCompletion = true` |
| Anti-Pattern | `BLOCK` | Calling `DateTime.UtcNow`, `Random`, `Guid.NewGuid`, static mutable fields, or HTTP/DB I/O inside `Temporal` `[Workflow]` or `Durable Task` orchestrators | Confirm method runs inside replayable orchestrator context (not an Activity) | Move I/O into Activities; use `Workflow.UtcNow` / `context.CurrentUtcDateTime` / `context.NewGuid` |
| Anti-Pattern | `BLOCK` | `AuthorizationLevel.Anonymous` + unvalidated `Query.Contains(...)` on workflow starters (`ApprovalOrchestratorStarter`), raw SSNs/tokens in workflow history, or untrusted dynamic C#/JS/Liquid expressions in `Elsa` | Check auth attributes, payload schemas, and expression engine config | Authenticated starter + typed DTOs + encrypted payload codec / Claim Check + admin-only sandboxed or code-first `WorkflowBase` |

### Minimal Bad -> Good Diff (Original `.NET 10` Deterministic Orchestrator)

```diff
- [WorkflowRun]
- public async Task RunAsync(OrderInput input)
- {
-     var id = Guid.NewGuid();
-     var now = DateTime.UtcNow;
-     await _httpClient.PostAsJsonAsync("/charge", input);
- }
+ [WorkflowRun]
+ public async Task RunAsync(OrderRef input) // opaque Claim Check ID only
+ {
+     var id = Workflow.NewGuid();
+     var now = Workflow.UtcNow;
+     await Workflow.ExecuteActivityAsync((BillingActs a) => a.ChargeAsync(input.OrderId, id, now), ActOpts);
+ }
```

## 3. Conditional Boundary Checks

- **`Orleans` / `Akka .NET`**: Flag `CONCERNS` if adopted for simple CRUD apps lacking cluster membership/HA or actor operational discipline.
- **`TPL Dataflow`**: Acceptable `[+]` for complex DAG fan-out/join with explicit `BoundedCapacity` + `MaxDegreeOfParallelism`; flag `INFO` if a simple `Channel<T>` suffices.
- **`Elsa` / `Dapr Workflows`**: Flag `BLOCK` if Studio/triggers lack authZ or accept untrusted expression input.

## 4. Pass 2 False-Positive Filter Checklist

- `[ ]` Confirm `record` does NOT already use `ImmutableArray<T>` / `IReadOnlyList<T>` backed by immutable copy before filing.
- `[ ]` Confirm class with `DateTime.UtcNow` is NOT inside an Activity boundary wrapper before filing.
- `[ ]` Confirm Clean Architecture repo does NOT have multiple delivery hosts (API + Worker + gRPC) or rich domain invariants before calling it premature.
