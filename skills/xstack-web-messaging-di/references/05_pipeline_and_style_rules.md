# 05. Gated Delivery Pipeline & RFC 2119 Style Rules

## Contents

- [1. 6-Phase Delivery Pipeline](#1-6-phase-delivery-pipeline)
- [2. HITL Stop-Gates & Retry Caps](#2-hitl-stop-gates--retry-caps)
- [3. Normative Style Rules (RFC 2119)](#3-normative-style-rules-rfc-2119)
- [4. Positive Replacement Table](#4-positive-replacement-table)

## 1. 6-Phase Delivery Pipeline

`1. Frame -> 2. Framework, Broker & DI Gate -> 3. API/Consumer/Composition Build -> 4. Serialization, Loop & Scope Audit -> 5. Hygiene + Shutdown/Delivery Tests -> 6. Ship`

- **Phase 1 (Frame)**: Select Web API framework, broker/queue model, and DI
  strategy (compile-time vs. validated runtime vs. DI-free manual).
- **Phase 2 (Gate)**: Clear **GATE-1**; define monotonic/tagged scopes, thin
  adapters, JetStream bounds, and Celery JSON-only + time limits.
- **Phase 3 (Build)**: Wire lifecycle hooks, pull consumers, Outbox/Inbox/DLQ,
  DCL singletons, and LIFO async teardown.
- **Phase 4 (Audit)**: Clear **GATE-2**; verify zero `pickle`, zero unbounded
  streams, zero blocking sync I/O on event loops, zero captive deps, and zero
  service locators in domain code.
- **Phase 5 (Verify)**: Run `ValidateOnBuild`/`ValidateScopes`, duplicate
  idempotency tests, DLQ routing tests, and `SIGTERM` drain tests.
- **Phase 6 (Ship)**: Clear **GATE-3**; align orchestrator grace periods with
  in-flight drain windows; deploy consumers before producers for schema edits.

## 2. HITL Stop-Gates & Retry Caps

| Gate | Trigger | Required Before Proceeding |
| --- | --- | --- |
| **GATE-1** | New broker, reflection DI on AOT, scope-hierarchy change | Backpressure, AOT, and thin-adapter sign-off |
| **GATE-2** | Serialization (`accept_content`), retention, DLQ, lifetimes | JSON-only proof, bounds, idempotency, zero captive deps |
| **GATE-3** | Deploying services or altering prod retention | Verified `SIGTERM` drain, DLQ alerts, release approval |

- **Fix-Cycle Cap**: Max **3** fix cycles in Phase 4 and max **3** in Phase 5.

## 3. Normative Style Rules (RFC 2119)

1. `FastAPI` **MUST** use single-`yield` `Depends` and one `lifespan` hook;
   `Axum` **SHOULD** encode state via `Router<S>`/`.with_state` + `Tower`.
2. `FastAPI`, `Axum`, and `Quarkus` handlers **MUST NOT** execute blocking
   synchronous I/O on event-loop threads.
3. `NATS JetStream` **SHOULD** use pull consumers, `ack`/`double_ack`/`Nak`,
   bounded retention, and `duplicate_window`.
4. `Celery` **MUST** enforce JSON-only `accept_content` (`pickle` banned),
   `task_acks_late = True`, bounded retries, and soft/hard time limits.
5. Brokers **MUST** pair with Outbox/Inbox/DLQ and graceful `SIGTERM` drain.
6. DI **SHOULD** prefer compile-time wiring or `ValidateOnBuild` +
   `ValidateScopes`, with LIFO async teardown.
7. Domain logic **MUST NOT** hold captive dependencies, call service locators,
   or import DI framework APIs directly.
8. Rust and F# services **SHOULD** prefer DI-free manual composition roots.

## 4. Positive Replacement Table

| Do (Hardened Pattern) | Never (Risky / Fragile Form) |
| --- | --- |
| `FastAPI` single-`yield` `Depends` + `lifespan` | Ad-hoc global pools / fragmented hooks |
| `Axum` `Router<S>` + `with_state` + `Tower` | Missing runtime state panics |
| `JetStream` pull consumer + `double_ack` | Unbounded push flood / early auto-ack |
| Bounded `max_bytes`/`max_age` + `duplicate_window` | Unbounded JetStream retention |
| `Celery` JSON-only + `acks_late` + time limits | `pickle` in `accept_content` / no timeout |
| `Dagger` / `ArC` / `Pure.DI` / `ValidateOnBuild` | Unvalidated runtime DI wiring |
| LIFO `await using` / `AsyncContainer.close` | Sync `Dispose` / unclosed scopes |
| Constructor injection + thin adapter module | Service locator inside domain services |
| Manual `Arc<dyn Trait>` / partial app in Rust/F# | Reflection container in Rust / pure F# |
