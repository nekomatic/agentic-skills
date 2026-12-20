# 01. Engineering Style Rules & Conventions

Normative RFC 2119 engineering style rules for production Rust (`1.80+`,
edition `2021+`) libraries, Tokio async services, and FFI crates.

## Contents

- [1. Normative Rules (RFC 2119)](#1-normative-rules-rfc-2119)
- [2. Positive Replacement Table](#2-positive-replacement-table)
- [3. Formatting & Naming Defaults](#3-formatting--naming-defaults)
- [4. Scope Boundaries](#4-scope-boundaries)
- [5. Checklist](#5-checklist)

## 1. Normative Rules (RFC 2119)

1. **Tokio async hygiene**: Services **MUST** use bounded
   `tokio::sync::mpsc::channel(cap)`, `JoinSet<T>` for structured child tasks,
   and `spawn_blocking` for CPU/sync I/O work. Every `tokio::select!` **MUST**
   document cancellation safety and `biased;` starvation risk.
2. **Async locks**: Code **MUST NOT** hold `std::sync::MutexGuard`,
   `RwLock*Guard`, or `RefCell` borrows across `.await`
   (`clippy::await_holding_lock`). Release synchronous guards before awaiting
   or use an async-aware primitive when justified.
3. **Tiered Clippy governance**: Crates **MUST** deny `clippy::correctness` and
   opt into selective `restriction` lints (`unwrap_used`, `expect_used`,
   `as_conversions`, `float_cmp`, `cast_possible_truncation`, `cast_sign_loss`,
   `await_holding_lock`). Crates **MUST NOT** enable the entire
   `clippy::restriction` group globally.
4. **Zero-copy & visibility**: Functions **SHOULD** borrow `&[T]`, `&str`, or
   pass `bytes::Bytes` over redundant clones. Bindings **SHOULD** default to
   immutable and items **SHOULD** default to private or `pub(crate)`.
5. **Errors, numerics & `unsafe`**: Production code **MUST NOT** rely on bare
   `.unwrap()` or unchecked lossy `as` casts on untrusted inputs. `unsafe`
   blocks **MUST** stay minimal inside safe wrappers with adjacent `// SAFETY:`
   invariants and preserve quiet-NaN semantics across FFI.

## 2. Positive Replacement Table

| Use This (Preferred Rust Idiom) | Instead Of (Unsafe / Fragile Form) |
| --- | --- |
| Bounded `mpsc::channel(cap)` + `JoinSet` + `spawn_blocking` | Unbounded channel / orphaned `tokio::spawn` / blocking async worker |
| Async mutex or `drop(guard)` before `.await` | Holding `std::sync::MutexGuard` or `RefCell` across `.await` |
| `clippy::correctness = "deny"` + selective `restriction` lints | Enabling entire `clippy::restriction` group globally |
| Minimal documented `unsafe` block + `TryFrom` / checked math | Ambient `unsafe` / lossy `as` cast / unchecked `unwrap` |
| `&[T]` / `bytes::Bytes` / `pub(crate)` defaults | Redundant `.clone()` / leaked `pub` internals |
| Typestate or exhaustive `enum` | Boolean flag combinations (`is_open`, `is_closed`) |

## 3. Formatting & Naming Defaults

- Use standard `rustfmt` formatting across the workspace; keep line widths
  consistent and avoid manual alignment hacks.
- Follow Rust API Guidelines naming: `snake_case` functions/modules,
  `UpperCamelCase` types/traits/variants, `SCREAMING_SNAKE_CASE` constants,
  `try_*` for fallible conversions/constructors, `into_*` for consuming
  conversions, and `as_*` for cheap borrowed views.
- Prefer `#[expect(clippy::lint_name, reason = "...")]` (Rust `1.81+`) or
  narrowly scoped `#[allow(..., reason = "...")]` over crate-wide suppressions.

## 4. Scope Boundaries

- Keep C/C++ `libuv` and `Abseil` style rules outside this skill.
- Defer Python `pydantic` / `ruff` / `asyncio` conventions to Python engineering
  guidance.
- Defer JVM `record` / Virtual Threads / `Ktor` conventions to JVM engineering
  guidance.

## 5. Checklist

- `[+]` Bounded `mpsc`, `JoinSet`, and `spawn_blocking` used consistently.
- `[+]` Zero `std::sync::MutexGuard` or `RefCell` borrows cross `.await`.
- `[+]` `tokio::select!` blocks carry cancellation-safety notes.
- `[+]` Tiered `[lints.clippy]` denies `correctness` with selective
  `restriction` lints only.
- `[+]` Minimal documented `unsafe`, checked casts, and `pub(crate)` defaults.
