# 01. Ownership, Borrowing & Zero-Copy Signatures

## Contents

- [1. Read-Only Borrow Signatures](#1-read-only-borrow-signatures)
- [2. Clone Discipline & Shared Handles](#2-clone-discipline--shared-handles)
- [3. Immutability & Visibility Defaults](#3-immutability--visibility-defaults)
- [4. Lifetime Clarity in Async & Struct APIs](#4-lifetime-clarity-in-async--struct-apis)
- [5. Anti-Patterns](#5-anti-patterns)
- [6. Checklist](#6-checklist)

## 1. Read-Only Borrow Signatures

Accept borrowed slices (`&[T]`, `&str`, `&Path`) rather than `&Vec<T>`,
`&String`, or `&PathBuf` on read-only function parameters. Borrowed slice types
work uniformly with heap-allocated collections, stack arrays, static literals,
and sub-slices without forcing callers to allocate.

```rust
pub(crate) fn checksum_prefix(bytes: &[u8], limit: usize) -> &[u8] {
    let end = bytes.len().min(limit);
    bytes.get(..end).unwrap_or(bytes)
}
```

For network frames, HTTP bodies, and message-bus payloads that cross task or
buffer boundaries, prefer **`bytes::Bytes`** (reference-counted immutable
slice) so splitting and cloning a frame header transfers an atomic count rather
than copying payload bytes.

## 2. Clone Discipline & Shared Handles

- Reserve `.clone()` for genuine ownership transfer across task boundaries or
  cheap reference-counted immutable handles (`Arc<T>`, `Bytes`, `Arc<str>`).
- Never insert `.clone()` inside tight loops simply to appease the borrow
  checker; re-scope the borrow, split the struct by mutability, or return an
  index/slice instead.
- Use `Cow<'_, str>` or `Cow<'_, [u8]>` when an API usually borrows unchanged
  input and allocates only on normalization or escaping paths.

## 3. Immutability & Visibility Defaults

- Default bindings to immutable (`let value = ...`). Introduce `let mut` only
  when state genuinely mutates within a small, obvious scope.
- Default modules, structs, fields, and helper functions to private or
  `pub(crate)`. Export `pub` strictly for intentional crate API surfaces to
  preserve semver freedom and shrink audit scope.
- Keep builder and DTO fields private when construction enforces invariants
  (non-empty strings, positive capacities, validated ranges).

## 4. Lifetime Clarity in Async & Struct APIs

- Prefer owned values (`String`, `Bytes`, `Arc<T>`) inside `tokio::spawn` /
  `JoinSet::spawn` tasks because spawned futures require `'static + Send`.
- Keep borrowed references (`&'a T`) inside synchronous parsers, validators,
  and short-lived helper methods where zero-copy borrowing clearly pays off.
- On Rust `1.80+`, avoid unnecessary `Pin<Box<...>>` indirection inside internal
  `pub(crate)` traits when native `async fn` in traits fits; reserve boxed
  futures for `dyn Trait` object safety.

## 5. Anti-Patterns

- `[-]` Taking `&Vec<T>` or `&String` when `&[T]` or `&str` suffices.
- `[-]` Cloning large `Vec<u8>` payloads across Tokio channels instead of
  moving ownership or passing `bytes::Bytes`.
- `[-]` Marking internal helpers `pub` indiscriminately, leaking crate
  internals into semver contracts.
- `[-]` Blind `.clone()` inside loops to silence borrow-checker diagnostics.

## 6. Checklist

- `[+]` Read-only parameters borrow `&[T]`, `&str`, or `&Path`.
- `[+]` Payload fan-out uses ownership transfer or `bytes::Bytes` / `Arc<T>`.
- `[+]` Internal items default to private or `pub(crate)`.
- `[+]` Mutable bindings (`let mut`) are minimized and tightly scoped.
