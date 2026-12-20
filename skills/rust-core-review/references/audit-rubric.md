# Rust & Tokio Core Audit Rubric

## Severity Definitions

- **BLOCK**: Deadlock across `.await`, unsound `unsafe` without documented
  invariants, or production panic risk on untrusted external input.
- **CONCERNS**: Drop-cancellation state loss, unbounded queue OOM risk, blocking
  async worker threads, lossy numeric conversions, or noisy global Clippy
  configuration.
- **INFO**: Narrower visibility (`pub(crate)`), zero-copy slice signatures, or
  cleaner checked arithmetic.

## Rules

1. **Lock Across `.await` (`BLOCK`)**: Flag `std::sync::MutexGuard`,
   `RwLock*Guard`, or `RefCell` borrows alive across `.await`
   (`clippy::await_holding_lock` / `await_holding_refcell_ref`).
2. **Undocumented or Broad `unsafe` (`BLOCK`)**: Require minimal scope inside
   private helpers, an explicit `// SAFETY:` comment proving every invariant,
   `Drop` RAII wrappers for foreign handles, and Miri CI coverage.
3. **`select!` Cancel Safety (`CONCERNS`)**: Verify losing branches in looped
   `tokio::select!` cannot lose partial reads or corrupt protocol state; check
   `biased;` ordering for starvation risk and require an adjacent
   `// cancel-safety:` note.
4. **Backpressure & Blocking (`CONCERNS`)**: Flag `mpsc::unbounded_channel`,
   detached `tokio::spawn` without `JoinSet`, and synchronous `std::fs` or CPU
   loops running directly on Tokio worker threads.
5. **Global `clippy::restriction` (`CONCERNS`)**: Require
   `correctness = "deny"` in `[lints.clippy]` plus explicit selective
   `restriction` lints; reject `#![deny(clippy::restriction)]` and
   `#![warn(clippy::restriction)]`.
6. **Panic & Numeric Hygiene (`CONCERNS` / `INFO`)**: Flag bare `.unwrap()` /
   `.expect()` in production paths, unchecked narrowing `as` casts, exact float
   `==` comparisons, and public exposure of internal items that should be
   `pub(crate)`.
