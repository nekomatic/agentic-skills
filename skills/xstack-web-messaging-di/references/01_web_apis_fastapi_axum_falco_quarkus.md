# 01. Web APIs: `FastAPI`, `Axum`, `Falco` & `Quarkus`

## Contents

- [1. Python `FastAPI` (`Depends` + `lifespan`)](#1-python-fastapi-depends--lifespan)
- [2. Rust `Axum` (Compile-Time State + `Tower`)](#2-rust-axum-compile-time-state--tower)
- [3. F# `Falco` (`.NET <= 10`) & Java `Quarkus`](#3-f-falco-net--10--java-quarkus)
- [4. Anti-Patterns & Checklist](#4-anti-patterns--checklist)

## 1. Python `FastAPI` (`Depends` + `lifespan`)

- Centralize shared DB/HTTP pool startup and `SIGTERM` shutdown inside one
  `@asynccontextmanager async def lifespan(app)` instead of fragmented legacy
  hooks or lazy module globals.
- Wrap per-request sessions/clients in `Depends(...)` generators with a
  **single `yield`** inside `try...finally` so teardown executes reliably on
  both success and exceptions.
- Validate ingress DTOs strictly (for example Pydantic v2 `extra="forbid"`).

## 2. Rust `Axum` (Compile-Time State + `Tower`)

- Encode shared immutable pools/clients via `Router<AppState>` and
  `.with_state(state)`: missing dependencies become **compile-time errors**
  rather than runtime 500s.
- Compose cross-cutting concerns (request timeouts, concurrency limits,
  tracing, body size caps) via `Tower` `.layer(...)` middleware.

## 3. F# `Falco` (`.NET <= 10`) & Java `Quarkus`

- **`Falco` (`net8.0`--`net10.0`)**: immutable `HttpEndpoint` records with
  explicit `withStatusCode`/`ofJson`/`ofPlainText`/`ofEmpty` helpers directly on
  ASP.NET Core. Choose `Falco` for minimal endpoints; choose `Giraffe` for
  Kleisli `>=>` pipelines.
- **`Quarkus`**: hook build-time CDI `StartupEvent`/`ShutdownEvent` observers
  and enforce `BlockingOperationControl` to catch accidental blocking I/O on
  Vert.x event-loop threads. Use `Quarkus.run`/`waitForExit` when explicit
  daemon/CLI lifecycle control is needed.

## 4. Anti-Patterns & Checklist

- `[-]` Blocking sync I/O (`requests.get`, JDBC, `time.sleep`) on async event
  loops (`spawn_blocking` / async drivers instead).
- `[-]` Creating per-request HTTP clients or DB pools inside route handlers.
- `[+]` `FastAPI` single-`yield` `Depends` + `lifespan`; `Axum` `with_state` +
  `Tower` layers; `Falco` `net8.0`--`net10.0`; `Quarkus` blocking checks.
