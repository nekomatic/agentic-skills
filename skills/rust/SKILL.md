---
name: rust
description: >-
  Build, debug, and architect production Rust (1.80+, edition 2021+) systems and
  async services covering ownership, typestate, thiserror/anyhow error modeling,
  Tokio bounded mpsc channels, JoinSet structured concurrency, spawn_blocking,
  select! cancellation safety, async lock discipline, Axum routers with Tower,
  SQLx compile-time queries and locked migrations, async-nats JetStream
  backpressure, tiered Clippy lints, narrow unsafe/FFI with Miri, and checked
  numerics. USE FOR: Rust crate design, Tokio concurrency and cancellation,
  Axum/SQLx/JetStream services, Clippy governance, unsafe/FFI wrappers, and
  checked arithmetic. DO NOT USE FOR: C/C++ libuv or Abseil systems, Python
  FastAPI/Celery pipelines, JVM services, or standalone static gate scans.
license: MIT
compatibility: >-
  Rust 1.80+ (edition 2021+) with Tokio, Axum, SQLx, async-nats, Clippy, and
  optional Miri. Passive knowledge and reference skill; no runtime execution
  required.
metadata:
  style: tech
  scope: rust
  version: "1.0.0"
---

# Rust Systems & Async Service Engineering (Rust 1.80+)

This skill consolidates production engineering knowledge for building, debugging,
and architecting **Rust (`1.80+`, edition `2021+`)** libraries, **Tokio** async
services, **Axum** HTTP APIs, **SQLx** database layers, **async-nats** JetStream
consumers, and narrow **`unsafe`/FFI** wrappers governed by tiered **Clippy**
lints and **Miri**.

## How to use this skill

1. Confirm the crate's Rust edition, MSRV (`1.80+`), async runtime (`Tokio`
   multi-thread vs current-thread vs sync library), FFI exposure, and numeric
   precision requirements before designing changes.
2. Read the **Mental model -- five invariants you must hold** below before
   writing async, lock, `unsafe`, or error-handling code.
3. Open only the matching reference file from the **Capability index** below.
   Do not bulk-read every file.
4. For end-to-end file layouts -- how `Cargo.toml` lints, typestate errors,
   Tokio `JoinSet` loops, and Axum `Router` state wire together -- inspect the
   matching folder under `examples/`.
5. For multi-step feature delivery or architectural changes, consult
   [references/06_architecture_intake_and_decisions.md](references/06_architecture_intake_and_decisions.md)
   and [references/06_architecture_delivery_pipeline.md](references/06_architecture_delivery_pipeline.md).
6. Before declaring any Rust task done, walk the **Pre-flight checklist**.

Do not guess crate feature flags, SQLx macro bindings, or cancellation-safety
guarantees. Verify cancellation safety and lock scope on every async loop, and
treat `unsafe` preconditions as formal contracts backed by `// SAFETY:` comments
and Miri verification.

## Mental model -- five invariants you must hold

These five invariants prevent the vast majority of production Rust defects:

1. **Make invalid states unrepresentable.** Borrow `&[T]`/`&str`/`bytes::Bytes`
   on read-only paths instead of cloning, encode lifecycle states with typestate
   or exhaustive `enum`s rather than boolean flags, and propagate recoverable
   failures through typed `Result<T, E>` + `?` (zero bare `.unwrap()` in
   production paths).
2. **Bound every queue and own every task.** Use bounded
   `tokio::sync::mpsc::channel(capacity)` to apply natural backpressure rather
   than `unbounded_channel`, own dynamic child tasks inside `JoinSet<T>` for
   clean shutdown, and offload synchronous I/O or CPU work lasting roughly
   `100 us` or longer onto `tokio::task::spawn_blocking` (or Rayon).
3. **Never block the executor or lose state on drop.** Never hold
   `std::sync::MutexGuard`, `RwLock*Guard`, or `RefCell` borrows across
   `.await` (`clippy::await_holding_lock`); drop guards before awaiting or use
   `tokio::sync::Mutex` only when a lock must span `.await`. Audit every
   `tokio::select!` branch for drop-cancellation safety and `biased;`
   starvation risk.
4. **Tier Clippy lints; never enable `restriction` globally.** Deny
   `clippy::correctness`, warn on `suspicious`/`style`/`complexity`/`perf`,
   adopt `pedantic` incrementally, and cherry-pick targeted `restriction`
   lints (`unwrap_used`, `expect_used`, `as_conversions`, `float_cmp`,
   `cast_possible_truncation`, `cast_sign_loss`, `await_holding_lock`) inside
   `[lints.clippy]`.
5. **Isolate `unsafe` and check every narrowing conversion.** Default internal
   items to private or `pub(crate)`. Confine `unsafe` blocks and `extern "C"`
   shims to minimal wrapper modules with explicit `// SAFETY:` invariants and
   Miri CI coverage. Replace lossy `as` casts and silent wraparound with
   `TryFrom`, `.checked_*`, or `.saturating_*`, and preserve quiet NaNs across
   numeric boundaries.

## Capability index

Start with the single most specific reference matching your active task, then
pull in companion files only when the task crosses a boundary.

Reference filenames are prefixed by category: `01_core`, `02_types`, `03_tokio`,
`04_ecosystem`, `05_safety`, and `06_architecture`.

- [01_core_ownership_and_borrowing.md](references/01_core_ownership_and_borrowing.md):
  Rust 1.80+ ownership, borrowing, `&[T]`/`&str`/`bytes::Bytes` zero-copy APIs,
  clone discipline, immutability, and `pub(crate)` visibility defaults.
- [01_core_style_and_conventions.md](references/01_core_style_and_conventions.md):
  Normative RFC 2119 engineering style rules, positive replacement table, naming
  conventions, and scope boundaries across ecosystems.
- [02_types_typestate_and_errors.md](references/02_types_typestate_and_errors.md):
  Typestate state machines with marker types, exhaustive `enum` modeling,
  `Result`/`Option` propagation, `thiserror` domain errors, and `anyhow` at
  application boundaries.
- [02_types_numerics_and_conversions.md](references/02_types_numerics_and_conversions.md):
  `.checked_*`/`.saturating_*`/`.wrapping_*` integer arithmetic, `TryFrom` over
  lossy `as` casts, epsilon float comparisons, and quiet-NaN preservation and
  canonicalization across narrowing conversions and FFI.
- [03_tokio_channels_joinset_and_blocking.md](references/03_tokio_channels_joinset_and_blocking.md):
  Bounded `mpsc::channel(cap)` backpressure, `JoinSet<T>` structured task
  ownership and graceful shutdown, `spawn_blocking` offload, and Rayon for pure
  data parallelism.
- [03_tokio_select_and_cancellation.md](references/03_tokio_select_and_cancellation.md):
  Stackless `Future` drop-cancellation semantics, cancel-safe vs
  non-cancel-safe futures, external buffering, `biased;` starvation analysis,
  and adjacent `// cancel-safety:` notes.
- [03_tokio_async_locks.md](references/03_tokio_async_locks.md):
  Avoiding `std::sync::MutexGuard`/`RwLock*Guard`/`RefCell` borrows across
  `.await`, tight lexical lock scopes with `drop(guard)`, and when
  `tokio::sync::Mutex` is warranted.
- [04_ecosystem_axum_and_tower.md](references/04_ecosystem_axum_and_tower.md):
  DI-free Axum composition root via `Router::with_state`, `Arc<dyn Trait>`,
  typed `thiserror` to `IntoResponse` mapping, `Tower` middleware layers, and
  `with_graceful_shutdown`.
- [04_ecosystem_sqlx_and_migrations.md](references/04_ecosystem_sqlx_and_migrations.md):
  Compile-time checked `sqlx::query!` / `query_as!`, offline `.sqlx/` query
  cache, explicit bounded `Pool` options, advisory-locked `sqlx::migrate!`, and
  Expand-Contract zero-downtime migrations.
- [04_ecosystem_async_nats_jetstream.md](references/04_ecosystem_async_nats_jetstream.md):
  JetStream pull consumers for backpressure, `ack`/`double_ack`/`AckKind::Nak`,
  bounded stream retention (`max_bytes`, `max_messages`, `max_age`),
  `duplicate_window` deduplication, idempotent Inbox keys, and DLQ routing.
- [05_safety_clippy_governance.md](references/05_safety_clippy_governance.md):
  Tiered `[lints.clippy]` configuration (`correctness` deny, `suspicious`/
  `perf` warn, selective `restriction` lints), why global
  `clippy::restriction` is forbidden, and narrow `#[expect(...)]` usage.
- [05_safety_unsafe_ffi_and_miri.md](references/05_safety_unsafe_ffi_and_miri.md):
  Minimal `unsafe` encapsulation, `// SAFETY:` preconditions, private
  `extern "C"` FFI shims, pointer/length/UTF-8 validation, `Drop` RAII wrappers,
  and `Miri` CI checks.
- [06_architecture_intake_and_decisions.md](references/06_architecture_intake_and_decisions.md):
  Read-only Socratic architecture intake (Questions 1--5), hard intake gate,
  and the Tokio/Clippy/unsafe decision matrix paired with
  `assets/adr-template.md`.
- [06_architecture_delivery_pipeline.md](references/06_architecture_delivery_pipeline.md):
  Gated 6-phase delivery pipeline (`Frame` through `Ship`), HITL stop-gates
  (`GATE-1`--`GATE-3`), 3-cycle retry cap, rollback checks, per-phase `[ ]`
  exit checklists, and sign-off template.

## Common task playbooks

End-to-end decision sketches combining multiple references for routine tasks
(Axum endpoint with Tower limits, bounded Tokio worker pipeline, safe C FFI
wrapper, SQLx Expand-Contract migration, JetStream pull consumer with DLQ, and
tiered Clippy onboarding) live in
[references/common-task-playbooks.md](references/common-task-playbooks.md).

## Pre-flight checklist before declaring work done

Walk through each item whenever you add or modify Rust crates or async services:

- [ ] `Cargo.toml` defines tiered `[lints.clippy]` (`correctness = "deny"` plus
  selective `restriction` lints); global `#![deny(clippy::restriction)]` is
  absent.
- [ ] Read-only APIs borrow `&[T]`/`&str`/`bytes::Bytes`; internal items default
  to private or `pub(crate)`; bindings stay immutable unless mutation is needed.
- [ ] Recoverable failures propagate via typed `Result`/`Option` and `?`; zero
  bare `.unwrap()` or `.expect()` calls remain in non-test production code.
- [ ] Every Tokio channel is bounded (`mpsc::channel(cap)`); spawned child tasks
  are owned inside `JoinSet<T>` with explicit drain or abort on shutdown.
- [ ] CPU-heavy and blocking OS/filesystem calls run inside `spawn_blocking` or
  Rayon, never directly on async worker threads.
- [ ] Zero `std::sync::MutexGuard`, `RwLock*Guard`, or `RefCell` borrows remain
  alive across `.await`.
- [ ] Every `tokio::select!` block carries an adjacent `// cancel-safety:` note
  and documents starvation analysis if `biased;` is enabled.
- [ ] Narrowing numeric conversions use `TryFrom` or `.checked_*`/`.saturating_*`
  instead of lossy `as` casts; float equality uses domain epsilon tolerances.
- [ ] Every `unsafe` block is minimized inside a safe wrapper with an adjacent
  `// SAFETY:` precondition comment; foreign handles implement `Drop` RAII.
- [ ] SQLx queries use `query!`/`query_as!` with parameterized bindings and
  offline `.sqlx/` metadata; `Pool` limits and `migrate!` locks are explicit.
- [ ] JetStream streams enforce `max_bytes`, `max_messages`, `max_age`, and
  `duplicate_window`; consumers use pull mode with explicit ack/nak/DLQ.
- [ ] In external CI (never executed against untrusted collected repos),
  `cargo clippy`, tests, and `Miri` (for `unsafe` crates) pass cleanly.

Report each check as `[+]` passed, `[-]` failed, or `[ ]` not run with the
exact command and observed result.

## Conventions used across this skill

- "MSRV" = Minimum Supported Rust Version (`1.80+`, edition `2021+`).
- "RAII" = Resource Acquisition Is Initialization (`Drop`-managed handles).
- "UB" = Undefined Behavior; checked with `Miri` on crates containing `unsafe`.
- Checklist markers use ASCII notation: `[+]` pass/done, `[-]` fail/not-done,
  and `[ ]` not yet assessed.
- Examples under `examples/` are self-contained original source skeletons for
  static inspection and reference; do not claim compilation or runtime execution
  without running `cargo` in an external buildable environment.

## Where to look inside this skill

- `references/` -- category-indexed deep dives and
  [common-task-playbooks.md](references/common-task-playbooks.md).
- `assets/adr-template.md` -- 1-page MADR ADR and EARS acceptance clause
  template for Rust/Tokio architecture intake.
- `examples/README.md` -- index of original static-verified source skeletons.
- `examples/typestate_errors/` -- typestate session machine, `thiserror` domain
  errors, `TryFrom` narrowing, and tiered `[lints.clippy]`.
- `examples/tokio_joinset_cancel/` -- bounded `mpsc::channel`, `JoinSet`,
  `spawn_blocking`, cancel-safe `tokio::select!`, and lock-drop discipline.
- `examples/axum_router_state/` -- DI-free Axum `Router::with_state`, `Arc`
  trait state, `thiserror` to `IntoResponse`, `Tower` layers, and graceful
  shutdown.
