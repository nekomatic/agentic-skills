# ADR-NNN: <Rust / Tokio Component Title>

- **Status**: Proposed | Approved
- **Crate / Edition**: `<crate-name, edition 2021+, rust-version 1.80+>`
- **Runtime**: `<Tokio multi-thread | Tokio current-thread | Sync library | FFI wrapper>`
- **Gates**: `<[lints.clippy] tiers + Miri (when unsafe present)>`

## Context
<Problem statement, throughput/latency SLA, external ingress boundaries,
SQLx/Axum/JetStream dependencies, and FFI or numeric precision constraints.>

## Decision
- **Ownership & errors**: `<typestate/enum model, thiserror domain errors, zero bare unwrap>`
- **Backpressure & lifecycle**: `<bounded mpsc::channel(N) + JoinSet<T> structured shutdown>`
- **Blocking & locks**: `<spawn_blocking offload; zero std::sync::MutexGuard or RefCell across .await>`
- **Cancellation**: `<select! cancel-safety proof and biased; starvation analysis>`
- **Unsafe & Clippy**: `<isolated // SAFETY: blocks, Drop RAII handles, correctness deny + selective restriction lints>`
- **Numerics**: `<TryFrom, checked/saturating arithmetic, epsilon float compare, quiet-NaN policy>`

## EARS Acceptance Clauses
- WHEN input bursts exceed capacity, THE SYSTEM SHALL apply backpressure via bounded `mpsc::channel(N)`.
- WHEN shutting down, THE SYSTEM SHALL cancel and await all tasks owned by `JoinSet<T>`.
- WHEN a recoverable error occurs on an external boundary, THE SYSTEM SHALL return a typed `Result<T, E>` without panicking.
- IF `unsafe` is required for FFI or OS interop, THEN THE SYSTEM SHALL confine it inside a private wrapper with `// SAFETY:` preconditions verified by Miri.

## Consequences
- **Positive**: `<predictable memory bounds, clean shutdown, compile-time checked contracts>`
- **Trade-offs**: `<explicit capacity tuning, slightly more boilerplate for TryFrom and error enums>`
