---
name: xstack-web-messaging-di
description: >-
  Design, implement, and harden cross-stack Web APIs, messaging systems, task
  queues, and dependency-injection composition roots across Python 3.11+, Rust,
  F# (.NET 8-10), Java/Kotlin JVM, and C++14/20. USE FOR: FastAPI single-yield
  Depends and lifespan, Axum compile-time Router with_state and Tower layers,
  Falco HttpEndpoint on .NET 8-10, Quarkus StartupEvent and
  BlockingOperationControl, NATS JetStream pull consumers double_ack and
  duplicate_window, Celery JSON-only accept_content acks_late and time limits,
  Outbox Inbox DLQ EIP channels, SIGTERM graceful drain, Autofac LIFO Disposer,
  Scrutor AOT caveats, Dagger, Koin, Quarkus ArC, Dishka monotonic scopes,
  boost-ext/di, captive dependency bans, and DI-free manual composition roots.
  DO NOT USE FOR: relational ORMs, SQL migrations, or NoSQL databases,
  standalone read-only audits, static gate scripts, or post-.NET 10 previews.
license: MIT
compatibility: "Python 3.11+ (FastAPI, Celery, Dishka), Rust (Axum, async-nats), F#/.NET 8-10 (Falco, MS.DI, Autofac, Scrutor, Pure.DI), JVM (Quarkus, Dagger, Koin), C++14/20 (boost-ext/di)"
metadata:
  style: tech
  domain: xstack-web-messaging-di
  target-dotnet: net8.0-net10.0
---

# Cross-Stack Web APIs, Messaging Systems & Dependency Injection

This collective skill consolidates HTTP API lifecycle patterns, broker and
task-queue reliability, Enterprise Integration Pattern (EIP) channel discipline,
and dependency-injection composition-root rules across **Python `3.11+`**,
**Rust**, **F#/`.NET 8--10`**, **JVM**, and **C++14/20**.

## Version & Security Boundary

- **Strict `.NET <= 10` cap**: Target `net8.0`, `net9.0`, and `net10.0`
  exclusively (`Falco`, `MS.DI`, `Autofac`, `Pure.DI`). Reject post-`.NET 10`
  previews.
- **Ban `pickle` in `Celery`**: Lock `accept_content = ["json"]`,
  `task_serializer = "json"`, and `result_serializer = "json"`. Allowing
  `pickle` creates a broker-to-worker remote code execution (RCE) path.
- **Keep blocking I/O off async event loops**: Never call synchronous sleep,
  JDBC, or `requests.get` directly inside `FastAPI`, `Axum`, or `Quarkus` async
  handlers.
- **No captive dependencies or service locators**: Never inject `Scoped`/
  `Transient` sessions into `Singleton`s or call `GetService`/`scope.get`
  inside domain logic.

Read [00_architecture_and_decisions.md](references/00_architecture_and_decisions.md)
for the Socratic intake questions and cross-stack trade-off matrix before wiring
new services, brokers, or DI containers.

## How to Use This Skill

1. Confirm the target stack, AOT/reflection budget, broker delivery semantics,
   and graceful-shutdown deadline.
2. Open the **single most specific** reference file from the **Capability
   Index** below. Do not bulk-read every reference at once.
3. For minimal wiring shapes across Python, Rust, and C#, inspect
   [examples/README.md](examples/README.md).
4. Before signing off any HTTP router, consumer, worker, or container change,
   walk the **Pre-Flight Checklist** at the end of this file.

## Mental Model (6 Invariants You Must Hold)

1. **Deterministic resource lifecycles.** `FastAPI` uses one `lifespan`
   manager for pools and single-`yield` `Depends` for per-request teardown;
   `Axum` enforces shared state at compile time via `Router<S>`/`.with_state`.
2. **Pull backpressure + bounded retention.** `NATS JetStream` pull consumers
   fetch strictly at capacity, acknowledge explicitly (`ack`/`double_ack`/
   `Nak`), and bound every stream (`max_bytes`, `max_messages`, `max_age`,
   `duplicate_window`).
3. **At-least-once requires idempotency + hard time limits.** `Celery`
   `task_acks_late = True` and `task_reject_on_worker_lost = True` require
   idempotent handlers, capped `max_retries`, and soft/hard time limits.
4. **Compile-time DI or validated runtime DI.** Prefer `Dagger`, `Quarkus ArC`,
   `Pure.DI`, or `boost-ext/di` (or DI-free manual wiring in Rust/F#). On
   runtime `.NET` containers, always set `ValidateOnBuild = true` and
   `ValidateScopes = true`.
5. **LIFO async teardown over monotonic scopes.** Dependents must dispose
   *before* the connections they rely on (`await using`, `Autofac Disposer`
   stack, `Dishka` `AsyncContainer.close`).
6. **Thin framework adapters.** Keep `setup_dishka`, `FromDishka`, `Depends`,
   and web annotations at the outer edge so domain cores stay framework-free
   and trivial to test.

## Capability Index

- [00_architecture_and_decisions.md](references/00_architecture_and_decisions.md):
  Socratic intake (6 questions), trade-off matrix across Web APIs, brokers, and
  compile-time/runtime/manual DI, plus anti-patterns to reject in ADR.
- [01_web_apis_fastapi_axum_falco_quarkus.md](references/01_web_apis_fastapi_axum_falco_quarkus.md):
  `FastAPI` single-`yield` `Depends` + `lifespan`, `Axum` `Router<S>`/
  `with_state` + `Tower` layers, `Falco` `.NET <= 10` endpoints (vs. `Giraffe`),
  and `Quarkus` `StartupEvent`/`ShutdownEvent` + `BlockingOperationControl`.
- [02_nats_jetstream_and_backpressure.md](references/02_nats_jetstream_and_backpressure.md):
  Pull-consumer backpressure, `ack`/`double_ack`/`AckKind::Nak`, bounded stream
  retention (`max_bytes`, `max_messages`, `max_age`, `duplicate_window`), and
  cross-stack broker comparison table.
- [03_celery_hardening_eip_and_drain.md](references/03_celery_hardening_eip_and_drain.md):
  JSON-only `Celery` security (`pickle` banned), `acks_late`, soft/hard time
  limits, Outbox/Inbox/DLQ, EIP channel isolation (`Datatype`, `Invalid`,
  `Dead Letter`, `Adapter`, `Bridge`), strict ingress validation, and graceful
  `SIGTERM` drain.
- [04_di_containers_lifo_and_scopes.md](references/04_di_containers_lifo_and_scopes.md):
  4-stack DI matrix (`MS.DI`, `Autofac`, `Scrutor`, `Pure.DI`, `Dagger`,
  `Quarkus ArC`, `Koin`, `Dishka`, `boost-ext/di`), async LIFO disposal,
  monotonic/tagged scopes, double-checked singletons, captive deps,
  service-locator bans, `Scrutor` AOT caveat, and DI-free Rust/F# roots.
- [05_pipeline_and_style_rules.md](references/05_pipeline_and_style_rules.md):
  Gated 6-phase delivery pipeline, HITL stop-gates, retry caps, RFC 2119
  normative style rules, and positive replacement table.

## Bundled Templates & Worked Examples

- Architecture record template: [assets/adr-template.md](assets/adr-template.md).
- Worked skeletons: [examples/README.md](examples/README.md)
  - `examples/web_and_tasks/fastapi_celery_skeleton.py`: `lifespan` pool hook,
    single-`yield` `Depends`, and JSON-only hardened `Celery` config.
  - `examples/di_and_state/axum_manual_di.rs`: DI-free Rust `AppState` with
    `Arc<dyn Clock>` explicit constructor wiring.
  - `examples/di_and_state/dotnet_validated_di.cs`: `.NET 8--10`
    `ValidateOnBuild`/`ValidateScopes` builder and `await using` scope teardown.

## Common Task Workflows

1. **New HTTP service or worker**: Answer Questions 1--6 in `00`, sign off
   `assets/adr-template.md`, then wire the stack-specific lifecycle from `01`.
2. **Adding async messaging**: Apply `02` for JetStream pull consumers or `03`
   for hardened `Celery`, pairing producers/consumers with Outbox/Inbox/DLQ and
   `SIGTERM` drain aligned below orchestrator grace timeouts.
3. **Refactoring DI wiring**: Use `04` to eliminate captive deps and service
   locators, isolate thin framework adapters, and switch Rust/F# services to
   manual composition roots.

## Pre-Flight Checklist Before Declaring Work Done

- [ ] Target `.NET` TFMs stay strictly within `net8.0`, `net9.0`, `net10.0`.
- [ ] Zero blocking synchronous I/O on `FastAPI`/`Axum`/`Quarkus` event loops.
- [ ] `FastAPI` uses one `lifespan` and single-`yield` `Depends`; `Axum` uses
  `Router<S>`/`.with_state` + `Tower` timeout/body limits.
- [ ] `NATS JetStream` uses pull consumers, explicit `ack`/`double_ack`/`Nak`,
  `max_bytes`/`max_messages`/`max_age`, and `duplicate_window`.
- [ ] `Celery` locks `accept_content`/`task_serializer`/`result_serializer` to
  `json` only, sets `task_acks_late = True`, `max_retries`, and soft/hard time
  limits (with idempotent handlers).
- [ ] Outbox/Inbox/DLQ and strict ingress validation wired; `SIGTERM` drains
  in-flight HTTP responses and broker acks within orchestrator grace period.
- [ ] Runtime `.NET` DI enables `ValidateOnBuild = true` and
  `ValidateScopes = true`; `Scrutor` scanning excluded from Native AOT paths.
- [ ] Scopes tear down asynchronously in LIFO order (`await using`,
  `AsyncContainer.close`).
- [ ] Zero captive dependencies and zero service-locator calls in domain logic;
  framework glue isolated inside thin adapter modules.

## Conventions Used Across This Skill

- **EIP**: Enterprise Integration Patterns (`Datatype`, `Invalid Message`,
  `Dead Letter`, `Channel Adapter`, `Messaging Bridge`).
- **LIFO**: Last-In, First-Out teardown so dependents close before their
  underlying connections/pools.
- Examples are minimal non-runnable skeletons; adapt imports and types to your
  host project.
