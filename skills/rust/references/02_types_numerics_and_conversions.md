# 02. Checked Numerics, Narrowing Conversions & Float Safety

## Contents

- [1. Checked, Saturating & Wrapping Integer Math](#1-checked-saturating--wrapping-integer-math)
- [2. Replacing Lossy `as` Casts with `TryFrom`](#2-replacing-lossy-as-casts-with-tryfrom)
- [3. Float Comparisons & Precision Boundaries](#3-float-comparisons--precision-boundaries)
- [4. Quiet-NaN Preservation & Canonicalization](#4-quiet-nan-preservation--canonicalization)
- [5. Anti-Patterns](#5-anti-patterns)
- [6. Checklist](#6-checklist)

## 1. Checked, Saturating & Wrapping Integer Math

In Rust, standard integer arithmetic panics on overflow in debug builds and
wraps silently in release builds. That divergence hides bugs until production.
Make overflow policy explicit on every boundary, counter, byte-offset, or
financial calculation:

- **`.checked_add` / `.checked_sub` / `.checked_mul` / `.checked_div`**:
  Returns `Option<T>`. Use for size calculations, buffer offsets, indices, and
  untrusted inputs where overflow is an error.
- **`.saturating_add` / `.saturating_sub`**: Clamps at `T::MIN` / `T::MAX`. Use
  for timeouts, retry counters, audio/DSP gain bounds, and metrics where
  clamping is safer than erroring.
- **`.wrapping_add` / `.wrapping_mul`**: Explicit modular wraparound. Reserve
  for hash functions, PRNGs, ring buffers with power-of-two masks, and checksums.

## 2. Replacing Lossy `as` Casts with `TryFrom`

The `as` keyword silently truncates high bits, flips signs between signed and
unsigned integers, and rounds floats unexpectedly. Enable
`clippy::as_conversions`, `clippy::cast_possible_truncation`, and
`clippy::cast_sign_loss`, and replace `as` with explicit conversions:

- **Lossless widening**: `u32::from(small_u16)` or `i64::from(val_i32)`
  (guaranteed lossless at compile time).
- **Fallible narrowing or sign change**: `u16::try_from(raw_port)?` or
  `usize::try_from(len_i64)?` (forces error handling when out of range).
- **Bit reinterpretation**: `f32::to_bits` / `f32::from_bits` instead of raw
  pointer casts or `transmute`.

```rust
use core::convert::TryFrom;

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub(crate) struct BoundedPort(u16);

impl TryFrom<u64> for BoundedPort {
    type Error = PortError;

    fn try_from(value: u64) -> Result<Self, Self::Error> {
        let port = u16::try_from(value).map_err(|_| PortError::OutOfRange(value))?;
        if port == 0 {
            return Err(PortError::ReservedZero);
        }
        Ok(Self(port))
    }
}
```

## 3. Float Comparisons & Precision Boundaries

- Never compare floating-point values with exact `==` (`clippy::float_cmp`).
  Use explicit domain tolerances: `(lhs - rhs).abs() <= epsilon`, or ULP-based
  comparisons when values span multiple orders of magnitude.
- For exact currency, ledger, or fixed-scale measurements, store integer minor
  units (e.g., `i64` cents/nanos) or a dedicated fixed-point/decimal type rather
  than IEEE-754 binary floats.
- Guard `f64`/`f32` inputs parsed from external sources with `.is_finite()`
  before feeding them into downstream math, timers, or sorting routines.

## 4. Quiet-NaN Preservation & Canonicalization

- On narrowing float conversions (for example `f32` to `bf16` or `f16`) and FFI
  boundaries, preserve **quiet NaN** semantics rather than silently turning NaNs
  into zero or signaling faults.
- Canonicalize NaN bit patterns (`if x.is_nan() { f32::NAN } else { x }`)
  before hashing, binary serialization, or cross-format storage so distinct
  NaN payloads cannot produce divergent keys or checksums.
- Use `f64::total_cmp` / `f32::total_cmp` when a deterministic total order is
  required for sorting slices that may contain `-0.0` or `NaN`.

## 5. Anti-Patterns

- `[-]` Relying on unchecked `+` / `*` for untrusted length or offset math.
- `[-]` Using `as u32` / `as usize` / `as i32` for narrowing or signedness
  changes without range validation.
- `[-]` Exact float equality (`x == 0.0`, `ratio == 1.0`) under rounding noise.
- `[-]` Dropping or distorting quiet NaNs across FFI or narrowing float casts.

## 6. Checklist

- `[+]` Boundary arithmetic uses `.checked_*`, `.saturating_*`, or explicit
  `.wrapping_*`.
- `[+]` Lossless widening uses `From`; narrowing/sign conversions use `TryFrom`.
- `[+]` Float comparisons use explicit tolerances or `total_cmp`; external
  floats checked with `.is_finite()`.
- `[+]` Quiet NaNs preserved across FFI and canonicalized before hashing or
  serialization.
