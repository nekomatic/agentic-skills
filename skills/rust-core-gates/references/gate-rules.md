# Rust & Tokio Core Gate Rules

Deterministic static rules (`RST001`--`RST008`) enforced against `.rs` source
files and `Cargo.toml` manifests without compiling or executing target code.

| Rule ID | Severity | Condition Detected | Why It Matters | Remediation |
| --- | --- | --- | --- | --- |
| `RST001` | `ERROR` | Holding `std::sync::Mutex`/`RwLock` or `RefCell` guard across `.await` | Deadlocks work-stealing async runtimes and violates `Send` bounds (`await_holding_lock`) | Drop synchronous guard before `.await` or use `tokio::sync::Mutex` only when needed |
| `RST002` | `ERROR` | Global `#![deny(clippy::restriction)]` or `#![warn(clippy::restriction)]` | Contradictory rules create noisy, unmaintainable lint churn | Deny `clippy::correctness` and cherry-pick targeted `restriction` lints |
| `RST003` | `ERROR` | Tokio `mpsc::unbounded_channel` | Removes backpressure and hides overload until OOM | Use bounded `mpsc::channel(capacity)` |
| `RST004` | `ERROR` | Detached `tokio::spawn(` without `JoinSet` ownership | Leaks orphaned tasks silently across errors and shutdown | Own child tasks in `JoinSet<T>` with explicit drain/abort |
| `RST005` | `ERROR` | `unsafe {` block missing an adjacent `// SAFETY:` invariant comment | Obscures memory/UB audit boundaries across FFI and SIMD wrappers | Document exact safety preconditions directly above every `unsafe` block |
| `RST006` | `WARN` | `tokio::select!` without cancellation-safety comment | Losing branches drop mid-poll, discarding partially buffered state | Audit arms for drop-cancellation safety and comment invariants |
| `RST007` | `WARN` | `.unwrap` / `.expect(` in non-test production code | Converts recoverable errors into thread panics | Propagate `Result`/`Option` via `?` and cherry-pick `clippy::unwrap_used` |
| `RST008` | `WARN` | Unchecked `as ` numeric cast (`as_conversions`), exact float `==`, or `Cargo.toml` missing `[lints.clippy]` | Silent truncation/sign-loss or unconfigured tiered Clippy governance | Use `TryFrom`/`from`, epsilon comparisons, and `[lints.clippy]` |

## Configuration Options

`assets/rust-core-gate-config.json` supports:

- `disabledRules`: Array of rule IDs (keep empty by default).

## Notes

- Scanner is strictly static and read-only; comment-only lines are skipped for line-level checks.
- Test sections under `#[cfg(test)]` are ignored for `RST007`.
- All file paths in JSON output use forward slashes relative to `<target_dir>`.
