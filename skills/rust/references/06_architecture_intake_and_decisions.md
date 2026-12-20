# 06. Architecture Intake & Decision Matrix

Read-only Socratic architecture intake and decision matrix for Rust (`1.80+`,
edition `2021+`) and Tokio systems before scaffolding crates or writing code.
Pair with `assets/adr-template.md` at the skill root.

## Contents

- [1. Hard Intake Gate](#1-hard-intake-gate)
- [2. Socratic Intake Questions (1--5)](#2-socratic-intake-questions-1--5)
- [3. Stop-Until-Confirmed Output Contract](#3-stop-until-confirmed-output-contract)
- [4. Tokio, Clippy & `unsafe` Decision Matrix](#4-tokio-clippy--unsafe-decision-matrix)

## 1. Hard Intake Gate

- **Do not** scaffold Cargo crates or Tokio runtimes until Questions 1--5 are
  answered and the 1-page ADR drafted from `assets/adr-template.md` is approved.
- Run intake as a passive advisory review: zero file mutation or shell
  execution until design decisions are confirmed.

## 2. Socratic Intake Questions (1--5)

1. **Backpressure & Task Ownership**: What explicit capacity bounds every
   `mpsc::channel(capacity)`, and are all spawned tasks owned inside
   `JoinSet<T>` for clean shutdown?
2. **Blocking & Lock Hygiene**: Which CPU/sync I/O calls move to
   `spawn_blocking` (or Rayon), and how do we guarantee zero
   `std::sync::MutexGuard` / `RefCell` borrows cross `.await`?
3. **Cancellation Safety**: Which `tokio::select!` branches run in loops and
   are verified cancellation-safe (and will `biased;` cause starvation)?
4. **Error & Numeric Contract**: Are failures modeled as typed `Result<T, E>` +
   `?` (zero bare `.unwrap()` on external inputs), with checked/saturating
   arithmetic and `TryFrom` over truncating `as` casts?
5. **`unsafe`, Visibility & CI**: Are `unsafe` blocks minimized with
   `// SAFETY:` comments + Miri CI, default visibility `pub(crate)`, and
   `[lints.clippy]` set to deny `correctness` + selective `restriction` lints?

## 3. Stop-Until-Confirmed Output Contract

1. Flag unsafe design plans immediately: unbounded channels, sync locks held
   across `.await`, global `clippy::restriction`, undocumented `unsafe`, or
   non-cancel-safe `select!` loops.
2. Fill out the 1-page MADR ADR and EARS acceptance clauses using
   `assets/adr-template.md` at the skill root.
3. Wait for explicit confirmation (`APPROVED`) before moving to crate
   implementation.

## 4. Tokio, Clippy & `unsafe` Decision Matrix

| Decision | Recommended Default | Alternative | When Alternative Wins |
| --- | --- | --- | --- |
| **Channels** | Bounded `mpsc::channel(cap)` | `unbounded_channel` | Never for external/bursty producers |
| **Task Lifecycle** | `JoinSet<T>` structured shutdown | Detached `tokio::spawn` | Only truly process-scoped daemons with cancel token |
| **Lock Across `.await`** | Drop `std::sync::MutexGuard` first | `tokio::sync::Mutex` | Only when lock MUST span an `.await` point |
| **Blocking Work** | `spawn_blocking` (> ~100 us) | Dedicated Rayon pool | Pure CPU data-parallel slice transforms |
| **Clippy Config** | Deny `correctness` + selective `restriction` | Global `restriction` | Never (drowns real defects in noise) |
| **`unsafe` Blocks** | Minimal safe-wrapped + `// SAFETY:` + Miri | Broad `unsafe fn` | Only inside thin raw-FFI shims |
| **State Modeling** | Typestate (compile-time) / `enum` (runtime) | Boolean flag fields | Never (allows contradictory states) |
| **Errors** | `thiserror` (lib) + `anyhow` (app root) | `Box<dyn Error>` / `String` | Only trivial throwaway prototypes |
