# 04. Axum Routers, Compile-Checked State & Tower Layers

## Contents

- [1. DI-Free Composition Root with `with_state`](#1-di-free-composition-root-with-withstate)
- [2. Typed Error Mapping via `IntoResponse`](#2-typed-error-mapping-via-intoresponse)
- [3. `Tower` Middleware Layers & Limits](#3-tower-middleware-layers--limits)
- [4. Graceful Shutdown on `SIGTERM` / Ctrl-C](#4-graceful-shutdown-on-sigterm--ctrl-c)
- [5. Anti-Patterns](#5-anti-patterns)
- [6. Checklist](#6-checklist)

## 1. DI-Free Composition Root with `with_state`

Encode all handler dependencies directly in Axum's `Router<AppState>` and
finalize the router with `.with_state(state)`. Missing dependencies become
**compile-time errors** rather than runtime DI container failures.

```rust
use std::sync::Arc;

pub trait Clock: Send + Sync {
    fn now_unix_ms(&self) -> i64;
}

#[derive(Clone)]
pub struct AppState {
    pub clock: Arc<dyn Clock>,
}
```

- Keep `AppState` cheaply cloneable (`Arc` handles, pooled clients, immutable
  config).
- Swap production dependencies for deterministic fakes in tests by constructing
  `AppState` with test implementations -- zero reflection or service locators.
- Use `FromRef<AppState>` when sub-routers need only a narrow slice of state,
  reducing coupling across route modules.

## 2. Typed Error Mapping via `IntoResponse`

Return `Result<Json<Response>, ApiError>` from handlers where `ApiError` is a
typed `thiserror::Error` enum implementing `axum::response::IntoResponse`.

- Map domain errors explicitly to HTTP status codes (`NotFound` -> `404`,
  `Conflict` -> `409`, `RateLimited` -> `429`, `InvalidInput` -> `400`).
- Never leak internal SQL errors, stack traces, or filesystem paths in client
  JSON payloads; log structured diagnostics server-side and return a safe error
  code plus correlation ID.
- Avoid `.unwrap()` inside handlers or custom extractors.

## 3. `Tower` Middleware Layers & Limits

Compose cross-cutting concerns uniformly via `tower::ServiceBuilder` layers:

- **Request timeout**: bound handler latency so slow peers cannot tie up
  sockets indefinitely.
- **Concurrency limit**: cap simultaneous in-flight requests to enforce
  backpressure before hitting database pool exhaustion.
- **Request body limit**: set explicit `DefaultBodyLimit` / `RequestBodyLimitLayer`
  caps to prevent memory exhaustion on oversized uploads.
- **Structured tracing**: attach `TraceLayer` generating/propagating request IDs
  and recording status code plus latency.
- **Layer ordering**: remember `ServiceBuilder::new().layer(outer).layer(inner)`
  wraps top-to-bottom on ingress (outer runs first).

## 4. Graceful Shutdown on `SIGTERM` / Ctrl-C

Hook `axum::serve(listener, app).with_graceful_shutdown(shutdown_signal())` onto
`SIGTERM` (Unix) and Ctrl-C so in-flight HTTP responses drain cleanly before the
process exits, stopping new accepts immediately while allowing active requests
to finish within the orchestrator grace period.

## 5. Anti-Patterns

- `[-]` Untyped runtime service locators or global mutable `OnceLock` singletons
  for swappable dependencies.
- `[-]` Missing body-size limits, concurrency caps, or request timeouts on
  public HTTP endpoints.
- `[-]` Returning raw internal error strings to HTTP clients.
- `[-]` Exiting abruptly on `SIGTERM` without draining in-flight connections.

## 6. Checklist

- `[+]` Dependencies injected through `Router::with_state(AppState)` using
  cheaply cloneable `Arc` traits.
- `[+]` Handlers return typed `Result<_, ApiError>` mapped via `IntoResponse`.
- `[+]` `Tower` layers enforce timeout, concurrency cap, body-size limit, and
  tracing.
- `[+]` Server wires `with_graceful_shutdown` for `SIGTERM` and Ctrl-C.
