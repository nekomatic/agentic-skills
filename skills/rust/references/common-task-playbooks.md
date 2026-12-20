# Common Task Playbooks

End-to-end decision sketches combining references from this skill for six
routine Rust engineering tasks. Open the paired reference files when you need
deep rationale or edge-case rules.

## Contents

- [1. Add an Axum Endpoint with Typed Errors and Tower Limits](#1-add-an-axum-endpoint-with-typed-errors-and-tower-limits)
- [2. Build a Bounded Tokio Worker Pipeline with Graceful Shutdown](#2-build-a-bounded-tokio-worker-pipeline-with-graceful-shutdown)
- [3. Wrap a C FFI Library Safely with RAII and Miri](#3-wrap-a-c-ffi-library-safely-with-raii-and-miri)
- [4. Add a Compile-Time Checked SQLx Query and Migration](#4-add-a-compile-time-checked-sqlx-query-and-migration)
- [5. Configure an `async-nats` JetStream Pull Consumer with DLQ](#5-configure-an-async-nats-jetstream-pull-consumer-with-dlq)
- [6. Onboard Tiered `[lints.clippy]` onto an Existing Crate](#6-onboard-tiered-lintsclippy-onto-an-existing-crate)

## 1. Add an Axum Endpoint with Typed Errors and Tower Limits

Pairs with `04_ecosystem_axum_and_tower.md`, `02_types_typestate_and_errors.md`,
and `examples/axum_router_state/`.

1. Add any new dependency trait to `AppState` as `Arc<dyn MyPort + Send + Sync>`.
2. Validate request DTO fields using `TryFrom` or checked constructors (zero
   `.unwrap()`).
3. Return `Result<Json<Resp>, ApiError>` where `ApiError` derives
   `thiserror::Error` and maps explicitly to HTTP status codes in `IntoResponse`
   without leaking internal errors.
4. Register the route on `Router<AppState>` behind `ServiceBuilder` layers for
   timeout, concurrency limit, body-size limit, and tracing.
5. Verify `with_graceful_shutdown` drains active requests cleanly.

## 2. Build a Bounded Tokio Worker Pipeline with Graceful Shutdown

Pairs with `03_tokio_channels_joinset_and_blocking.md`,
`03_tokio_select_and_cancellation.md`, `03_tokio_async_locks.md`, and
`examples/tokio_joinset_cancel/`.

1. Size a bounded `mpsc::channel(capacity)` from memory budget and burst SLA.
2. Spawn workers into a `JoinSet<Result<T, WorkerError>>` (no detached
   `tokio::spawn`).
3. Offload sync I/O or CPU work (> ~100 us) via `spawn_blocking` (or Rayon).
4. Inside each worker loop, guard any `std::sync::Mutex` in a tight block and
   explicitly `drop(guard)` before `.await`.
5. Put a `// cancel-safety:` comment directly above `tokio::select!`; race only
   cancel-safe futures (`recv`, `notified`) and omit `biased;` unless proven
   starvation-free.
6. Drop senders or signal shutdown, drain `workers.join_next().await`, and
   inspect `JoinError` values.

## 3. Wrap a C FFI Library Safely with RAII and Miri

Pairs with `05_safety_unsafe_ffi_and_miri.md` and
`02_types_numerics_and_conversions.md`.

1. Keep `extern "C"` declarations inside a private `sys` module.
2. Check nulls, `usize::try_from(len)` bounds, UTF-8 validity, and quiet-NaN
   preservation before creating Rust slices or calling C.
3. Wrap owning pointers in a newtype implementing `Drop` with a `// SAFETY:`
   comment above each `unsafe` block.
4. Catch Rust panics at `extern "C"` callback boundaries with `catch_unwind`.
5. Split pure-Rust buffer/index logic so unit tests run under `Miri` in CI, and
   run C-boundary tests under ASan/UBSan.

## 4. Add a Compile-Time Checked SQLx Query and Migration

Pairs with `04_ecosystem_sqlx_and_migrations.md`.

1. Add a new versioned migration file following Expand-Contract (never edit an
   applied migration).
2. Write `sqlx::query!` or `sqlx::query_as!` using `$1`/`$2` bound parameters.
3. Refresh and commit offline `.sqlx/` query metadata JSON via `cargo sqlx
   prepare`.
4. Confirm `PoolOptions` bounds (`min_connections`, `max_connections`,
   `acquire_timeout`, `idle_timeout`, `max_lifetime`,
   `acquire_slow_threshold`).
5. Run `sqlx::migrate!` as a locked pre-deploy job (`locking = true`).

## 5. Configure an `async-nats` JetStream Pull Consumer with DLQ

Pairs with `04_ecosystem_async_nats_jetstream.md`.

1. Create the stream with explicit `max_bytes`, `max_messages` (or per-subject),
   `max_age`, and `duplicate_window`.
2. Ensure producers attach deterministic `Nats-Msg-Id` headers.
3. Consume via pull mode with bounded `max_ack_pending`.
4. Persist an idempotent Inbox key inside the business transaction; acknowledge
   with `ack()`, `double_ack()` (when server persistence confirmation is needed),
   or `AckKind::Nak` for transient failures.
5. Set `max_deliver` and route exhausted/poison-pill frames to a DLQ before
   sending `AckKind::Term`.

## 6. Onboard Tiered `[lints.clippy]` onto an Existing Crate

Pairs with `05_safety_clippy_governance.md` and `02_types_numerics_and_conversions.md`.

1. Add `[lints.clippy]` (or `[workspace.lints.clippy]` + `workspace = true`)
   with `correctness`, `await_holding_lock`, `await_holding_refcell_ref`, and
   `mem_forget` at `deny`.
2. Enable `suspicious`, `perf`, `style`, and `complexity` at `warn`.
3. Cherry-pick `unwrap_used`, `expect_used`, `as_conversions`,
   `cast_possible_truncation`, `cast_sign_loss`, and `float_cmp` (never the
   entire `clippy::restriction` group).
4. Replace bare `.unwrap()` with `?`, lossy `as` casts with `TryFrom`, and
   exact float `==` with epsilon tolerances.
5. Keep any unavoidable exemption at the narrowest expression using
   `#[expect(clippy::..., reason = "...")]`.
