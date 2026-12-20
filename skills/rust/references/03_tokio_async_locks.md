# 03. Async Lock Discipline & `await_holding_lock`

## Contents

- [1. Why Sync Locks Must Never Cross `.await`](#1-why-sync-locks-must-never-cross-await)
- [2. Tight Lexical Scopes & Explicit `drop(guard)`](#2-tight-lexical-scopes--explicit-dropguard)
- [3. When `tokio::sync::Mutex` Is Warranted](#3-when-tokiosyncmutex-is-warranted)
- [4. Avoiding `RefCell` & `RwLock` Starvation](#4-avoiding-refcell--rwlock-starvation)
- [5. Anti-Patterns](#5-anti-patterns)
- [6. Checklist](#6-checklist)

## 1. Why Sync Locks Must Never Cross `.await`

Holding a synchronous **`std::sync::MutexGuard`**, **`std::sync::RwLock*Guard`**,
or **`std::cell::RefCell`** borrow across an `.await` point causes three severe
failures:

1. **Executor deadlock**: Task A acquires the OS mutex, yields at `.await`, and
   Task B on the same Tokio worker thread tries to lock the same mutex, blocking
   the worker thread that Task A needs to resume.
2. **Broken `Send` bounds**: Synchronous guards are `!Send` (or borrow `!Send`
   `RefCell`), preventing futures from compiling under work-stealing
   multi-thread executors.
3. **Throughput collapse**: Holding a blocking lock during network or timer
   waits stalls unrelated tasks waiting on that mutex.

Enable `clippy::await_holding_lock` and `clippy::await_holding_refcell_ref` at
`deny` inside `[lints.clippy]`.

## 2. Tight Lexical Scopes & Explicit `drop(guard)`

For fast in-memory state updates (counters, caches, routing tables), keep
`std::sync::Mutex` because it is far faster than an async mutex -- **strictly
inside a synchronous block with zero `.await` inside**:

```rust
use std::collections::HashMap;
use std::sync::Mutex;

pub(crate) async fn record_and_send(
    counts: &Mutex<HashMap<String, u64>>,
    key: String,
    tx: &tokio::sync::mpsc::Sender<(String, u64)>,
) -> Result<(), tokio::sync::mpsc::error::SendError<(String, u64)>> {
    let next_count = {
        let Ok(mut guard) = counts.lock() else {
            return Ok(());
        };
        let entry = guard.entry(key.clone()).or_insert(0);
        *entry = entry.saturating_add(1);
        let value = *entry;
        drop(guard);
        value
    };
    tx.send((key, next_count)).await
}
```

Calling `drop(guard)` explicitly inside the lexical scope guarantees the guard
is released before `tx.send(...).await` and makes lock lifetime immediately
visible during code review.

## 3. When `tokio::sync::Mutex` Is Warranted

Reach for `tokio::sync::Mutex` or `tokio::sync::RwLock` **only** when mutual
exclusion must genuinely span an `.await` point (for example, serializing a
two-step async protocol handshake or exclusive access to an async socket).

- Never default to `tokio::sync::Mutex` globally for tiny CPU-only maps; it
  adds async scheduler overhead and unfair queuing when `std::sync::Mutex`
  dropped pre-`.await` is simpler and faster.
- Remember lock ordering across multiple async mutexes to prevent task-level
  AB/BA deadlocks; consider a single owner actor task fed by a bounded `mpsc`
  channel instead of nested shared locks.

## 4. Avoiding `RefCell` & `RwLock` Starvation

- Keep `RefCell` borrows strictly synchronous and local; prefer message passing
  or owned state on async tasks.
- Never acquire a `RwLock` read lock, drop nothing, and try to upgrade to a
  write lock on the same thread/task -- that self-deadlocks.
- Under heavy write load, benchmark `Mutex` vs `RwLock`; write-starved read
  locks can delay updates indefinitely.

## 5. Anti-Patterns

- `[-]` Holding `std::sync::MutexGuard`, `RwLockReadGuard`, `RwLockWriteGuard`,
  or `RefCell` `Ref`/`RefMut` across `.await`.
- `[-]` Nesting multiple async locks without a documented global acquisition
  order.
- `[-]` Suppressing `clippy::await_holding_lock` with `#[allow(...)]`.

## 6. Checklist

- `[+]` `clippy::await_holding_lock` and `await_holding_refcell_ref` denied.
- `[+]` Every synchronous lock guard lives in a tight block and drops before
  `.await`.
- `[+]` `tokio::sync::Mutex` reserved strictly for locks that must span `.await`.
- `[+]` Shared mutable state with multi-step workflows considers an actor task
  plus bounded `mpsc` channel.
