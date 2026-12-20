# Cross-Stack Web API Gaps & Messaging Systems

- **Domain**: `databases-web-messaging-and-di` (Subject I, Stage 3, Doc 3/4)
- **Stage 4 Skills**: **Deferred** (knowledge + examples only)
- **Target Scope**: Cross-stack Web API gaps (`FastAPI`, `Axum`, `Falco` on `.NET <= 10`, `Quarkus`) and messaging/task-queue patterns (`NATS JetStream` / `async-nats`, `Celery`, `Kafka`/`RabbitMQ`/`SQS`/`Service Bus` parity)
- **Side**: Server / Async Worker / Broker Client / Shared
- **Justification Rubric**: [`../methodology.md`](../../methodology.md)
- **Primary Evidence**: `INV-028/01` (`P01`--`P16`; `fastapi/fastapi @ 48f3584`, `tokio-rs/axum @ b04b298`, `nats-io/nats.rs @ cb32876`, `FalcoFramework/Falco @ 1908545`, `celery/celery @ 0e500e0`, `quarkusio/quarkus @ 782f458`)
- **Cross-Subject Links**:
  - Subject G: [`solution-backend-arch-eip-cap-and-distributed-tx.md`](../../architecture/solution-and-backend/solution-backend-arch-eip-cap-and-distributed-tx.md) (`INV-024/01` EIP, Outbox, Inbox, Saga, DLQ)
  - Subject C: [`python-engineering.md`](../../python/core/python-engineering.md), [`c-cpp-and-rust-native.md`](../../c-cpp/core/c-cpp-native.md), [`fsharp-dotnet.md`](../../fsharp/core/fsharp-dotnet.md), [`java-and-kotlin-jvm.md`](../../jvm/idioms/java-and-kotlin.md)

## 1. Context & When to Apply

Existing repository coverage addresses C# ASP.NET Core (`INV-001`--`INV-015`), Spring Boot, and Ktor (`INV-020/02`). This guide closes the remaining cross-stack Web API gaps (**Python `FastAPI`**, **Rust `Axum`**, **F# `Falco`**, **Java `Quarkus`**) and consolidates broker/task-queue reliability patterns across **NATS JetStream**, **Celery**, **Kafka**, and **RabbitMQ/SQS/Service Bus**.

### Version & Licensing Hygiene

- **Licenses**: `fastapi/fastapi` (**MIT**), `tokio-rs/axum` (**MIT**), `nats-io/nats.rs` (**Apache-2.0**), `FalcoFramework/Falco` (**Apache-2.0**), `celery/celery` (**BSD-3-Clause**), `quarkusio/quarkus` (**Apache-2.0**).
- **`.NET <= 10` Cap**: `Falco` targets `net10.0`; all `.NET` snippets stay within `.NET 8/9/10`.

## 2. Decision & Justification Matrix ([+] vs. [ ] vs. [-])

| ID | Status | Title | Evidence | 5-Pillar Rationale Summary |
|---|---|---|---|---|
| `BP-01` | `[+]` | FastAPI `Depends` + Single-`yield` Resource Cleanup | `P01` | Deterministic per-request setup/teardown for DB sessions and clients before/after response handling. |
| `BP-02` | `[+]` | FastAPI `lifespan` Async Context Manager | `P02`, `P16` | Centralizes startup pool initialization and graceful shutdown cleanup in one typed handler. |
| `BP-03` | `[+]` | Axum Compile-Time `Router<S>`/`with_state` & `Tower` Layers | `P03` | Converts missing state dependencies into compile errors and composes timeouts/limits cleanly. |
| `BP-04` | `[+]` | Falco Composable `HttpEndpoint` & Typed `Response` Helpers | `P04` | Zero-ceremony functional F# endpoints directly on ASP.NET Core `net10.0` with explicit status/body helpers. |
| `BP-05` | `[+]` | Quarkus `StartupEvent`/`ShutdownEvent` & `BlockingOperationControl` | `P05` | Standardizes CDI lifecycle hooks and flags accidental blocking I/O on event-loop threads early. |
| `BP-06` | `[+]` | JetStream Pull-Consumer Backpressure & Explicit `ack()`/`double_ack()`/`Nak` | `P07`, `P08` | Workers fetch strictly at capacity; critical transitions confirm server persistence via `double_ack()`. |
| `BP-07` | `[+]` | Bounded JetStream Retention & `duplicate_window` | `P09` | Prevents unbounded disk exhaustion and deduplicates producer retries server-side. |
| `BP-08` | `[+]` | Celery JSON-Only Defaults, `acks_late` & Soft/Hard Time Limits | `P10`, `P11` | Eliminates `pickle` RCE, re-queues crashed worker tasks, and bounds hung executions. |
| `BP-09` | `[+]` | Outbox/Inbox/DLQ, Typed Validation & Graceful `SIGTERM` Drain | `P12`, `P15`, `P16` | Preserves end-to-end delivery invariants, rejects bad payloads at ingress, and drains in-flight acks cleanly. |
| `CP-01` | `[ ]` | Quarkus `Quarkus.run()` / `waitForExit()` Daemon Mode | `P06` | Choose between short-lived CLI tasks and long-running daemon mode per container/serverless lifecycle. |
| `CP-02` | `[ ]` | `Falco` vs. `Giraffe` & Broker Selection Trade-Offs | `P04`, `INV-028/01` Sec 2-3 | Pick `Falco` for minimal ASP.NET Core endpoints, `Giraffe` for Kleisli pipelines; match broker to pull/partition needs. |
| `AP-01` | `[-]` | Enabling `pickle` in Celery `accept_content` | `P13` | Enables arbitrary code execution (RCE) whenever any broker credential or queue is compromised. |
| `AP-02` | `[-]` | Unbounded JetStream Streams & Missing Celery Time Limits | `P13`, `P14` | Exhausts broker disk or permanently starves worker slots with hung tasks. |
| `AP-03` | `[-]` | Blocking Synchronous I/O on Async Event Loops | `P14` | Stalls Quarkus/FastAPI/Axum worker threads, spiking tail latency across unrelated requests. |

## 3. Recommended Best Practices ([+]) & Conditional Patterns ([ ])

### `BP-01` `[+]`: FastAPI `Depends` + Single-`yield` Resource Cleanup

- **Why Best Practice**: Using `Depends(...)` with a single `yield` (`fastapi/fastapi @ 48f3584`) guarantees deterministic setup before the route executes and reliable teardown (closing DB sessions, releasing connections) after response completion, even when exceptions occur.
- **Why Not Alternatives**: Manual `try`/`finally` repeated across every endpoint drifts and leaks resources on early returns.

### `BP-02` `[+]`: FastAPI `lifespan` Async Context Manager

- **Why Best Practice**: Centralizing pool creation, client warm-up, and shutdown cleanup inside a single `@asynccontextmanager async def lifespan(app)` replaces fragmented startup/shutdown callbacks with typed, ordered teardown.
- **Why Not Alternatives**: Lazy module-global initialization races under concurrency and skips graceful connection closing on `SIGTERM`.

```python
from collections.abc import AsyncIterator
from contextlib import asynccontextmanager
from fastapi import Depends, FastAPI


async def get_unit_of_work() -> AsyncIterator[object]:
    uow = object()  # Acquire per-request session
    try:
        yield uow
    finally:
        pass  # Close/rollback per-request session


@asynccontextmanager
async def lifespan(app: FastAPI) -> AsyncIterator[None]:
    # Initialize shared HTTP/DB pools here
    yield
    # Drain and close shared pools on SIGTERM


app = FastAPI(lifespan=lifespan)


@app.get("/health")
async def health(uow: object = Depends(get_unit_of_work)) -> dict[str, str]:
    return {"status": "ok"}
```

### `BP-03` `[+]`: Axum Compile-Time `Router<S>`/`with_state` & `Tower` Layers

- **Why Best Practice**: Axum (`tokio-rs/axum @ b04b298`) encodes required shared state directly in `Router<S>` and transitions to `Router<()>` via `.with_state(state)`. Missing dependencies become **compile-time errors** instead of runtime DI exceptions. Composing `Tower` layers (`layer<L>`) applies timeouts, concurrency limits, and tracing uniformly with zero reflection overhead.
- **Why Not Alternatives**: Dynamic service-locator lookups fail only when a route is first invoked in production.

### `BP-04` `[+]`: Falco Composable `HttpEndpoint` & Typed `Response` Helpers (`.NET <= 10`)

- **Why Best Practice**: `Falco` (`FalcoFramework/Falco @ 1908545`, `net10.0`) provides immutable `HttpEndpoint` records and explicit response helpers (`withStatusCode`, `ofJson`, `ofPlainText`, `ofEmpty`) directly over ASP.NET Core endpoints, preserving full DI and middleware compatibility with minimal abstraction overhead.
- **Why Not Alternatives**: Ad-hoc imperative response writes mix serialization, status codes, and header mutations inconsistently.

### `BP-05` `[+]`: Quarkus `StartupEvent`/`ShutdownEvent` & `BlockingOperationControl`

- **Why Best Practice**: Quarkus (`quarkusio/quarkus @ 782f458`) pairs zero-reflection build-time CDI lifecycle hooks (`StartupEvent`/`ShutdownEvent`) with `BlockingOperationControl` / `BlockingOperationNotAllowedException` to catch accidental blocking I/O on non-blocking event-loop threads during development and CI.
- **Why Not Alternatives**: Unchecked blocking JDBC or HTTP calls on Vert.x/reactive event loops silently degrade cluster throughput.

### `BP-06` `[+]`: JetStream Pull-Consumer Backpressure & Explicit `ack()`/`double_ack()`/`AckKind::Nak`

- **Why Best Practice**: Using `async-nats` (`nats-io/nats.rs @ cb32876`) pull consumers (`Stream`/`StreamBuilder`) ensures workers request batches strictly at their processing capacity (natural backpressure). Use `double_ack()` when downstream state transitions require server-confirmed persistence, and explicit `AckKind::Nak` for fast redelivery on transient failures.
- **Why Not Alternatives**: Unbounded push subscriptions overwhelm slow consumers and force dropped messages or OOM crashes.

### `BP-07` `[+]`: Bounded JetStream Retention & `duplicate_window`

- **Why Best Practice**: Configuring `max_bytes`, `max_messages`, `max_messages_per_subject`, `max_age`, and `duplicate_window` on every JetStream stream prevents runaway producers from exhausting cluster storage and deduplicates producer retries server-side.
- **Why Not Alternatives**: Leaving retention unbounded converts a downstream outage or retry storm into a full broker disk outage.

### `BP-08` `[+]`: Celery JSON-Only Defaults, `acks_late` & Soft/Hard Time Limits

- **Why Best Practice**: Keeping `accept_content = ('json',)` and `task_serializer = 'json'` (`celery/celery @ 0e500e0`, `DEFAULT_ACCEPT_CONTENT`) prevents arbitrary code execution from compromised brokers (matching Subject C `S301`). Pair `acks_late = True` (re-queueing tasks on worker crash -- **requires idempotent task handlers!**) with bounded `max_retries` (default `3`), `task_soft_time_limit` (graceful cleanup), and `task_time_limit` (hard kill).
- **Why Not Alternatives**: Early ack drops in-flight jobs on OOM/SIGKILL; missing time limits let hung tasks wedge worker pools indefinitely.

```python
# Original illustrative Celery hardening configuration (no pickle, bounded retries/timeouts)
CELERY_CONFIG = {
    "accept_content": ["json"],
    "task_serializer": "json",
    "result_serializer": "json",
    "task_acks_late": True,
    "task_reject_on_worker_lost": True,
    "task_soft_time_limit": 50,
    "task_time_limit": 60,
}
```

### `BP-09` `[+]`: Outbox/Inbox/DLQ, Typed Validation & Graceful `SIGTERM` Drain

- **Why Best Practice**: Align broker consumers with Subject G [`solution-backend-arch-eip-cap-and-distributed-tx.md`](../../architecture/solution-and-backend/solution-backend-arch-eip-cap-and-distributed-tx.md): transactional Outbox on publish, persistent Inbox/idempotency keys on consume, and poison-message DLQ routing after bounded retries. Validate every HTTP/event boundary strictly (`extra="forbid"` in Subject C [`python-engineering.md`](../../python/core/python-engineering.md), `serde` in Rust, `System.Text.Json` in `.NET`). On `SIGTERM`, stop accepting new work, drain in-flight acks/responses within a bounded grace window, and cancel remaining tasks cleanly.
- **Why Not Alternatives**: Skipping idempotency causes duplicate side effects on every `acks_late` or `double_ack` retry; abrupt exits corrupt in-flight state.

### `CP-01` `[ ]`: Quarkus `Quarkus.run()` / `waitForExit()` Daemon Mode

- **Apply Only When**: Packaging Quarkus services that need explicit command-line lifecycle control (batch job exit codes vs long-running daemon mode).
- **Do NOT Apply When**: Standard containerized HTTP/reactive services managed directly by container orchestrators without custom CLI entrypoints.
- **Why Conditional**: Gives explicit control over startup/exit hooks at the cost of extra entrypoint boilerplate.

### `CP-02` `[ ]`: `Falco` vs. `Giraffe` & Cross-Stack Broker Selection

- **Apply Only When**:
  - Pick **`Falco`** for lean, zero-ceremony F# endpoints over ASP.NET Core; pick **`Giraffe`** when Kleisli `>=>` handler composition is desired (Subject C [`fsharp-dotnet.md`](../../fsharp/core/fsharp-dotnet.md)).
  - Pick **NATS JetStream** for lightweight pull/ack streaming with low ops overhead, **Celery** for Python background job routing, **Kafka** for high-throughput partitioned log replay, or **RabbitMQ/SQS/Service Bus** for queue/DLQ workflows.
- **Do NOT Apply When**: Adopting a second broker solely out of preference without an operational or throughput requirement.
- **Why Conditional**: Every additional runtime or broker carries monitoring, security, and failure-mode cost.

## 4. Non-Best-Practices & Anti-Patterns ([-])

### `AP-01` `[-]`: Enabling `pickle` in Celery `accept_content`

- **What It Looks Like**: Adding `'pickle'` to `accept_content` or setting `task_serializer = 'pickle'` to pass arbitrary Python objects over the broker.
- **Why It Is a Bad Practice**: `INV-028/01` (`P13`) and Subject C (`S301`) warn that deserializing untrusted `pickle` payloads executes arbitrary code if broker credentials leak or a queue is poisoned.
- **Replace With**: JSON-only `DEFAULT_ACCEPT_CONTENT` and explicit schema validation (`BP-08`, `BP-09`).

### `AP-02` `[-]`: Unbounded JetStream Streams & Missing Celery Time Limits

- **What It Looks Like**: Provisioning JetStream streams without `max_bytes`/`max_age` or Celery tasks without `task_soft_time_limit`/`task_time_limit` and `max_retries`.
- **Why It Is a Bad Practice**: `INV-028/01` (`P13`, `P14`) shows unbounded streams risk cluster disk outages and hung tasks exhaust worker pools permanently.
- **Replace With**: Explicit stream retention + `duplicate_window` (`BP-07`) and soft/hard timeouts + retry caps (`BP-08`).

### `AP-03` `[-]`: Blocking Synchronous I/O on Async Event Loops

- **What It Looks Like**: Calling synchronous DB drivers, `time.sleep()`, or blocking HTTP clients directly inside Quarkus reactive routes, FastAPI `async def`, or Axum handlers.
- **Why It Is a Bad Practice**: `INV-028/01` (`P14`) and Quarkus's `BlockingOperationNotAllowedException` demonstrate that blocking event-loop threads stalls unrelated concurrent requests and balloons tail latency.
- **Replace With**: Async native drivers, bounded thread offloading (`spawn_blocking` in Subject C [`c-cpp-and-rust-native.md`](../../c-cpp/core/c-cpp-native.md)), and Quarkus `BlockingOperationControl` (`BP-05`).

## 5. Production Hardening & Review Checklist

- [ ] FastAPI services use single-`yield` `Depends` cleanup and a typed `lifespan` manager (`BP-01`, `BP-02`).
- [ ] Axum routers wire all dependencies via compile-checked `with_state` and compose `Tower` timeout/limit layers (`BP-03`).
- [ ] F# `Falco` endpoints target `net8.0`/`net9.0`/`net10.0` only with explicit status/response helpers (`BP-04`).
- [ ] Quarkus services enable `BlockingOperationControl` checks and hook `StartupEvent`/`ShutdownEvent` (`BP-05`).
- [ ] NATS JetStream consumers use pull-based backpressure, explicit `ack()`/`double_ack()`/`Nak`, bounded retention, and `duplicate_window` (`BP-06`, `BP-07`).
- [ ] Celery workers enforce JSON-only `accept_content`, `acks_late` with idempotent handlers, `max_retries`, and soft/hard time limits (`BP-08`).
- [ ] All message flows pair Outbox/Inbox/DLQ discipline with strict boundary validation and graceful `SIGTERM` drain (`BP-09`).
- [ ] Zero `pickle` serializers, unbounded streams, or blocking sync calls on async event loops exist (`AP-01`--`AP-03`).

## 6. Source Citations

- [`../methodology.md`](../../methodology.md) -- Stage 3 justification rubric and formatting contract.
- `INV-028/01` (`01-web-apis-and-messaging.md`) -- Primary static analysis (`P01`--`P16`) and Web API/Messaging matrices.
- [`../solution-and-backend-architecture/solution-backend-arch-eip-cap-and-distributed-tx.md`](../../architecture/solution-and-backend/solution-backend-arch-eip-cap-and-distributed-tx.md) -- Subject G EIP, Outbox, Inbox, Saga, and DLQ contracts.
- [`../multi-language-engineering/python-engineering.md`](../../python/core/python-engineering.md) -- Subject C strict Pydantic/Ruff/asyncio baseline.
- [`../multi-language-engineering/c-cpp-and-rust-native.md`](../../c-cpp/core/c-cpp-native.md) -- Subject C Tokio `spawn_blocking`, bounded `mpsc`, and graceful drain.
- [`../multi-language-engineering/fsharp-dotnet.md`](../../fsharp/core/fsharp-dotnet.md) -- Subject C F# `.NET <= 10` and `Giraffe` comparison.
- [`../multi-language-engineering/java-and-kotlin-jvm.md`](../../jvm/idioms/java-and-kotlin.md) -- Subject C JVM Spring Boot / Ktor baseline.
