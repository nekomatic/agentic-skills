# 03. `tokio::select!` & Drop-Cancellation Safety

## Contents

- [1. Stackless Future Cancellation Mechanics](#1-stackless-future-cancellation-mechanics)
- [2. Cancel-Safe vs Non-Cancel-Safe Futures](#2-cancel-safe-vs-non-cancel-safe-futures)
- [3. External Buffering & Preserving Partial State](#3-external-buffering--preserving-partial-state)
- [4. `biased;` Ordering & Starvation Risk](#4-biased-ordering--starvation-risk)
- [5. Anti-Patterns](#5-anti-patterns)
- [6. Checklist](#6-checklist)

## 1. Stackless Future Cancellation Mechanics

Rust futures are **lazy, poll-driven state machines**. Inside `tokio::select!`,
all branch futures are polled concurrently; the moment one branch completes,
every losing branch is **dropped immediately** at its most recent `.await`
point. Any progress stored only inside that dropped future's local variables is
discarded permanently.

Because of this, place an explicit `// cancel-safety: ...` comment immediately
above every `tokio::select!` block explaining why losing branches are safe to
drop (or how state survives externally).

## 2. Cancel-Safe vs Non-Cancel-Safe Futures

| Future / Method | Cancel-Safe? | Notes |
| --- | --- | --- |
| `mpsc::Receiver::recv` | Yes | Unconsumed messages stay in the channel. |
| `broadcast::Receiver::recv` | Yes | Message stays in buffer (unless lagged). |
| `watch::Receiver::changed` | Yes | Waiter re-registers cleanly on next poll. |
| `Notify::notified` | Yes | Best pinned when looped across polls. |
| `TcpListener::accept` | Yes | Pending socket stays in kernel backlog. |
| `tokio::time::sleep` | Yes (stateless) | Timer resets unless pinned outside the loop. |
| `AsyncReadExt::read_exact` | **No** | Partially read bytes are lost when dropped. |
| `AsyncWriteExt::write_all` | **No** | Partial writes leave framing corrupted. |
| Multi-step `async fn` | **Usually No** | Any state held across `.await` points is lost. |

## 3. External Buffering & Preserving Partial State

When you must race a framed socket read against a shutdown signal inside a loop:

- Use `AsyncReadExt::read_buf` with a caller-owned `BytesMut` living **outside**
  the `select!` block so bytes already read stay intact if another branch wins.
- Or pin a long-lived future (`tokio::pin!(fut);`) outside the loop and poll
  `&mut fut` inside `select!` so it resumes from its suspended state rather
  than restarting from scratch.
- Alternatively, isolate non-cancel-safe protocol logic inside its own
  `JoinSet` task communicating over a bounded `mpsc` channel, and race only the
  channel `recv()` inside `select!`.

```rust
use tokio::sync::{mpsc, Notify};

pub(crate) async fn select_loop(
    mut rx: mpsc::Receiver<u64>,
    shutdown: &Notify,
) -> Option<u64> {
    // cancel-safety: rx.recv() and shutdown.notified() are both cancel-safe;
    // omitting `biased;` ensures fairness under sustained rx traffic.
    tokio::select! {
        item = rx.recv() => item,
        () = shutdown.notified() => None,
    }
}
```

## 4. `biased;` Ordering & Starvation Risk

By default, `tokio::select!` polls branches in a pseudo-random order to prevent
starvation. Enabling **`biased;`** always polls top-to-bottom:

- Use `biased;` only when strict priority is intentional (for example, checking
  a shutdown notification before accepting new work).
- Verify that a high-throughput first branch cannot permanently starve lower
  branches (for example, heartbeats, ack flushes, or timer ticks).
- Document the starvation invariant directly in the `// cancel-safety:` comment
  above the block.

## 5. Anti-Patterns

- `[-]` Calling `read_exact`, `write_all`, or multi-step database transactions
  directly inside a looped `tokio::select!` branch.
- `[-]` Creating `tokio::time::sleep(...)` inside a loop arm when a single
  `Interval` or pinned timer is intended (causes perpetual reset).
- `[-]` Adding `biased;` with a busy producer branch above shutdown or timer
  arms.

## 6. Checklist

- `[+]` Every `tokio::select!` has an adjacent `// cancel-safety:` comment.
- `[+]` Only cancel-safe futures (or pinned/externally buffered futures) run in
  `select!` loops.
- `[+]` `biased;` is omitted by default, or justified against starvation.
- `[+]` Complex multi-step workflows run inside dedicated `JoinSet` tasks.
