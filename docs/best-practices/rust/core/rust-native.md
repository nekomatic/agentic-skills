# Rust 1.80+ Native & Async Engineering (Subject C)

- **Domain**: `rust-native` (Subject C -- **Active**, platform-specific Stage 4 skill: `skills/rust/`)
- **Target Scope**: Modern Rust (`1.80+` / Tokio async runtime, `thiserror`/`anyhow`, Axum, Clippy lints, bounded channels, `unsafe` boundary hygiene); contrasted against C/C++ and C# `.NET <= 10`
- **Side**: Systems / Runtime / Network Service / Parser / Audio DSP / Native Library
- **Justification Rubric**: [`../../methodology.md`](../../methodology.md) (5-Pillar Rubric: Correctness/Concurrency, Security/Threat, Performance/Memory, Maintainability/Portability, Operational/Licensing/Cost)
- **Primary Evidence**: `INV-020/03` (`P09`--`P16`)
- **Upstream Subject B & A Links**: [`numeric-formats-and-hardware-precision.md`](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md), [`simd-vectorization-and-fast-approximations.md`](../../hardware/arithmetic/simd-vectorization-and-fast-approximations.md), [`type-systems-inference-and-effects.md`](../../pl/compilers-types-vms/type-systems-inference-and-effects.md), [`bytecode-vms-jit-and-resumable-state-machines.md`](../../pl/compilers-types-vms/bytecode-vms-jit-and-resumable-state-machines.md)
- **Paired C/C++ Companion**: [`c-cpp-native.md`](../../c-cpp/core/c-cpp-native.md)
- **License Hygiene**: MIT (`tokio-rs/tokio`), MIT OR Apache-2.0 (`rust-lang/rust-clippy`). All snippets below are minimal, original illustrations.

---

## 1. Context & When to Apply

Apply this document when designing or auditing Rust services, CLIs, parsers, or FFI libraries using Tokio, Axum, typestate/error contracts, and Clippy CI enforcement.

Core invariants:
- **Zero-copy borrow safety**: `&[T]`, `&str`, and `bytes::Bytes` enforce lifetime bounds at compile time without runtime GC or dangling views.
- **Immutability & visibility defaults**: Keep bindings immutable by default and keep items private / `pub(crate)`, exporting only intentional public API contracts.
- **Async cancellation model**: Tokio futures drop mid-poll when cancelled or deselected in `tokio::select!`; backpressure relies on bounded `mpsc::channel(capacity)` and `JoinSet<T>` ownership.

---

## 2. Decision & Justification Matrix (`[+]` vs. `[ ]` vs. `[-]`)

| ID | Status | Pattern / Anti-Pattern | 5-Pillar Justification Summary | Primary Evidence |
| --- | :---: | --- | --- | --- |
| `BP-01` | `[+]` | Tokio bounded `mpsc::channel`, `JoinSet<T>` & `spawn_blocking` isolation | Prevents unbounded queue OOM, orphaned task leaks, and cooperative executor starvation | `INV-020/03` `P09`--`P11` |
| `BP-02` | `[+]` | Tiered Clippy governance (`correctness` deny + selective `restriction` lints) | Catches unwrap/expect/cast/lock traps early without global lint churn | `INV-020/03` `P13` |
| `BP-03` | `[+]` | Borrow-checked zero-copy views (`&[T]`, `&str`, `bytes::Bytes`) | Eliminates defensive buffer clones with compiler-verified lifetimes | `INV-020/03` `P06` |
| `BP-04` | `[+]` | Explicit numeric cast checks, quiet-NaN preservation & nominal `Result` | Denies `cast_possible_truncation`, `cast_sign_loss`, `as_conversions`, exact `float_cmp` | `INV-020/03` `P15`, `P16` |
| `CP-01` | `[ ]` | `tokio::select!` cancellation safety & `biased;` ordering | Useful for racing cancellation-safe futures, but losing branches drop mid-poll | `INV-020/03` `P12` |
| `CP-02` | `[ ]` | Narrow `unsafe` / FFI boundary encapsulation | Required for OS/ABI/SIMD edges inside tiny audited modules with `// SAFETY:` invariants | `INV-020/03` Sec 2, 4 |
| `AP-01` | `[-]` | Holding `std::sync::MutexGuard` / `RefCell` borrow across `.await` | Deadlocks work-stealing async runtimes or breaks `Send` bounds (`AWAIT_HOLDING_LOCK`) | `INV-020/03` `P14` |
| `AP-02` | `[-]` | Enabling entire `clippy::restriction` group or silent `as` truncation | Creates contradictory lint noise while hiding real truncation/sign-loss bugs | `INV-020/03` `P13`, `P15` |

---

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### `BP-01` `[+]`: Tokio Bounded `mpsc`, `JoinSet<T>` & `spawn_blocking` Offload

- **Evidence**: `tokio-rs/tokio @ d74652f` (`tokio/src/sync/mpsc/bounded.rs` L159, L816, L924, L988, L1046; `tokio/src/task/join_set.rs` L64, L142, L254, L463, L591; `tokio/src/task/blocking.rs` L222).
- **Why Best Practice**: Bounded `mpsc::channel(capacity)` enforces backpressure; `JoinSet<T>` ties child task lifetimes to one owner (`abort_all()`/`Drop`); `spawn_blocking` keeps sync I/O and CPU bursts off async worker threads.
- **Why Not Alternatives**: Unbounded channels hide overload until OOM; detached `tokio::spawn` tasks leak silently across shutdown.
- **Original Minimal Snippet (Rust)**:

```rust
use tokio::sync::mpsc;
use tokio::task::JoinSet;

pub(crate) async fn run_bounded(items: Vec<u64>) -> Result<(), mpsc::error::SendError<u64>> {
    let (tx, mut rx) = mpsc::channel::<u64>(64);
    let mut workers = JoinSet::new();
    workers.spawn(async move {
        while let Some(_item) = rx.recv().await {
            // process item with bounded memory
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

### `BP-02` `[+]`: Tiered Clippy Lint Governance

- **Evidence**: `rust-lang/rust-clippy @ 9863a35` (`book/src/README.md` L1--L40; `clippy_lints/src/approx_const.rs` L11--L42; `as_conversions.rs` L6--L57; `declared_lints.rs` L11, L37, L67, L71, L145, L257, L391, L528, L624--L625).
- **Why Best Practice**: Deny `clippy::correctness`, warn on `suspicious`/`style`/`complexity`/`perf`, opt into `pedantic` incrementally, and cherry-pick individual `restriction` lints (`unwrap_used`, `expect_used`, `as_conversions`, `float_cmp`, `mem_forget`).
- **Why Not Alternatives**: Enabling the entire `restriction` group causes self-contradictory lint churn.

### `BP-03` `[+]`: Borrow-Checked Zero-Copy Views

- **Evidence**: `INV-020/03` `P06`.
- **Why Best Practice**: `&[T]`, `&str`, and `bytes::Bytes` pass slices across parser and HTTP handlers without copying while enforcing borrow lifetimes statically.
- **Why Not Alternatives**: Cloning owned `Vec<u8>` / `String` per parser token adds heap pressure.

### `BP-04` `[+]`: Explicit Numeric Cast Checks & Nominal `Result`

- **Evidence**: `INV-020/03` `P15`, `P16`; Subject B [`numeric-formats-and-hardware-precision.md`](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md).
- **Why Best Practice**: Replace `as` narrowing casts with `TryFrom`/`try_into`, preserve quiet-NaN bits across narrowed float conversions, deny exact `float_cmp`, and model recoverable failures via nominal `Result<T, E>`.
- **Why Not Alternatives**: Silent `as` truncation drops high bits cleanly without warning.

### `CP-01` `[ ]`: `tokio::select!` Cancellation Safety & `biased;` Priority

- **Evidence**: `tokio-rs/tokio @ d74652f` (`tokio/src/macros/select.rs` L77, L101--L152, L325--L337, L438--L442, L708).
- **Apply Only When**: Racing cancellation-safe futures (`rx.recv()` vs. shutdown signal). Use `biased;` only when priority order is mandatory and starvation is impossible.
- **Do NOT Apply When**: Putting partially buffered non-cancellation-safe reads directly inside a `select!` branch.
- **Why Conditional**: Losing branches drop mid-poll, losing internal state.

### `CP-02` `[ ]`: Narrow `unsafe` / FFI Boundary Encapsulation

- **Apply Only When**: Wrapping C ABI callbacks, OS syscalls, or explicit SIMD intrinsics inside a tiny audited module with written `// SAFETY:` preconditions.
- **Do NOT Apply When**: Spreading `unsafe` blocks across application logic.
- **Why Conditional**: FFI boundaries require `unsafe`, while uncontained `unsafe` erodes Rust's core guarantee.

---

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### `AP-01` `[-]`: Holding Blocking Locks or `RefCell` Borrows Across `.await`

- **What It Looks Like**: Keeping a `std::sync::MutexGuard` or `RefCell::borrow_mut()` live across an `.await` point.
- **Why It Is a Bad Practice**: Verified in `rust-lang/rust-clippy @ 9863a35` (`clippy_lints/src/await_holding_invalid.rs` L14--L178, L243; `INV-020/03` `P14`). Deadlocks Tokio worker threads and breaks `Send`.
- **Replace With**: Drop sync guards in an inner lexical scope before `.await`, or use `tokio::sync::Mutex` only when a lock must truly span an async operation.

### `AP-02` `[-]`: Global `clippy::restriction` Group & Silent `as` Casts

- **What It Looks Like**: `#![deny(clippy::restriction)]` or unchecked `val as u16` narrowing casts.
- **Why It Is a Bad Practice**: `rust-lang/rust-clippy @ 9863a35` (`book/src/README.md` L1--L40; `INV-020/03` `P13`, `P15`).
- **Replace With**: Cherry-picked `restriction` lints + `try_into()` (`BP-02`, `BP-04`).

---

## 5. Production Hardening & Review Checklist

- [ ] Tokio queues are bounded (`mpsc::channel(cap)`), tasks are owned in `JoinSet<T>`, and sync I/O uses `spawn_blocking`.
- [ ] Every `tokio::select!` branch is audited for drop-cancellation safety.
- [ ] Zero `std::sync::MutexGuard` or `RefCell` borrows cross `.await`.
- [ ] Workspace lints deny `clippy::correctness` plus targeted `restriction` checks (`unwrap_used`, `as_conversions`, `float_cmp`).
- [ ] Bindings default to immutable and internal modules default to private / `pub(crate)`; `unsafe` has written `// SAFETY:` proofs.

---

## 6. Source Citations

- Rubric: [`../../methodology.md`](../../methodology.md)
- Subject C Research: `INV-020/03` (`03-c-cpp-and-rust-native-idioms.md`) (`P06`, `P09`--`P16`)
- Upstream Subject B Docs:
  - [`../../hardware/arithmetic/numeric-formats-and-hardware-precision.md`](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md)
  - [`../../hardware/arithmetic/simd-vectorization-and-fast-approximations.md`](../../hardware/arithmetic/simd-vectorization-and-fast-approximations.md)
- Upstream Subject A Docs:
  - [`../../pl/compilers-types-vms/type-systems-inference-and-effects.md`](../../pl/compilers-types-vms/type-systems-inference-and-effects.md)
  - [`../../pl/compilers-types-vms/bytecode-vms-jit-and-resumable-state-machines.md`](../../pl/compilers-types-vms/bytecode-vms-jit-and-resumable-state-machines.md)
