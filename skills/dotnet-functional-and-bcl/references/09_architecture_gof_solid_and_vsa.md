# Architecture Design: GoF, SOLID, VSA vs. Clean & Reactive Overview

## Contents

- [1. GoF Patterns Mapped to Modern C# 12--14](#1-gof-patterns-mapped-to-modern-c-12--14)
- [2. SOLID, Lean ISP & YAGNI / Boring Tech](#2-solid-lean-isp--yagni--boring-tech)
- [3. Vertical Slice vs. Clean / Hexagonal + `ArchUnitNET`](#3-vertical-slice-vs-clean--hexagonal--archunitnet)
- [4. Conceptual Overview: Channels, Dataflow, Actors & Workflows](#4-conceptual-overview-channels-dataflow-actors--workflows)
- [5. Anti-Patterns & Checklist](#5-anti-patterns--checklist)

## 1. GoF Patterns Mapped to Modern C# 12--14

| Classic GoF | Modern `.NET 8--10` Equivalent | Benefit |
| --- | --- | --- |
| Strategy / Factory | Keyed DI (`AddKeyedSingleton` + `[FromKeyedServices]`) | O(1), Native AOT-safe, explicit allowlist |
| Decorator | `DelegatingHandler` chain or explicit `Scrutor.Decorate<T, TDec>` | Composable without `DispatchProxy` reflection |
| Visitor | Closed `record` hierarchy or `Dunet` `[Union]` + exhaustive `switch` | Compile-time missing-case errors |
| Flyweight | `ObjectPool<T>` implementing `IResettable` | Reuses buffers; reset state in `TryReset` to stop cross-tenant leaks |
| Facade | Typed HTTP/gRPC client wrapping `IHttpClientFactory` | Centralizes headers, retries, timeouts |
| State | Per-request `Stateless` FSM (5+ states) or `switch` (< 5 states) | Explicit transitions and guard clauses |
| Template Method | Higher-order `Func<...>` / strategy delegates / pipeline behaviors | Avoids brittle inheritance trees |

## 2. SOLID, Lean ISP & YAGNI / Boring Tech

- **Lean ISP**: Inject narrow ports (`IApplicationDbContext`, `TimeProvider`,
  `IClock`, single-purpose store interfaces) instead of god-service interfaces.
- **Anti-YAGNI guard**: Do **not** build 5-project layering
  (`Core`/`Domain`/`Application`/`Contracts`/`Infrastructure`) plus
  single-implementation `IRepository<T>` pass-throughs for simple CRUD apps.
- **Default to boring stdlib**: Start with Minimal APIs, `MapGroup`,
  `TypedResults`, `DbContext`, Keyed DI, and `TimeProvider`. Add abstraction
  layers only when concrete complexity (multiple hosts, shared rich invariants,
  independent release cadences) demands them.

## 3. Vertical Slice vs. Clean / Hexagonal + `ArchUnitNET`

| Dimension | Vertical Slice Architecture (VSA) | Clean / Hexagonal Architecture |
| --- | --- | --- |
| Layout | `Features/<Action>/{Endpoint,Request,Handler}.cs` | Concentric `Domain`, `Application`, `Infrastructure`, `Api` |
| Change locality | High (one folder per feature) | Lower (touches multiple projects) |
| Best fit | CRUD/BFF APIs, rapidly evolving product features | Complex multi-host domains (API + Worker + gRPC) with rich invariants |
| Guardrail | Keep shared helpers minimal and cohesive | Enforce dependency arrows automatically with `TngTech.ArchUnitNET` |

Pick **one** primary style per assembly/service. Mixing conflicting VSA and
Clean dependency rules without automated architecture tests leads to drift.

```text
// Low-ceremony Vertical Slice layout
src/Orders.Api/
  Features/CreateOrder/
    CreateOrderEndpoint.cs
    CreateOrderRequest.cs
    CreateOrderHandler.cs
  Infrastructure/
    OrdersDbContext.cs
```

## 4. Conceptual Overview: Channels, Dataflow, Actors & Workflows

When a design outgrows synchronous request/response, pick the lightest bounded
primitive that matches the failure and scale requirement *(refer to dedicated
concurrency/runtime documentation for deep tuning details)*:

- **Bounded `Channel<T>`**: Default in-process producer-consumer queue and
  single-writer mailbox. Always use `CreateBounded` with explicit `FullMode`
  and drop telemetry.
- **Bounded `TPL Dataflow`**: Complex in-process DAG fan-out/join requiring
  explicit `BoundedCapacity`, `MaxDegreeOfParallelism`, and
  `PropagateCompletion = true`. (Never assume `BroadcastBlock` delivers every
  item losslessly.)
- **`Stateless` FSM**: Per-request hierarchical state machine. Never share a
  single instance as a thread-unsafe singleton.
- **Actors (`Akka.NET` / `Orleans`)**: Distributed virtual/supervised stateful
  entities needing cluster routing, reminders, and HA silos. Overkill for CRUD.
- **Durable Workflows (`Temporal`, `Durable Task`, `Elsa`, `Dapr`)**: Multi-step
  crash-safe orchestrations. Keep orchestrators strictly deterministic (no I/O,
  wall clock, or `Guid.NewGuid()`); push side effects to Activities; keep PII
  out of history; authenticate starters; avoid untrusted dynamic expressions.

## 5. Anti-Patterns & Checklist

- [ ] Premature 5-project layering rejected for simple CRUD/BFF services.
- [ ] Chosen VSA or Clean boundary enforced via `ArchUnitNET` (when multi-layer).
- [ ] `record` types store immutable collections so `with` copies never alias mutable state.
- [ ] `ObjectPool<T>` types reset all per-request state in `TryReset()`.
- [ ] `Stateless` state machines are scoped per request or serialized via bounded mailbox.
- [ ] Async queues/DAGs set explicit bounds and drop telemetry.
