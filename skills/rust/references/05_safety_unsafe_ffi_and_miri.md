# 05. Narrow `unsafe`, Safe C FFI Encapsulation & `Miri`

## Contents

- [1. Minimal `unsafe` & `// SAFETY:` Invariants](#1-minimal-unsafe--safety-invariants)
- [2. Safe C FFI Wrapper Boundaries](#2-safe-c-ffi-wrapper-boundaries)
- [3. RAII `Drop` Wrappers for Foreign Handles](#3-raii-drop-wrappers-for-foreign-handles)
- [4. `Miri` Verification in CI](#4-miri-verification-in-ci)
- [5. Anti-Patterns](#5-anti-patterns)
- [6. Checklist](#6-checklist)

## 1. Minimal `unsafe` & `// SAFETY:` Invariants

Treat every `unsafe` block as a formal proof obligation. Keep `unsafe` as small
as possible, confined to private helpers inside a dedicated safe wrapper module
so callers interact strictly with bounds-checked safe Rust APIs.

- Place an explicit **`// SAFETY:`** comment directly above every `unsafe`
  block stating the exact precondition guaranteed by the surrounding code or
  caller (pointer validity, alignment, initialization, aliasing exclusivity,
  lifetime bound, and integer overflow checks).
- Document `# Safety` sections on every `unsafe fn` so callers know every
  invariant they must uphold.
- Prefer safe standard-library abstractions (`slice::from_ref`, `bytemuck`-style
  checked casts, `MaybeUninit` helpers, safe SIMD iterators) before reaching
  for `unsafe` or `core::mem::transmute`.

## 2. Safe C FFI Wrapper Boundaries

- Isolate all `extern "C"` declarations inside a private `sys` or `ffi`
  submodule. Never expose raw C pointers (`*mut c_void`, `*const c_char`) in
  public crate APIs.
- Validate every boundary input **before** calling into C or constructing Rust
  slices:
  - Null pointer checks (`!ptr.is_null()`).
  - Non-negative, overflow-checked lengths (`usize::try_from(len)` and upper
    bound <= `isize::MAX`).
  - UTF-8 validation (`CStr::from_ptr(p).to_str()` or `core::str::from_utf8`)
    before constructing `&str`.
- Preserve quiet-NaN semantics and exact struct layout (`#[repr(C)]`) across
  ABI boundaries.
- Never allow Rust panics to unwind across `extern "C"` callbacks; wrap entry
  points with `std::panic::catch_unwind` and translate failures to error codes.

## 3. RAII `Drop` Wrappers for Foreign Handles

Wrap every owning foreign handle in a newtype implementing `Drop` so cleanup runs
deterministically on normal return, early `?` return, and unwinding:

```rust
use core::ptr::NonNull;

pub struct ForeignHandle {
    ptr: NonNull<core::ffi::c_void>,
}

impl Drop for ForeignHandle {
    fn drop(&mut self) {
        // SAFETY: `self.ptr` was allocated by `c_create` and is released once on drop.
        unsafe {
            c_destroy(self.ptr.as_ptr());
        }
    }
}
```

(The `c_destroy` extern signature lives inside the private `sys` module; mark
`Send`/`Sync` only after verifying thread-safety guarantees of the C library.)

## 4. `Miri` Verification in CI

Run unit tests for every crate containing `unsafe` Rust under **`Miri`** in
external CI. Miri detects Undefined Behavior invisible to ordinary unit tests
and release builds:

- Stacked-borrows and tree-borrows aliasing violations.
- Reads of uninitialized memory (`MaybeUninit` misuse).
- Use-after-free, dangling pointers, and out-of-bounds pointer arithmetic.
- Misaligned references and invalid enum discriminants.
- Data races inside lock-free or `UnsafeCell` code.

When a C FFI shim cannot run inside Miri's interpreter, split pure Rust pointer/
buffer logic into testable helpers executed under Miri and test the C boundary
under ASan/UBSan in CI.

## 5. Anti-Patterns

- `[-]` `unsafe` blocks lacking adjacent `// SAFETY:` invariant comments.
- `[-]` Exposing raw owning C pointers or `extern "C"` types across public crate
  APIs.
- `[-]` Calling `slice::from_raw_parts` on unvalidated external pointers or
  unbounded lengths.
- `[-]` Unwinding Rust panics across `extern "C"` boundaries.
- `[-]` Shipping custom unsafe data structures or allocators without Miri CI.

## 6. Checklist

- `[+]` Every `unsafe` block is minimized and paired with `// SAFETY:`.
- `[+]` `extern "C"` declarations stay private inside `sys`/FFI modules.
- `[+]` Null pointers, lengths, UTF-8 boundaries, and quiet NaNs validated at
  FFI edges; panics caught before crossing `extern "C"`.
- `[+]` Foreign handles wrapped in `Drop` RAII types.
- `[+]` `Miri` lane runs green in external CI for crates containing `unsafe`.
