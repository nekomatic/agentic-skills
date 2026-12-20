# Numeric Formats, Hardware Arithmetic & Precision Engineering

| Field | Value |
| --- | --- |
| **Domain** | `hardware-arithmetic` (Subject B, `INV-018` Slice 1) |
| **Target Scope** | Hardware-agnostic (`f64`, `f32`, `tf32`, `f16`, `bf16`, `FP8`, `FP6`, `MXFP4`, `int8`/`int4`, `Q`-format fixed-point, complex, rational, `Double-Double`, `Posit`) across CPU, GPU, NPU, TPU, and MCU |
| **Side** | Shared (Compilers / Kernels / AI Runtimes / Audio DSP / Multi-Language SDKs) |
| **Stage 4 Skills** | Deferred (knowledge & examples only per multi-subject policy) |
| **Justification Rubric** | [methodology.md](../../methodology.md) (5-Pillar Rubric) |
| **Primary Evidence** | `INV-018/01` (`P01`--`P14`) |

---

## 1. Context & When to Apply

Choosing a numeric representation determines memory bandwidth, silicon throughput, numerical stability, and cross-vendor ABI correctness. This document distills **`INV-018` Slice 1 (`P01`--`P14`)** into actionable rules for:

- **Compiler, IR, and tensor-runtime authors** lowering floating-point semantics, FMA constant folders, and block-scaled formats (`LLVM APFloat`, `SoftFloat`, `CUTLASS`, `microxcaling`).
- **Systems and DSP engineers** implementing deterministic `Q15`/`Q16.16`/`Q31` fixed-point arithmetic without C/C++ undefined behavior or silent wrap discontinuities (`libfixmath`).
- **AI/ML quantization and kernel engineers** selecting `bf16` vs `f16`, `FP8` variants (`E4M3FN`, `E5M2`, `FNUZ`), `OCP MX` (`UE8M0`), and sub-byte (`int4`/`fp4`) layouts.

**License hygiene**: All code snippets below are minimal, original, license-clean illustrations. Zero verbatim blocks are copied from upstream repositories; exact repo attributions refer to static inspection SHAs recorded in `INV-018/01`.

---

## 2. Decision & Justification Matrix (`[+]` vs. `[ ]` vs. `[-]`)

| ID | Status | Pattern / Decision | Primary Evidence | 5-Pillar Summary (Correctness / Sec / Perf / Maint / Ops) |
| --- | --- | --- | --- | --- |
| `BP-01` | `[+]` | Explicit `FP8` variant descriptors (`E4M3FN`, `E5M2`, `FNUZ`) + `satfinite` conversion | `P05` (`llvm/APFloat.h`, `cutlass/float8.h`) | Prevents silent `2x` bias/NaN ABI bugs; avoids `Inf`-less overflow-to-`NaN` poisoning |
| `BP-02` | `[+]` | Branchless `RNE` + quiet-`NaN` payload preservation on `f32 -> bf16` | `P04` (`cutlass/bfloat16.h`, `softfloat/f32_to_bf16.c`) | Eliminates `-0.5 ULP` truncation bias and prevents low-payload `NaN -> +Inf` corruption |
| `BP-03` | `[+]` | Von Neumann `round_odd` intermediate for narrow software/compiler FMA | `P02` (`softfloat/bf16_mulAdd.c`) | Mathematically removes double-rounding (`<= 0.5 ULP`); zero runtime overhead in hardware FMA |
| `BP-04` | `[+]` | Unsigned-cast overflow detection, saturation & symmetric `-0.5 ULP` rounding in fixed-point | `P08`, `P10` (`libfixmath/fix16.c`) | Eliminates C/C++ signed-overflow UB, prevents wrap glitches, preserves `mul(-a, b) == -mul(a, b)` |
| `BP-05` | `[+]` | Remainder-tested float-to-fixed conversion (`double` promotion for `>= 2^24`) | `P11` (`libfixmath/fix16.h`) | Fixes `+0.5f` corruption on `0.49999997f` and exact odd integers in `[2^23, 2^24)` |
| `BP-06` | `[+]` | Algebraic cancellation fixes, Neumaier sum, Smith-scaled complex div & `Planar` layout | `P03`, `P12` (`cutlass/complex.h`, `array_planar_complex.h`) | Eliminates catastrophic cancellation and `c^2 + d^2` overflow; unlocks real Tensor Core GEMMs |
| `CP-01` | `[ ]` | Scoped per-thread `DAZ`/`FTZ` `DenormalMode` (`PreserveSign` vs `PositiveZero`) | `P01` (`llvm/FloatingPointMode.h`, `softfloat`) | Prevents denormal stalls in DSP/shaders; breaks `x - y == 0` and tiny gradients if enabled globally |
| `CP-02` | `[ ]` | OCP Microscaling (`MX`) `k=32` `UE8M0` + `NaN`-free `MXFP4`/`FP6` blocks | `P06` (`microxcaling/mx_ops.py`, `cutlass/float_subbyte.h`) | `4.25--6.25` bits/elem with `f32`-class range; watch `floor(log2)` clipping and `NVFP4` differences |
| `CP-03` | `[ ]` | Inline-64b `DynamicAPInt` + pre-canceled fixed-width rationals (`gcd` before `mul`) | `P13` (`llvm/DynamicAPInt.h`, `APInt.h`) | Near-native `i64` fast-path with exact overflow spill; avoid on warp-divergent GPUs |
| `CP-04` | `[ ]` | `Double-Double` / `Float-Float` pairs vs `Posit<N, es>` accelerators | `P14` (`llvm/APFloat.h`, Gustafson 2017) | `106b` (or `48b` on `f32`-only GPU) without `binary128`; Posits stay niche due to serial `CLZ` |
| `AP-01` | `[-]` | Compiling compensated sums / `TwoSum` under `-ffast-math` or ignoring `x87` spills | `P03` (`llvm/MathExtras.h`, Goldberg 1991) | Reassociation folds `(sum - (sum + x)) + x` to `0.0`; `x87` 80-bit drift causes non-determinism |
| `AP-02` | `[-]` | Non-atomic sub-byte proxy RMW (`arr[i] = val`) & raw `E4M3FN`/`FNUZ` buffer mixing | `P05`, `P07` (`cutlass/array_subbyte.h`, `integer_subbyte.h`) | Adjacent nibble threads race and corrupt storage words; `0x80` becomes `NaN` across vendors |
| `AP-03` | `[-]` | In-band fixed-point sentinel collision (`0x80000000 == fix16_minimum`) | `P09` (`libfixmath/fix16.h`, `fix16.c`) | Valid `-32768.0` / `-1.0` results falsely trigger `overflow` and lose sign information |
| `AP-04` | `[-]` | Truncating `/` + `%` rational rounding (`rem > den / 2`) & naive `c^2 + d^2` complex div | `P12`, `P13` (`mlir/Fraction.h` L136--L139, `cutlass/complex.h`) | Static bugs: `-3/4` rounds to `0`, `1/2` rounds to `0`; `300_f16` complex div overflows to `(0, 0)` |

---

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### `[+]` BP-01: Explicit `FP8` Variant Descriptors & `satfinite` Quantization (`P05`)

- **Why Best Practice**: `llvm::APFloatBase::Semantics` defines **seven distinct 8-bit float encodings**. Never label a tensor, wire header, or IR node simply `"fp8"`:
  - `f8E5M2` (`1/5/2`, bias `15`, has `Inf`, max `57344`): backward gradients.
  - `f8E4M3FN` (`1/4/3`, bias `7`, **no `Inf`**, `NaN = 0x7F/0xFF`, max `448`): forward weights/activations on OCP/NVIDIA `SM89+`.
  - `f8E4M3FNUZ` / `f8E5M2FNUZ` (bias `8`/`16`, **no `Inf`, no `-0`**, `NaN = 0x80`): AMD CDNA3 `MI300`.
  Because `E4M3FN` lacks `Infinity`, standard IEEE rounding maps `480.0f` straight to **`NaN`**, poisoning entire GEMM tiles. Always quantize with **`round_to_nearest_satfinite`** (clamping finite overflows to `+-max_finite` while propagating real input `NaN`s) and accumulate in **`f32`**.
- **Why Not Alternatives**: Untyped `uint8_t` blobs allow silent cross-vendor ABI mismatches (`2x` scale error and `-0.0 -> NaN` on `MI300`).

```cpp
// Original minimal descriptor enforcing explicit FP8 semantics + satfinite range cap
enum class Fp8Kind { E5M2, E4M3FN, E4M3FNUZ, E5M2FNUZ };

constexpr float fp8_max_finite(Fp8Kind kind) noexcept {
    switch (kind) {
        case Fp8Kind::E5M2:     return 57344.0f;
        case Fp8Kind::E4M3FN:   return 448.0f;
        case Fp8Kind::E4M3FNUZ: return 240.0f;
        case Fp8Kind::E5M2FNUZ: return 57344.0f;
    }
    return 0.0f;
}
// Caller clamps finite inputs to [-max, +max] before rounding; preserves true input NaN.
```

### `[+]` BP-02: Branchless `RNE` + Quiet-`NaN` Preservation on `f32 -> bf16` (`P04`)

- **Why Best Practice**: `bf16` retains the full `f32` 8-bit exponent (`[1.18e-38, 3.39e+38]`) with `7` explicit mantissa bits (`eps = 7.81e-3`; `256.0 + 1.0 == 256.0`), eliminating loss-scaling for LLM/training workloads. In contrast, `f16` offers `3` extra mantissa bits (`~18 dB` better SNR) for vision/audio/mobile inference. On targets lacking native `cvt.rn.bf16.f32`, use branchless Round-to-Nearest-Ties-to-Even (`+ 0x7FFFu + lsb`) **and** set bit `0x00400000u` on non-zero `NaN` payloads so low-bit `NaN`s never truncate to `+Inf` (`0x7F80`).
- **Why Not Alternatives**: Naive `uint16_t(bits >> 16)` introduces systematic `-0.5 ULP` magnitude shrinkage and corrupts `0x7F800001` into finite-looking `+Inf`.

```cpp
// Original minimal branchless f32 -> bf16 RNE conversion with quiet-NaN preservation
#include <bit>
#include <cstdint>

constexpr uint16_t f32_to_bf16_rne(float x) noexcept {
    uint32_t bits = std::bit_cast<uint32_t>(x);
    if ((bits & 0x7F800000u) == 0x7F800000u) {
        return (bits & 0x007FFFFFu) != 0u
            ? static_cast<uint16_t>((bits | 0x00400000u) >> 16) // Keep NaN quiet
            : static_cast<uint16_t>(bits >> 16);                // Preserve +/-Inf
    }
    uint32_t lsb = (bits >> 16) & 1u;
    return static_cast<uint16_t>((bits + 0x7FFFu + lsb) >> 16);
}
```

### `[+]` BP-03: Von Neumann `round_odd` Intermediate for Narrow FMA (`P02`)

- **Why Best Practice**: When emulating or constant-folding narrow `FMA(a, b, c)` (e.g., `bf16`/`f16`) in a wider type (`f32`/`f64`), naive intermediate `RNE` addition suffers **double rounding** when exponents differ widely (an inexact value just below a tie rounds up onto the exact tie, then rounds up again during narrowing). Applying **round-to-odd** (`LSB |= 1` whenever truncated bits are non-zero) on the wide addition guarantees exact single-rounding (`<= 0.5 ULP`) whenever $p_{\text{wide}} \ge p_{\text{narrow}} + 2$. Exception: on exact opposite-sign cancellation (`prod + c == 0`), preserve the caller's original rounding mode so the sign of zero matches IEEE-754 (`TowardNegative -> -0.0`, else `+0.0`).
- **Why Not Alternatives**: Naive `(bf16)((double)a * b + c)` fails corner-case IEEE-754 conformance vectors in compilers and reference models.

### `[+]` BP-04: Unsigned-Cast Fixed-Point Ops, Saturation & Symmetric Rounding (`P08`, `P10`)

- **Why Best Practice**: Signed integer overflow in C/C++ is **Undefined Behavior (UB)**; optimizing compilers delete naive post-add checks. Cast operands to unsigned (`uint32_t`) or use compiler overflow builtins (`__builtin_add_overflow`, C# `checked`, Rust `.saturating_add()`). In audio DSP, control loops, and quantized activations, **saturate** instead of wrapping to avoid full-scale step discontinuities. For `Qm.f` multiplication:
  1. Size intermediates to `2N` bits (`Q16.16 * Q16.16 -> Q32.32`, plus `ceil(log2(K))` accumulator guard bits for `K`-tap FIR/GEMM sums).
  2. Adjust negative products (`if (prod < 0) prod--;`) before arithmetic `>> F` + round-bit add so `-0.5 ULP` rounds symmetrically away from zero (`mul(-a, b) == -mul(a, b)`), preventing DC bias limit cycles.
  3. On `32-bit`-only MCUs without `64b` multiply, sum cross-term low halves `(AD_lo + CB_lo)` in a `32b` unsigned register to capture the **17th carry bit**.
  4. Guard `Q1.15`/`Q1.31` corner **`-1.0 * -1.0`** (`0x8000 * 0x8000`), which overflows `+1.0` and must saturate to `0x7FFF` (like ARM `SQDMULH` / x86 `_mm_mulhrs_epi16`).

```c
/* Original minimal UB-free saturating Q16.16 add using unsigned wraparound */
#include <stdint.h>

static inline int32_t q16_add_sat(int32_t a, int32_t b) {
    uint32_t ua = (uint32_t)a, ub = (uint32_t)b;
    uint32_t sum = ua + ub; /* Defined modulo 2^32 */
    if (!((ua ^ ub) & 0x80000000u) && ((ua ^ sum) & 0x80000000u)) {
        return (a < 0) ? INT32_MIN : INT32_MAX;
    }
    return (int32_t)sum;
}
```

### `[+]` BP-05: Remainder-Tested Float-to-Fixed Conversion (`P11`)

- **Why Best Practice**: Adding `+ 0.5f` directly to `temp = x * 2^F` breaks on **`0.49999997f`** (rounds to `1.0f`) and on **exact odd integers in `[2^23, 2^24)`** (where `1 ULP == 1.0f`, so `odd + 0.5f` ties-to-even upward by `+1`). Instead, clamp `temp` to `[min, max]` *first* (avoiding C/C++ float-to-int UB), truncate to integer, extract the exact Sterbenz remainder `rem = temp - (double)res`, and round on `rem >= 0.5` / `<= -0.5`. Promote `x` to **`double`** before scaling whenever `|x * 2^F| >= 2^24` (e.g., `|x| >= 256.0` for `Q16.16`).
- **Why Not Alternatives**: Textbook `(int32_t)(x * scale + (x >= 0 ? 0.5f : -0.5f))` silently introduces `1-LSB` bias across large exact integer inputs.

### `[+]` BP-06: Stable Cancellation Fixes, Smith Complex Div & Planar Layout (`P03`, `P12`)

- **Why Best Practice**:
  - **Eliminate cancellation**: Rewrite `sqrt(x^2 + 1) - x` as `1 / (sqrt(fma(x, x, 1)) + x)`, compute variance via Welford's online update, and use **Neumaier compensated summation** (handling `|x| > |sum|`) to cut $O(N \varepsilon)$ error to $O(\varepsilon) + O(N \varepsilon^2)$.
  - **Complex multiply/divide**: Prefer `4-mul` FMA (`<= 1.5 ULP`) when conditioning matters; reserve Gauss's `3-mul` (`1.33x` Tensor Core speedup) strictly for high-headroom inputs where $|a| \gg |b|$ cancellation is bounded. Always divide via **Smith's (1962) ratio scaling** (`r = d/c` when `|c| >= |d|`) so intermediate squares never overflow `f16`/`f64`.
  - **Memory layout**: Use **Planar (`SoA`)** (`real[]`, `imag[]`) for real Tensor Core / AMX / TPU GEMMs; use **Interleaved (`AoS`)** with native `FCMLA`/`VFCMADD` for 1D FFT/DSP streams.

```cpp
// Original minimal C++20 Smith-scaled complex division (no c^2 + d^2 overflow)
#include <cmath>
#include <utility>

template <typename T>
constexpr std::pair<T, T> cdiv_smith(T a, T b, T c, T d) noexcept {
    if (std::abs(c) >= std::abs(d)) {
        T r = d / c;                 // |r| <= 1
        T den = std::fma(d, r, c);
        return {std::fma(b, r, a) / den, std::fma(-a, r, b) / den};
    }
    T r = c / d;                     // |r| < 1
    T den = std::fma(c, r, d);
    return {std::fma(a, r, b) / den, std::fma(b, r, -a) / den};
}
```

### `[ ]` CP-01: Scoped Per-Thread `DAZ`/`FTZ` `DenormalMode` (`P01`)

- **Apply Only When**: Bounded audio IIR/reverb DSP threads or GPU pixel shaders where gradual-underflow silence tails trigger microcode traps (`50--150+` cycles on legacy x86 or power-constrained cores).
- **Do NOT Apply When**: General application code, scientific solvers relying on `(x - y == 0) <=> (x == y)`, or `f16` gradient updates (`min_norm = 6.10e-5`).
- **Why Conditional**: Hardware separates **Input (`DAZ`)** from **Output (`FTZ`)**, diverges on zero sign (`PreserveSign` on x86/ARM vs `PositiveZero` on some GPUs/DSPs, breaking `copysign`), and differs on tininess (`beforeRounding` x86/RISC-V vs `afterRounding` ARM64/MIPS). Model `(Output, Input)` explicitly in compiler IR and scope runtime control-word changes strictly with an RAII guard that restores prior state on scope exit.

### `[ ]` CP-02: OCP Microscaling (`MX`) `k=32` `UE8M0` + `MXFP4`/`FP6` (`P06`)

- **Apply Only When**: Bandwidth-bound LLM/matrix inference or training on `MX`-capable silicon (NVIDIA Blackwell `SM100+`, AMD CDNA4, emerging edge NPUs) targeting `4.25--6.25` effective bits/element.
- **Do NOT Apply When**: Small non-aligned vectors or bit-exact `FP32` parity workloads lacking `k=32` inner `K`-axis reduction alignment.
- **Why Conditional**: Pairing `32` narrow elements (`E2M1FN` or `E3M2FN`/`E2M3FN`, zero element-level `Inf`/`NaN`) with one unsigned power-of-two **`UE8M0`** scale (`bias = 127`, `0xFF = NaN`, no zero/`Inf`) unlocks full `f32`-class range per block. Watch two gotchas: (1) `floor(log2(max_abs)) - emax` can push values in `[max_norm, 2 * max_norm)` past `max_norm` (e.g., `7.0 > 6.0` for `E2M1`) unless aligned to OCP MX v1.0 Section 6.3 saturation rules; (2) vendor formats differ (e.g., NVIDIA `NVFP4` uses `k=16` with `E4M3` fine scales).

### `[ ]` CP-03: Inline-64b `DynamicAPInt` + Pre-Canceled Fixed-Width Rationals (`P13`)

- **Apply Only When**: CPU-side polyhedral compilers, symbolic algebra, CAD geometry, or financial ledgers requiring exact zero-rounding arithmetic where `>99%` of values fit in `64` bits.
- **Do NOT Apply When**: GPU/SIMD warps where branchy binary Stein `gcd` causes severe lane divergence, or hard-real-time MCU loops prohibiting heap spill.
- **Why Conditional**: Unioning `int64_t` inline with an overflow-promoted multi-word limb buffer eliminates `10--50x` heap allocation overhead while guaranteeing mathematical exactness. For fixed-width `Rational<int64_t>`, pre-cancel `g = gcd(b, d)` before addition and `gcd(|a|, d)`, `gcd(|c|, b)` before multiplication so intermediates do not overflow at `32-bit` operands.

### `[ ]` CP-04: `Double-Double` / `Float-Float` Pairs vs `Posit<N, es>` (`P14`)

- **Apply Only When**: You need `~106b` precision on CPUs/HPC GPUs lacking hardware `binary128` (`Double-Double`, `4--8x` `f64` speed) or `~48b` precision on `f32`-only consumer GPUs/TPUs (`Float-Float`), or custom FPGA/RISC-V softcores with a hardware `quire` (`Posit`).
- **Do NOT Apply When**: Targeting commercial GPU/NPU/TPU tensor cores with `Posits` (variable-length `regime` decoding forces serial `CLZ` + barrel-shifting per lane, hurting clock/power compared to fixed-field `OCP MX` / `bf16` / `FP8`).
- **Why Conditional**: `(Hi, Lo)` pairs inherit the base exponent range (`f64`: `~10^308`, not `binary128`'s `10^4932`), are non-adjacent (allowing `1.0 + 2^-1074` exactness), and lose `Lo` precision below `2^-969`.

---

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### `[-]` AP-01: `-ffast-math` on Compensated Sums & Unpinned `x87` Spills (`P03`)

- **What It Looks Like**: Enabling `-ffast-math` / `-fassociative-math` globally on Kahan, Neumaier, or Dekker `TwoSum` kernels, or relying on legacy 32-bit `x87` 80-bit registers for cross-platform bit-reproducibility.
- **Why It Is a Bad Practice**: Reassociation algebraically collapses `(sum - (sum + x)) + x` directly to **`0.0`**, silently destroying all error compensation. Legacy `x87` 80-bit register spills cause unpredictable double-rounding and `x == x` divergence (LLVM forces spills via `volatile float` `stack_float_t` in `MathExtras.h`).
- **Replace With**: Compile compensated/EFT kernels with strict IEEE-754 semantics (`#pragma STDC FP_CONTRACT OFF`, no `-fassociative-math`) and target SSE2/AVX/ARM64 fixed-width registers.

### `[-]` AP-02: Non-Atomic Sub-Byte Proxy RMW & Raw `E4M3FN`/`FNUZ` Mixing (`P05`, `P07`)

- **What It Looks Like**: Concurrent threads writing adjacent `int4`/`fp4` elements via proxy indexers (`arr[0] = a; arr[1] = b;` performing `*ptr_ = (*ptr_ & mask) | shifted`), writing into uninitialized packed storage, or feeding raw `E4M3FN` checkpoint bytes into AMD `MI300` `E4M3FNUZ` kernels.
- **Why It Is a Bad Practice**: Byte/word-level read-modify-write races silently overwrite neighboring nibbles (`cutlass/array_subbyte.h` L133--L137) and read indeterminate bits on uninitialized stack buffers. Meanwhile, raw `E4M3FN` -> `E4M3FNUZ` reinterpretation shifts values by `2x` (bias `7` vs `8`) and turns every `-0.0` (`0x80`) into **`NaN`**.
- **Replace With**: Load/pack/store sub-byte data in whole `32b`/`128b` word multiples owned by a single thread/lane (planar `4b + 2b` slices for `FP6`), and validate/re-quantize explicit `Fp8Kind` metadata on checkpoint load.

### `[-]` AP-03: In-Band Fixed-Point Sentinel Collision (`0x80000000 == fix16_minimum`) (`P09`)

- **What It Looks Like**: Defining both minimum valid value (`-2^(N-1)`) and arithmetic overflow error as `0x80000000` (static finding in `PetteriAimonen/libfixmath @ eb9220c`, `fix16.h` L47--L48).
- **Why It Is a Bad Practice**: Valid computations (`-32768.0 + 0.0`, `-32768.0 * 1.0`) produce `0x80000000`, causing every `if (res == fix16_overflow)` caller to falsely report failure and erasing whether overflow was positive or negative.
- **Replace With**: Return out-of-band `{value, bool overflow}`, saturate internally using carry/sign flags before returning, or restrict valid range symmetrically to `[-0x7FFFFFFF, +0x7FFFFFFF]` so `0x80000000` is exclusively invalid.

### `[-]` AP-04: Truncating Rational Rounding & Naive `c^2 + d^2` Complex Division (`P12`, `P13`)

- **What It Looks Like**: Rounding `p/q` via `(num / den) + (rem > den / 2)` (static bug in `llvm/llvm-project @ 5055d89`, `mlir/include/mlir/Analysis/Presburger/Fraction.h` L136--L139) or dividing complex numbers via `(ac + bd) / (c*c + d*d)` (`cutlass/complex.h` L245).
- **Why It Is a Bad Practice**: C/C++ `/` truncates toward zero: for `-3/4`, `rem = -3 <= 2`, returning **`0` instead of `-1`**; for positive `1/2`, `1 > 1` is `false`, returning **`0`**. Naive `c*c + d*d` overflows at `> 256` in `f16` (yielding `(0, 0)` for `(300, 300) / (300, 300)`) and underflows below `1e-160` in `f64` (yielding `(NaN, NaN)`).
- **Replace With**: Compare **`2 * abs(rem)` against `den`** with explicit tie-breaking and `sign(num)` offset for rationals; use **Smith's scaled division** (`BP-06`) for complex numbers.

---

## 5. Production Hardening & Review Checklist

- [ ] Every `FP8` tensor, ABI contract, and IR node specifies exact variant (`E4M3FN` / `E5M2` / `E4M3FNUZ` / `E5M2FNUZ`) and clamps via `satfinite` with `f32` accumulation (`BP-01`).
- [ ] Software `f32 -> bf16` casts use `RNE` + quiet-`NaN` bit (`0x00400000u`), never bare `>> 16` (`BP-02`).
- [ ] Compiler constant-folders and software narrow FMAs use `round_odd` on wide intermediates (`BP-03`).
- [ ] Fixed-point ops use UB-free unsigned/checked overflow, saturate on DSP/control paths, guard `Q1.15`/`Q1.31` `-1 * -1`, and apply symmetric `-0.5 ULP` rounding (`BP-04`, `AP-03`).
- [ ] Float-to-fixed conversions use Sterbenz remainder checks and `double` promotion above `2^24`, never `+ 0.5f` (`BP-05`).
- [ ] Compensated sums / `TwoSum` kernels disable `-ffast-math` / reassociation; complex division uses Smith scaling; sub-byte writes are whole-word owned (`BP-06`, `AP-01`, `AP-02`, `AP-04`).
- [ ] Downstream handoff verified:
  - **Subject A** (compilers/IR): explicit `DenormalMode(Output, Input)`, `round_odd` folding, `2*|rem| vs den` rational rounding.
  - **Subject C** (F#/JVM/C/C++/Rust/Python): checked/saturating ints, no `0x80000000` sentinel collision, thread-safe sub-byte views.
  - **Subject D** (AI/ML hosting): `f32` Tensor Core accumulators, `k=32` `UE8M0` alignment, `E4M3FN` vs `FNUZ` validation.
  - **Subject E** (audio DSP): RAII-scoped `FTZ`/`DAZ` (`PreserveSign`), saturating `Q15`/`Q31` biquads, zero wrap glitches.

---

## 6. Source Citations

- Justification rubric: [methodology.md](../../methodology.md)
- Primary static research (`P01`--`P14`): `INV-018/01`
  - `llvm/llvm-project @ 5055d89` (Apache-2.0 WITH LLVM-exception)
  - `ucb-bar/berkeley-softfloat-3 @ c7108fe` (BSD-3-Clause)
  - `microsoft/microxcaling @ 7bc4195` (MIT)
  - `NVIDIA/cutlass @ e85fea6` (BSD-3-Clause)
  - `PetteriAimonen/libfixmath @ eb9220c` (MIT)
- Authoritative specs: IEEE Std 754-2019, OCP Microscaling Formats (MX) v1.0, Micikevicius et al. (2022, `arXiv:2209.05433`), Noune et al. (2022, `arXiv:2206.02915`), Goldberg (1991), Smith (1962), Gustafson & Yonemoto (2017).
