# Safety: Sanitizers, Undefined Behavior & Native Numerics

Distilled from cross-source engineering best practices and official documentation.

## Contents

- [1. Mandatory Sanitizers & Fuzzing in Native CI](#1-mandatory-sanitizers--fuzzing-in-native-ci)
- [2. UB-Free Integer & Fixed-Point Arithmetic](#2-ub-free-integer--fixed-point-arithmetic)
- [3. Shift-Width, Cast & Bit-Punning Discipline](#3-shift-width-cast--bit-punning-discipline)
- [4. Floating-Point, `-ffast-math` & Quiet-NaN Safety](#4-floating-point--ffast-math--quiet-nan-safety)
- [5. Untrusted Parsers & Memory-Safety Trade-Offs](#5-untrusted-parsers--memory-safety-trade-offs)
- [6. Anti-Patterns & Checklist](#6-anti-patterns--checklist)

## 1. Mandatory Sanitizers & Fuzzing in Native CI

Compile and execute C/C++ unit and integration tests under all three sanitizers
(plus Clang-Tidy and `-Wall -Wextra -Werror`):

- **ASan (AddressSanitizer)**: catches use-after-free (including premature
  `free` after `uv_close`), heap/stack/global buffer overflows, double frees,
  and memory leaks (LSan).
- **UBSan (UndefinedBehaviorSanitizer)**: catches signed integer overflow,
  invalid shift widths, misaligned loads, null-pointer dereferences, and strict
  aliasing violations. Run with `-fno-sanitize-recover=all` so CI fails loudly.
- **TSan (ThreadSanitizer)**: catches data races, unlocked shared-state access,
  and lock-order inversions in concurrent event loops and worker pools. Run in
  a separate CI job from ASan (they cannot be linked together).
- **`libFuzzer`**: continuously fuzz parsers, decoders, and untrusted network or
  file-format handlers with ASan + UBSan enabled.

## 2. UB-Free Integer & Fixed-Point Arithmetic

In C and C++, **signed integer overflow is undefined behavior (UB)**.
Optimizing compilers may legally assume signed overflow never occurs and **delete
post-overflow checks** such as `if (a + b < a)`.

- Perform wrapping arithmetic (such as Q15/Q31 fixed-point modular math) using
  **unsigned types** (`uint16_t`, `uint32_t`, `uint64_t`), whose modulo-2^N
  wraparound is well-defined by the standard.
- For checked (non-wrapping) arithmetic, use compiler overflow builtins
  (`__builtin_add_overflow`, `__builtin_mul_overflow`, `__builtin_sub_overflow`)
  or explicit **pre-checks** against `INT_MAX`, `INT_MIN`, or `SIZE_MAX`.
- For saturating fixed-point math, widen into a larger signed type before
  addition/multiplication, then clamp explicitly to `[min_val, max_val]` before
  narrowing back.

```cpp
// Safe unsigned wraparound add for 32-bit values (zero signed-overflow UB):
inline std::uint32_t WrappingAddU32(std::uint32_t a, std::uint32_t b) noexcept {
    return a + b;
}
```

## 3. Shift-Width, Cast & Bit-Punning Discipline

- **Left-shifting a signed integer** (negative value or overflowing the sign
  bit) is UB. Cast to the matching unsigned width **before** shifting, and guard
  shift counts strictly to `[0, bit_width - 1]`. Shifting by `>= bit_width` is UB
  even for unsigned integers.
- **Narrowing conversions (`ES.46`)**: Replace raw C-style casts such as
  `(int16_t)x` with explicit bounds checks followed by `static_cast<int16_t>(x)`.
- **Bit punning**: Use `std::memcpy` (or C++20 `std::bit_cast` where types have
  matching size and trivial copyability) instead of pointer casts
  (`*(uint32_t*)&f`) or union type punning that violate strict aliasing.

## 4. Floating-Point, `-ffast-math` & Quiet-NaN Safety

- **Avoid global `-ffast-math`** across compensated summations (`TwoSum` /
  Neumaier), range clamps, finite-value checks (`std::isfinite`), or NaN/Inf
  guards. `-ffast-math` licenses compilers to assume no NaNs or Infs exist and
  to reassociate additions, silently breaking IEEE-754 invariants.
- **Quiet-NaN preservation on `f32 -> bf16` narrowing**: A naive right-shift
  (`bits >> 16`) can drop payload bits or turn a signaling/quiet NaN into
  infinity depending on rounding logic. Explicitly detect NaN
  (`(bits & 0x7F800000u) == 0x7F800000u && (bits & 0x007FFFFFu) != 0u`) and set
  the quiet-NaN bit (`0x00400000u` in `f32` space, yielding `0x7FC0u` in `bf16`)
  before truncating/rounding finite values.
- **Canonicalize NaNs** before cross-format conversion, serialization, or
  NaN-boxing schemes so payload differences cannot trigger UB or unstable tags.

## 5. Untrusted Parsers & Memory-Safety Trade-Offs

- Do not expose raw C parsers of untrusted network packets or file formats in
  production without **ASan + UBSan + continuous fuzzing**.
- When starting a greenfield parser or protocol decoder with heavy untrusted
  exposure, evaluate whether a memory-safe language (such as Rust behind a thin
  C ABI) reduces long-term vulnerability risk.

## 6. Anti-Patterns & Checklist

- `[-]` Shipping native C/C++ libraries without ASan/UBSan/TSan CI lanes.
- `[-]` Signed wraparound or post-overflow bounds checks (`if (a + b < a)`).
- `[-]` Shifting signed values or unguarded shift counts `>= bit_width`.
- `[-]` Raw C-style narrowing casts or strict-aliasing pointer punning.
- `[-]` Global `-ffast-math` on IEEE-754-dependent code or lossy `bits >> 16` `bf16` truncation.

- [ ] ASan + UBSan (`-fno-sanitize-recover=all`) and separate TSan lanes pass in CI.
- [ ] `libFuzzer` harness covers untrusted input parsers.
- [ ] Unsigned wraparound, overflow builtins, or widening+clamp prevent signed-overflow UB.
- [ ] Shift counts are guarded inside `[0, bit_width - 1]` on unsigned operands.
- [ ] `std::memcpy` / `std::bit_cast` used for bit punning; quiet NaNs preserved on `f32 -> bf16`.
- [ ] Zero global `-ffast-math` over compensated sums or NaN/Inf guards.
