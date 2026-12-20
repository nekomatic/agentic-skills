# 03. Tokio Bounded Channels, `JoinSet` & Blocking Offload

## Contents

- [1. Bounded `mpsc::channel(capacity)` Backpressure](#1-bounded-mpscchannelcapacity-backpressure)
- [2. `JoinSet<T>` Structured Task Ownership](#2-joinsett-structured-task-ownership)
- [3. `spawn_blocking` & Rayon Offload](#3-spawnblocking--rayon-offload)
- [4. End-to-End Bounded Worker Example](#4-end-to-end-bounded-worker-example)
- [5. Anti-Patterns](#5-anti-patterns)
- [6. Checklist](#6-checklist)

## 1. Bounded `mpsc::channel(capacity)` Backpressure

Always prefer **`tokio::sync::mpsc::channel(capacity)`** over
`mpsc::unbounded_channel`. A bounded queue forces producers to `.await` when
consumers fall behind, propagating backpressure upstream to HTTP sockets, pull
consumers, or callers instead of buffering silently until the process hits OOM.

- Choose `capacity` explicitly from memory budget and burst tolerance (for
  example `64`--`1024` frames, never an arbitrary magic constant without an upper
  bound).
- When upstream producers must shed load rather than wait, use `try_send` and
  map `TrySendError::Full` to an explicit `429` / `503` / metric increment.
- Use `oneshot::channel` for request-response handoffs, `watch::channel` for
  latest-value config/shutdown flags, and `broadcast::channel(cap)` only when
  bounded fan-out lag (`RecvError::Lagged`) is acceptable.

## 2. `JoinSet<T>` Structured Task Ownership

Track every dynamically spawned child task inside a **`tokio::task::JoinSet<T>`**
rather than calling detached `tokio::spawn`. Detached tasks survive parent
errors, lose return values/panics silently, and leak across shutdown.

- Drain completed tasks with `while let Some(res) = workers.join_next().await`
  so panics (`JoinError::is_panic`) and domain errors surface promptly.
- On shutdown or fatal error, call `workers.abort_all()` (or let `JoinSet`
  drop, which automatically aborts remaining tasks) and await completion so
  resources release deterministically.
- For truly process-scoped daemons, wire an explicit cancellation signal
  (`CancellationToken` or `watch` channel) and still await the `JoinSet` before
  exiting `main`.

## 3. `spawn_blocking` & Rayon Offload

Tokio runs cooperative scheduling across a small pool of worker threads (usually
one per CPU core). Blocking a worker thread stalls **every** unrelated task
scheduled on that thread.

- Offload synchronous filesystem I/O (`std::fs`), compression, heavy hashing/
  crypto, SQLite calls, and CPU bursts lasting longer than roughly **`100 us`**
  onto **`tokio::task::spawn_blocking`**.
- For pure CPU data parallelism (large slice transforms, SIMD batch kernels),
  dispatch onto a dedicated **Rayon** pool and send the result back over a
  `oneshot` channel so blocking I/O and CPU pools do not starve each other.
- Remember that `spawn_blocking` closures cannot be aborted once started; pass
  a lightweight `AtomicBool` cancel flag if long computations must exit early.

## 4. End-to-End Bounded Worker Example

```rust
use tokio::sync::mpsc;
use tokio::task::JoinSet;

pub(crate) async fn run_bounded(items: Vec<u64>) -> Result<(), mpsc::error::SendError<u64>> {
    let (tx, mut rx) = mpsc::channel::<u64>(64);
    let mut workers = JoinSet::new();
    workers.spawn(async move {
        while let Some(item) = rx.recv().await {
            let _ = tokio::task::spawn_blocking(move || item.wrapping_mul(3)).await;
        }
    });
    for item in items {
        tx.send(item).await?;
    }
    drop(tx);
    while workers.join_next().await.is_some() {}
    Ok(())
}
```

Closing `tx` via `drop(tx)` signals end-of-stream so the worker exits cleanly
before `workers.join_next().await` finishes draining.

## 5. Anti-Patterns

- `[-]` `mpsc::unbounded_channel()` on network, queue, or bursty ingress paths.
- `[-]` Detached `tokio::spawn(...)` calls whose `JoinHandle` is dropped.
- `[-]` Running `std::fs`, synchronous DNS/HTTP, or heavy CPU loops directly on
  Tokio async worker threads.

## 6. Checklist

- `[+]` Every channel has an explicit bounded capacity sized to memory budget.
- `[+]` All child tasks live inside `JoinSet<T>` with explicit drain/abort.
- `[+]` Blocking I/O and CPU bursts (> ~100 us) run in `spawn_blocking` or Rayon.
- `[+]` `JoinError` values are inspected rather than silently discarded.
