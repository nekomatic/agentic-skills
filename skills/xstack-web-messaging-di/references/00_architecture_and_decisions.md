# 00. Architecture Intake & Decision Matrix

## Contents

- [1. Socratic Intake Questions](#1-socratic-intake-questions)
- [2. Cross-Stack Decision Matrix](#2-cross-stack-decision-matrix)
- [3. Anti-Patterns to Reject Explicitly in ADR](#3-anti-patterns-to-reject-explicitly-in-adr)

## 1. Socratic Intake Questions

Do **not** scaffold routers, consumers, workers, or DI modules until these
questions are answered in `assets/adr-template.md`:

1. **Web API Framework & Event-Loop Safety**: `FastAPI`, `Axum`, `Falco`
   (`net10.0`), or `Quarkus`? Where could blocking sync I/O stall event loops?
2. **Broker / Task-Queue Topology & Backpressure**: `NATS JetStream` pull
   consumers, `Celery` queues, or partitioned `Kafka`/`RabbitMQ`/`SQS`?
3. **Retention, Dedup, Outbox/DLQ & `SIGTERM` Drain**: Bounds (`max_bytes`,
   `max_messages`, `max_age`, `duplicate_window`), ingress validation, drain?
4. **Celery Serialization Security**: JSON-only `accept_content` (`pickle`
   banned), `acks_late = True`, and explicit soft/hard time limits?
5. **DI Strategy**: Compile-time (`Dagger`, `Quarkus ArC`, `boost-ext/di`,
   `Pure.DI`), validated runtime (`MS.DI`, `Autofac`, `Koin`, `Dishka`), or
   DI-free manual composition root (Rust/F#)? Is `Scrutor` kept off AOT?
6. **Scope Hierarchy, Thin Adapters & Async LIFO Teardown**: Monotonic/tagged
   scopes, thin edge adapters, DCL singletons, async LIFO teardown?

## 2. Cross-Stack Decision Matrix

| Option | Apply When | Do NOT Apply When | Key Risk | Trade-Off |
| --- | --- | --- | --- | --- |
| **`FastAPI` (`Depends` + `lifespan`)** | Python async HTTP/ML APIs w/ OpenAPI + Pydantic | CPU-bound/blocking handlers on event loop | Sync I/O stalls all concurrent requests | Single-`yield` cleanup + `lifespan` |
| **`Axum` (`Router<S>` + `Tower`)** | Rust services needing compile-time state & low tail latency | Quick script prototypes | Missing `Tower` timeouts/limits | Zero-cost safety; `Arc<dyn Trait>` |
| **`Falco` (`net10.0`)** | Minimal functional F# APIs on ASP.NET Core | Heavy MVC/controller teams | Mutable globals in handlers | Explicit `Response` helpers |
| **`Quarkus` (`ArC` + events)** | JVM cloud/serverless fast-boot APIs | Reflection-heavy legacy CDI | Event-loop blocking calls | `BlockingOperationControl` |
| **`NATS JetStream` / `nats.rs`** | High-throughput pub/sub or durable pull work queues | Unbounded streams | Disk exhaustion without bounds | Pull backpressure + `double_ack` |
| **`Celery` (JSON-only)** | Python distributed background jobs | Untrusted queues with `pickle` | Hung slots without timeouts | Lock JSON + `acks_late` + caps |
| **Compile-Time DI (`Dagger`/`ArC`/`Pure.DI`/`boost-ext/di`)** | Zero-reflection AOT/trim & build-time checks | Tiny scripts | Longer C++ template errors | Catches cycles at compile time |
| **Validated Runtime DI (`MS.DI`/`Autofac`/`Koin`/`Dishka`)** | Scoped HTTP/worker hosts & decorators | Hot Native AOT scanning | Captive deps / unclosed scopes | Enforce `ValidateOnBuild` + LIFO |
| **DI-Free Manual Root (Rust / F#)** | Rust (`Arc<dyn Trait>`) & F# partial app | Huge plugin-loaded graphs | Wide parameter structs | Zero reflection, compile-time safe |

## 3. Anti-Patterns to Reject Explicitly in ADR

- `[-]` Enabling `pickle` in `Celery` `accept_content` (RCE vector).
- `[-]` Unbounded `JetStream` streams or missing `Celery` soft/hard time limits.
- `[-]` Blocking synchronous I/O on `FastAPI`/`Quarkus`/`Axum` event loops.
- `[-]` Captive dependencies (`Scoped`/`Transient` inside `Singleton`).
- `[-]` Service-locator misuse inside domain logic.
- `[-]` Unclosed scopes or sync `Dispose` on `IAsyncDisposable`-only resources.
