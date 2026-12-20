# ADR-NNN: Cross-Stack Web API, Messaging & DI Architecture

- **Status**: Proposed (awaiting user sign-off)
- **Target Stacks**: `.NET <= 10` | JVM | Python `3.11+` | Rust / C++
- **Scope**: Web APIs | Brokers & Task Queues | DI Strategy | Lifecycle & Teardown

## Context & Decision Drivers

- Service profile (sync HTTP / async API / stream consumer / batch worker): `<fill>`
- Delivery semantics & backpressure needs (at-least-once / pull / DLQ): `<fill>`
- AOT, trim, startup time, and reflection constraints: `<fill>`
- Team familiarity & testability requirements: `<fill>`

## Considered Options

1. `<Web API: FastAPI / Axum / Falco (net10.0) / Quarkus>`
2. `<Messaging: NATS JetStream (nats.rs) / Celery (JSON) / Kafka / RabbitMQ / SQS>`
3. `<DI: Compile-time (Dagger/ArC/Pure.DI/boost-ext/di) vs. Runtime (MS.DI/Autofac/Koin/Dishka) vs. DI-free>`

## Decision & Trade-Offs

- **Chosen Stack**: `<options>`
- **Why Not Alternatives**: `<1-2 concise sentences>`
- **Accepted Downsides**: `<trade-off>`

## Requirements (EARS + RFC 2119)

- **REQ-01 (Ubiquitous)**: Async Web API handlers MUST keep blocking synchronous I/O off event-loop threads and centralize startup/shutdown pools in typed lifecycle hooks (`lifespan`, `StartupEvent`/`ShutdownEvent`, `Tower` layers).
- **REQ-02 (Ubiquitous)**: Messaging consumers MUST use pull-based backpressure with explicit `ack`/`double_ack`/`Nak`, bounded retention + `duplicate_window`, Outbox/Inbox/DLQ invariants, and graceful `SIGTERM` drain.
- **REQ-03 (Where)**: WHERE `Celery` is deployed, `accept_content` MUST allow JSON only (`pickle` forbidden) with `acks_late = True` and bounded soft/hard time limits.
- **REQ-04 (Ubiquitous)**: Runtime DI containers MUST enable startup/scope validation (`ValidateOnBuild`/`ValidateScopes`), ban service-locator calls and captive dependencies inside domain services, keep framework glue in thin adapters, and tear down scopes asynchronously in **LIFO order**.
- **REQ-05 (Where)**: WHERE Rust or functional F# services are built, prefer DI-free manual composition roots (`Arc<dyn Trait>` / partial application) over reflection containers.

## Sign-Off Gate

- [ ] User confirmed Web API framework, event-loop guardrails, and broker/queue retention policy.
- [ ] User confirmed DI strategy, scope hierarchy, thin adapter boundary, and async LIFO teardown.
- [ ] Ready to hand off to implementation.
