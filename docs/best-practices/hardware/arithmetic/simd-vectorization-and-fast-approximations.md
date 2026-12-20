# SIMD Vectorization & Fast Hardware Approximations

- **Domain**: `hardware-arithmetic` (Subject B -- Deferred for Stage 4 skills; foundational reference feeding Subjects `A`, `C`, `D`, `E`)
- **Target Scope**: Cross-architecture CPU SIMD (`SSE2`--`AVX-512`, `NEON`, `SVE`/`SVE2`, `RVV`, `Wasm SIMD128`), GPU SIMT, NPU, and FPU-less `32-bit` MCUs (`Cortex-M`)
- **Side**: Shared (low-level compute kernels, AI inference runtimes, Audio DSP, compilers/VMs)
- **Justification Rubric**: [`../methodology.md`](../../methodology.md)
- **Primary Evidence**: `INV-018/02`: INV-018 Slice 2: SIMD Vectorization & Fast Hardware Approximations (`P01`--`P16`)

---

## 1. Context & When to Apply

Portable, high-throughput numeric kernels must target radically different hardware execution models simultaneously: fixed-width `128/256/512-bit` SIMD registers (`x86` SSE/AVX, `ARM` NEON, `Wasm` SIMD128), **sizeless** scalable vector lengths (`ARM` SVE/SVE2, `RISC-V` RVV), GPUs with FMA throughput exceeding transcendentals, and multiplier- or FPU-constrained embedded MCUs (`Q15`/`Q31`/`Q16.16`).

Apply this guidance when authoring or auditing:
- Cross-ISA C/C++/Rust/native math kernels, vectorized activations, and DSP inner loops.
- Quantized `int8`/`uint8` inference microkernels and `f32 -> bf16` software conversions.
- Fixed-point `Q15`/`Q31`/`Q16.16` MCU routines running in RTOS tasks, multi-core MCUs, or real-time audio ISRs.
- Compiler/VM lowering rules (`Subject A`) and cross-language SIMD bindings (`Subject C`).

**Licensing & Scope Hygiene**: Underlying static evidence (`google/highway @ ace3778`, `ARM-software/optimized-routines @ 6b58d0d`, `google/XNNPACK @ 8bb8901`, `simd-everywhere/simde @ 6d38a12`, `PetteriAimonen/libfixmath @ eb9220c`, `ARM-software/CMSIS-DSP @ 6c27d38`) uses permissive OSS licenses (`Apache-2.0`, `BSD-3-Clause`, `MIT`, `MIT OR Apache-2.0 WITH LLVM-exception`). All snippets below are minimal, **original** illustrative examples written from first principles. Subject B remains **deferred** for Stage 4 deliverable skills; this document serves as canonical upstream knowledge.

---

## 2. Decision & Justification Matrix ([+] vs. [ ] vs. [-])

| ID | Status | Pattern / Decision | Evidence (`INV-018/02`) | 5-Pillar Rationale Summary |
|---|---|---|---|---|
| `BP-01` | `[+]` | Tag-dispatched sizeless VLA SIMD (`Simd<T>` / `D`) & unified `Mask<D>` predicates | `P01`, `P03` | Correct across SVE/RVV; avoids class-wrapper UB and AVX-512 `k0`-`k7` mask-to-vector stalls; zero-overhead compile-time dispatch. |
| `BP-02` | `[+]` | Single-source multi-target re-inclusion (`HWY_TARGET_TOGGLE`) & hoisted runtime dispatch | `P02` | One kernel source targets all ISAs; hoisting dispatch above hot loops eliminates indirect branch/downclock overhead and test drift. |
| `BP-03` | `[+]` | Estrin `O(log2 N)` FMA binary-tree polynomial evaluation (degree `>= 4`) | `P04` | Breaks Horner serial FMA chains to expose ILP on dual/quad FMA pipelines while preserving instruction count and stability. |
| `BP-04` | `[+]` | FMA-gated multi-word Cody-Waite range reduction & Sterbenz pole distance | `P05` | Eliminates catastrophic trig cancellation using 3-word FMA (73-bit `pi`) or 4-word trailing-zero splits + exact `pi/2` subtraction. |
| `BP-05` | `[+]` | Tiered ULP accuracy budgets (`cr` / `ha` / `la`) & `NOINLINE` cold `specialcase` paths | `P06` | Matches accuracy to workload (`<=0.5`, `<1.0`, `<3.5` ULP); isolating overflow/underflow paths preserves hot-loop register budget. |
| `BP-06` | `[+]` | Pre/post-clamped rational fits (`FastTanh`) & subnormal-toggled centered `FastLog`/`FastLog1p` | `P07`, `P08` | Pre-clamp prevents `Inf/Inf = NaN`; post-clamp stops `1.0 + 1 ULP` overshoot; `z = y - 1` avoids loss near `1.0`; guards Armv7 NR underflow. |
| `BP-07` | `[+]` | 256-byte in-register SIMD byte-shuffle LUTs (`VPSHUFB`/`TBX`/`VPERMX2B`) for `int8`/`uint8` | `P09` | Zero dequant/requant cost and zero LUT error beyond quantization; fits in `2--4` vector registers across x86, ARM64, and Wasm. |
| `BP-08` | `[+]` | `CLZ` + seed LUT + NR `q31` `sqrt`, `N+1` guard-entry `q15` `sin` LUT & `Q28` headroom | `P10`, `P11` | Branchless, divider-free quadratic convergence for FPU-less MCUs; duplicated endpoint eliminates modulo wraps; `Q28` cuts `2^k` noise. |
| `CP-01` | `[ ]` | `SIMDe` intrinsic translation for legacy fixed-width C/C++ kernels | `P13` | Fast migration path across `x86`/`NEON`/`Wasm`, but locks SVE emulation to fixed `128b` unions and wastes scalable wider lanes. |
| `CP-02` | `[ ]` | Explicit FMA contraction vs cross-platform bit-exact lockstep determinism | `P14` | FMA gives higher accuracy and throughput, but 1-ULP diffs vs `mul`+`add` and auto-contraction break replay determinism and `a*b - c*d == 0`. |
| `AP-01` | `[-]` | In-loop horizontal adds (`HADDPS`) & cross-128b-block reduction shuffles | `P16` | High latency, poor port throughput, and non-portable across AVX2 lanes/ARM; accumulate vertically and reduce once after loop exit. |
| `AP-02` | `[-]` | Single-word `pi` range reduction & unclamped rational/exponential poles | `P16` | Single `f32` `pi` loses precision beyond `|x| > 100`; unclamped `P(x^2)/Q(x^2)` produces `Inf/Inf = NaN` instead of `+/- 1.0`. |
| `AP-03` | `[-]` | Unsynchronized `libfixmath` static memoization caches & silent negative `fix16_sqrt(-x)` | `P15` | Torn `(index, value)` reads across cores/ISRs, `32--48 KiB` SRAM waste, and `-sqrt(-x)` domain corruption; use `FIXMATH_NO_CACHE` and guards. |
| `AP-04` | `[-]` | Naive `bits >> 16` `f32 -> bf16` truncation without RNE or quiet-NaN bit (`0x00400000u`) | `P12` | Systematic `-0.5` ULP negative bias and silently converts `f32` `NaN` payloads with zero top-7 mantissa bits into `Infinity`. |

---

## 3. Recommended Best Practices ([+]) & Conditional Patterns ([ ])

### `BP-01`: Tag-Dispatched Sizeless VLA SIMD (`Simd<T>` / `D`) & Unified `Mask<D>` `[+]`
- **Evidence**: `INV-018/02` `P01`, `P03` (`google/highway @ ace3778`, `g3doc/design_philosophy.md`).
- **Why Best Practice**:
  1. *Correctness*: ARM SVE and RISC-V `V` (`RVV`) vector types are **sizeless** at compile time; wrapping them inside class templates (like `P0214R5`) fails compilation or forces invalid fixed-size assumptions. Passing a zero-cost tag `D` (`ScalableTag<float>`) to overloaded free functions preserves native type semantics.
  2. *Security*: Eliminates ad-hoc scalar tail-pointer over-reads by expressing masked tails natively through `Mask<D>`.
  3. *Performance*: Native `Mask<D>` compiles directly to 1-bit predicate registers (`k0`--`k7` on AVX-512, `svbool_t` on SVE) for `IfThenElse`/`IfThenElseZero` without AVX-512 mask-to-vector register transfer stalls.
  4. *Portability*: One call site scales from `128-bit` NEON/Wasm to `512-bit` AVX-512 and runtime-sized SVE/RVV.
  5. *Cost/Licensing*: Zero runtime overhead; `Apache-2.0 OR BSD-3-Clause` ecosystem standard.
- **Why Not Alternatives**: Raw per-ISA intrinsics multiply audit and bug surface by `N`; class wrappers break on sizeless hardware vectors.

```cpp
// Original illustrative example: tag-dispatched masked clamp with vertical lane flow
template <class D>
auto ClampPositive(D d, decltype(Zero(d)) v, decltype(Zero(d)) limit) {
    const auto is_neg = Lt(v, Zero(d));
    const auto clamped = Min(v, limit);
    return IfThenZeroElse(is_neg, clamped); // Predicate op on AVX-512/SVE; blend on SSE/NEON
}
```

### `BP-02`: Single-Source Multi-Target Re-Inclusion & Hoisted Runtime Dispatch `[+]`
- **Evidence**: `INV-018/02` `P02` (`google/highway @ ace3778`, `hwy/foreach_target.h`).
- **Why Best Practice**:
  1. *Correctness*: Compiling one `*-inl.h` kernel across target clusters (`SSE4`, `AVX2`, `AVX3`, `NEON`, `SVE`) guarantees identical algorithmic logic across every CPU tier.
  2. *Security*: No fragile runtime JIT codegen or writable-executable memory required.
  3. *Performance*: Hoisting runtime CPU capability dispatch **above** hot loops removes per-element indirect calls and allows x86 callers to exclude AVX-512 frequency-throttling clusters when thermal budgets demand it.
  4. *Portability & Maintainability*: Eliminates N-way copy-pasted ISA source files; single binary deploys cleanly across heterogeneous fleets.
  5. *Cost/Licensing*: Slightly longer compile times in exchange for dramatically lower maintenance and binary regression risk.
- **Why Not Alternatives**: Compiler auto-vectorization alone produces a single ISA floor per binary unless paired with manual `target_clones` and remains sensitive to compiler upgrades.

```cpp
// Original illustrative example: hoist dispatch once outside the hot frame/batch loop
using KernelFn = void (*)(const float*, float*, size_t);
static KernelFn SelectKernel(uint32_t isa_caps) {
    if (isa_caps & kIsaAvx2) return &KernelAvx2;
    if (isa_caps & kIsaNeon) return &KernelNeon;
    return &KernelBaseline;
}
void ProcessAllFrames(const float* in, float* out, size_t n, uint32_t isa_caps) {
    const KernelFn fn = SelectKernel(isa_caps); // Hoisted once
    fn(in, out, n);
}
```

### `BP-03`: Estrin `O(log2 N)` FMA Binary-Tree Polynomial Evaluation `[+]`
- **Evidence**: `INV-018/02` `P04` (`google/highway @ ace3778`, `math-inl.h`; `ARM-software/optimized-routines @ 6b58d0d`, `math/poly_generic.h`).
- **Why Best Practice**:
  1. *Correctness*: Exact algebraic equivalence within standard FP rounding (use Horner only for degree `<= 3` or near roots where strictly serial evaluation improves accuracy).
  2. *Security*: Constant-time, branchless execution across all finite inputs.
  3. *Performance*: Horner's rule imposes `N` dependent FMA steps (`N * 4` cycles on typical `4-cycle` FMA latency), starving dual/quad FMA units. Estrin precomputes `x^2, x^4, ...` and evaluates independent pairs in parallel, collapsing dependency depth to **`O(log2 N)`**.
  4. *Portability*: Maps identically to CPU SIMD, GPU SIMT, and vector DSP units.
  5. *Cost/Licensing*: Same arithmetic work with higher instruction-level parallelism (ILP).
- **Why Not Alternatives**: Pure Horner stalls out-of-order execution pipelines for degree `>= 4` vector polynomials.

```cpp
// Original illustrative example: degree-5 Estrin polynomial using parallel FMA pairs
// p(x) = c0 + c1*x + (c2 + c3*x)*x^2 + (c4 + c5*x)*x^4
template <typename V>
V EvalPoly5Estrin(V x, V c0, V c1, V c2, V c3, V c4, V c5) {
    const V x2 = x * x;
    const V x4 = x2 * x2;
    const V p01 = MulAdd(c1, x, c0);   // Independent
    const V p23 = MulAdd(c3, x, c2);   // Independent
    const V p45 = MulAdd(c5, x, c4);   // Independent
    return MulAdd(p45, x4, MulAdd(p23, x2, p01));
}
```

### `BP-04`: FMA-Gated Multi-Word Cody-Waite Range Reduction & Sterbenz Pole Distance `[+]`
- **Evidence**: `INV-018/02` `P05` (`google/highway @ ace3778`, `fast_math-inl.h`).
- **Why Best Practice**:
  1. *Correctness*: Gates Cody-Waite splitting on hardware FMA availability:
     - **With FMA**: 3 full-mantissa words (`pi_hi`, `pi_mid`, `pi_tail`) yield **`73 bits` of `pi` in `f32`** because `NegMulAdd(q, pi_hi, x)` keeps the full product before subtraction.
     - **Without FMA**: 4 words with `14--16` trailing zero mantissa bits guarantee exact `q * pi_k` multiplication up to large `|x|` (`~39000` in `f32`).
     - **Near poles (`pi/2`)**: Subtracting `(kHalfPiHi - t_signed) + (q + 0.5) * pi_low` invokes Sterbenz's lemma so leading bits cancel with zero rounding error.
  2. *Security*: Prevents huge phase-angle errors in geometry, audio oscillators, and ray/collision checks.
  3. *Performance*: Branchless SIMD register operations; avoids expensive Payne-Hanek slow paths for moderate ranges.
  4. *Portability*: Compile-time `if constexpr` selects exact math for both FMA and non-FMA targets.
  5. *Cost/Licensing*: Minimal constant footprint (`3--4` constants, zero tables).
- **Why Not Alternatives**: Single-word `pi` subtraction destroys mantissa precision catastrophically (see `AP-02`).

```cpp
// Original illustrative example: FMA vs trailing-zero non-FMA Cody-Waite skeleton
float ReduceModPi(float x, float q, bool has_fma) {
    if (has_fma) {
        // Full-mantissa split; requires fused multiply-add for exact product retention
        constexpr float kPiHi = 3.1415927410125732421875f;
        constexpr float kPiMid = -8.7422776573475857731e-8f;
        constexpr float kPiLo = -1.0835026124e-15f;
        float r = std::fmaf(-q, kPiHi, x);
        r = std::fmaf(-q, kPiMid, r);
        return std::fmaf(-q, kPiLo, r);
    }
    // Non-FMA split with trailing zero mantissa bits so q * kPi* is exact
    constexpr float kP1 = 3.140625f;
    constexpr float kP2 = 0.0009670257568359375f;
    constexpr float kP3 = 6.2771141529083251953e-7f;
    return ((x - q * kP1) - q * kP2) - q * kP3;
}
```

### `BP-05`: Tiered ULP Accuracy Budgets (`cr` / `ha` / `la`) & `NOINLINE` Cold `specialcase` Paths `[+]`
- **Evidence**: `INV-018/02` `P06` (`ARM-software/optimized-routines @ 6b58d0d`, `math/README.md`, `advsimd/ha/expf.c`, `advsimd/cr/expf.c`).
- **Why Best Practice**:
  1. *Correctness*: Explicit API tiering matches error bounds to domain requirements:
     - **`la` (`< 3.5` ULP)**: graphics, ML activations, non-critical DSP.
     - **`ha` (`< 1.0` ULP)**: general scientific/simulation vector math (e.g., `0.87` ULP `expf`).
     - **`cr` (`<= 0.5` ULP)**: correctly rounded IEEE reproducibility via `f32 -> f64` widening + small LUT, eliminating Table-Maker's Dilemma.
  2. *Security*: Handles `Inf`/`NaN`/subnormal/overflow inputs deterministically inside cold handlers instead of leaking corrupted lanes.
  3. *Performance*: Marking overflow/underflow handlers (`|n| > 126` in `expf`) `NOINLINE` behind `if (unlikely(any(cmp)))` prevents cold-path code from inflating register pressure and I-cache footprint in the hot SIMD loop.
  4. *Portability*: Uniform accuracy contract across `AdvSIMD`, `SVE`, `AVX-512`, and scalar fallbacks.
  5. *Cost/Licensing*: Stops teams from paying `cr` compute cost in ML kernels or shipping `la` drift in scientific code.
- **Why Not Alternatives**: One-size-fits-all `libm` calls either waste cycles or hide unverified precision loss.

```cpp
// Original illustrative example: isolating overflow/underflow out of hot SIMD loop
NOINLINE VecF ExpSpecialCase(VecF x);
inline VecF ExpHa(VecF x) {
    const auto is_special = Gt(Abs(x), Set1(88.0f));
    const VecF fast_res = EvalExpHotPath(x);
    if (UNLIKELY(AnyTrue(is_special))) {
        return ExpSpecialCase(x); // Cold path keeps hot registers clean
    }
    return fast_res;
}
```

### `BP-06`: Clamped Rational `FastTanh` & Subnormal-Toggled Centered `FastLog`/`FastLog1p` `[+]`
- **Evidence**: `INV-018/02` `P07`, `P08` (`google/highway @ ace3778`, `fast_math-inl.h`).
- **Why Best Practice**:
  1. *Correctness*:
     - **Pre-clamp** `y = min(|x|, 6.65f)` before forming `u = y * y`, preventing `u^3` from overflowing to `Inf / Inf = NaN` on huge finite inputs (`[-1e35, +1e35]`).
     - **Odd-symmetry Caratheodory-Fejer rational fit** `y * P3(u) / Q3(u)` achieves `~0.00034%` max relative error with zero `exp()` calls.
     - **Post-clamp** `min(num / den, 1.0f)` with `CopySign` prevents `1.0 + 1 ULP` overshoot from breaking downstream `atanh` or log-loss callers.
     - **Centered `FastLog` (`z = y - 1.0`)**: avoids catastrophic cancellation near `y = 1.0`, folds base conversion (`1/ln2`, `1/ln10`) into the final `MulAdd`, and exposes `kHandleSubnormals` so FTZ/DAZ callers skip denormal-rescaling overhead.
     - **Pole-safe `FastLog1p`**: masks `x == divisor` divisions to guard against Armv7 Newton-Raphson underflowing `x / x -> 0.0` on huge `x`.
  2. *Security*: NaN-proof clamping eliminates downstream exception/poison propagation in ML loss layers and audio waveshapers.
  3. *Performance*: Replaces costly transcendental calls with two parallel degree-3 Estrin polynomials + one division/NR reciprocal.
  4. *Portability*: Immune to cross-ISA 1-ULP overshoot (`sigmoid(x) = 0.5 + 0.5 * tanh(0.5 * x)`).
  5. *Cost/Licensing*: Zero lookup tables (`~6--10` constants).
- **Why Not Alternatives**: Unclamped rational fits emit `NaN` on large magnitudes (see `AP-02`).

```cpp
// Original illustrative example: pre/post-clamped odd rational structure
inline float FastTanhSafe(float x) {
    const float abs_x = std::fabs(x);
    const float y = abs_x < 6.65f ? abs_x : 6.65f; // Pre-clamp prevents Inf/Inf
    const float u = y * y;
    const float num = y * EvalP3(u);               // Estrin degree-3 numerator
    const float den = EvalQ3(u);                   // Estrin degree-3 denominator
    const float r = num / den;
    const float clamped = r < 1.0f ? r : 1.0f;     // Post-clamp stops 1+1ULP overshoot
    return std::copysign(clamped, x);
}
```

### `BP-07`: 256-Byte In-Register Byte-Shuffle LUTs for Quantized `int8`/`uint8` Activations `[+]`
- **Evidence**: `INV-018/02` `P09` (`google/XNNPACK @ 8bb8901`, `src/xnnpack/lut.h`).
- **Why Best Practice**:
  1. *Correctness*: An 8-bit quantized domain has exactly **256 possible inputs**; precomputing the 256-byte mapping per `(scale, zero_point)` yields **zero runtime approximation error** beyond quantization itself.
  2. *Security*: Constant-time integer table permutes eliminate data-dependent branching and memory-gather side channels.
  3. *Performance*: Eliminates `int8 -> f32` dequantization, transcendental polynomial evaluation, and `f32 -> int8` requantization entirely. The 256-byte table fits inside `2--4` SIMD registers and executes via parallel byte shuffles: `VPSHUFB` / `VPERMX2B` (`x86`), `TBX` (`ARM64` NEON), and `i8x16.swizzle` (`Wasm SIMD128`).
  4. *Portability*: Identical mathematical output across CPU, NPU, and browser Wasm targets.
  5. *Cost/Licensing*: Order-of-magnitude latency and energy reduction for `GELU`, `SiLU`, `sigmoid`, and `exp` in quantized AI/audio inference (`Subjects D, E`).
- **Why Not Alternatives**: Software `f32` fallback loops multiply register pressure, bandwidth, and power consumption.

```cpp
// Original illustrative example: precomputing exact 256-entry quantized LUT once per tensor
void BuildInt8ActivationLut(int8_t out_lut[256], float scale_in, int32_t zp_in,
                            float scale_out, int32_t zp_out, float (*fn)(float)) {
    for (int i = 0; i < 256; ++i) {
        const int8_t q = static_cast<int8_t>(i);
        const float x = (static_cast<float>(q) - static_cast<float>(zp_in)) * scale_in;
        const long y = std::lround(fn(x) / scale_out) + zp_out;
        const long clamped = y < -128 ? -128 : (y > 127 ? 127 : y);
        out_lut[static_cast<uint8_t>(q)] = static_cast<int8_t>(clamped);
    }
}
// Hot kernel loads out_lut into SIMD regs and runs VPSHUFB / TBX / i8x16.swizzle
```

### `BP-08`: Fixed-Point `CLZ` + NR `q31` `sqrt`, `N+1` Guard-Entry `q15` `sin` LUT & `Q28` Headroom `[+]`
- **Evidence**: `INV-018/02` `P10`, `P11` (`ARM-software/CMSIS-DSP @ 6c27d38`, `arm_sqrt_q31.c`, `arm_sin_q15.c`; `PetteriAimonen/libfixmath @ eb9220c`, `fix16_exp.c`; `google/XNNPACK @ 8bb8901`, `math.h`).
- **Why Best Practice**:
  1. *Correctness*:
     - **`CLZ` + seed LUT + Newton-Raphson**: Normalizes `x` into `[0.25, 1.0)` via an even shift from `__CLZ`, seeds `y0 ~= 1/sqrt(x)`, executes 3 division-free `q63_t` NR steps (`y_{k+1} = 0.5 * y_k * (3 - x * y_k^2)`), multiplies `x * y3`, and unshifts for full 31-bit accuracy.
     - **Guard-entry `N+1` LUT**: Duplicating endpoint `table[N] = table[0]` lets linear interpolation read `table[idx]` and `table[idx + 1]` with **zero modulo or wrap branches** and zero out-of-bounds risk.
     - **Internal `Q28` fractional headroom**: Promoting `Q16.16` inputs by `<< 12` to `Q4.28` during `exp` range reduction and series summation keeps `2^k` post-scaling from amplifying low-bit truncation errors.
     - **Domain guard**: Returning explicit error status (`*out = 0`) on negative `sqrt` inputs prevents silent corruption (contrast `AP-03`).
  2. *Security*: Static bounds by construction (`idx < N`, `idx + 1 <= N`); immutable ROM tables (`const`) are 100% reentrant across threads and audio ISRs.
  3. *Performance*: Deterministic constant-time integer ops with zero hardware FPU or divider needed.
  4. *Portability*: Ideal for `Cortex-M`, integer DSPs, and small-ROM MCUs (`xnn_table_vlog` uses only `258 bytes` for 129 entries).
  5. *Cost/Licensing*: Small ROM footprint, zero mutable SRAM, zero lock contention.
- **Why Not Alternatives**: Unsynchronized mutable caches corrupt multi-core/ISR workloads (see `AP-03`); modulo wraps add branch jitter in hard-real-time audio loops.

```cpp
// Original illustrative example: branchless N+1 guard-entry Q15 linear LUT lookup
int16_t LerpTableQ15(const int16_t table_n_plus_1[], uint16_t phase_u16, uint32_t shift) {
    const uint32_t idx = phase_u16 >> shift;                 // Guaranteed in [0, N-1]
    const int32_t frac = phase_u16 & ((1u << shift) - 1u);   // Fractional weight
    const int32_t a = table_n_plus_1[idx];
    const int32_t b = table_n_plus_1[idx + 1u];              // Safe via N+1 guard entry
    return static_cast<int16_t>(a + (((b - a) * frac) >> shift));
}
```

### `CP-01`: `SIMDe` Intrinsic Translation for Legacy Fixed-Width C/C++ Code `[ ]`
- **Evidence**: `INV-018/02` `P13` (`simd-everywhere/simde @ 6d38a12`, `simde/arm/sve/types.h`).
- **Apply Only When**: Rescuing or cross-compiling an existing `SSE`/`AVX2`/`AVX-512`/`NEON` intrinsic codebase onto foreign fixed-width targets (`Wasm SIMD128`, Apple Silicon, `RISC-V`) without budget for a rewrite.
- **Do NOT Apply When**: Writing greenfield portable SIMD libraries targeting scalable `ARM SVE/SVE2` or `RISC-V V` (`RVV`), where wider runtime vector lengths must be exploited.
- **Why Conditional (5-Pillar Trade-Off)**: Correctness and porting speed are excellent, but `simde/arm/sve/types.h` documents a structural constraint: emulating SVE on non-SVE hosts fixes `SIMDE_ARM_SVE_VECTOR_SIZE` at compile time (`128` bits default) inside a union, while mapping fixed-width `SSE` code onto wide SVE2/RVV leaves hardware lanes idle. Prefer `BP-01`/`BP-02` (`Highway` or native VLA) for greenfield kernels.

### `CP-02`: Explicit FMA Contraction Accuracy vs Bit-Exact Lockstep Determinism `[ ]`
- **Evidence**: `INV-018/02` `P14` (`google/XNNPACK @ 8bb8901`, `math.h`; `google/highway @ ace3778`, `fast_math-inl.h`).
- **Apply Only When**:
  - Enable explicit `fma`/`MulAdd` (`__FP_FAST_FMAF` gated) for numerical, ML, graphics, and audio DSP kernels needing maximum throughput and single-rounding accuracy (paired with clamping like `BP-06`).
  - Disable auto-contraction (`-ffp-contract=off`) and avoid target-dependent FMA differences for deterministic lockstep replay engines (physics, consensus VMs, `Subject A` constant folders).
- **Do NOT Apply When**: Leaving compiler auto-contraction (`-ffp-contract=fast`) uncontrolled across mixed FMA/non-FMA deployments.
- **Why Conditional (5-Pillar Trade-Off)**: FMA rounds `x * y + acc` once (better accuracy, higher throughput) but differs by up to 1 ULP from separate `mul` + `add`. Worse, auto-contracting symmetric differences (`a * b - c * d`) can break `a == c && b == d => 0.0` invariants.

---

## 4. Non-Best-Practices & Anti-Patterns ([-])

### `AP-01`: In-Loop Horizontal Adds (`HADDPS`) & Cross-128b-Block Shuffles `[-]`
- **Evidence**: `INV-018/02` `P16` (`google/highway @ ace3778`, `g3doc/design_philosophy.md`).
- **What It Looks Like**: Calling `_mm_hadd_ps` / `_mm256_hadd_ps` or cross-lane permutes inside an inner dot-product or audio filter loop to produce a scalar every iteration.
- **Why It Is a Bad Practice**: `HADDPS` incurs high latency and low throughput on x86, behaves asymmetrically across AVX2 `128-bit` lane boundaries, and fails to map cleanly to ARM NEON/SVE/Wasm portable abstractions.
- **Replace With**: Accumulate **vertically** inside a vector accumulator register across the entire loop and execute a single horizontal `ReduceSum` **once** after the loop exits.

### `AP-02`: Single-Word `pi` Range Reduction & Unclamped Rational/Exponential Poles `[-]`
- **Evidence**: `INV-018/02` `P16` (`google/highway @ ace3778`, `fast_math-inl.h`).
- **What It Looks Like**: `x - roundf(x / 3.1415927f) * 3.1415927f` for trig reduction, or evaluating `P(x*x) / Q(x*x)` / `exp(2*x)` without bounding `|x|`.
- **Why It Is a Bad Practice**: Single-float `pi` lacks mantissa bits to cancel leading integer multiples, producing severe phase error beyond `|x| > 100`. Unclamped rational polynomials overflow both numerator and denominator to `Inf / Inf = NaN` even when the true limit is `+/- 1.0`.
- **Replace With**: FMA-gated multi-word Cody-Waite reduction (`BP-04`) and pre/post-clamped odd rational fits (`BP-06`).

### `AP-03`: `libfixmath` Unsynchronized Static Memoization Caches & Silent Negative `fix16_sqrt(-x)` `[-]`
- **Evidence**: `INV-018/02` `P15` (`PetteriAimonen/libfixmath @ eb9220c`, `fix16_trig.c`, `fix16_exp.c`, `fix16_sqrt.c`).
- **What It Looks Like**: Compiling `libfixmath` with default flags (without `-DFIXMATH_NO_CACHE`), activating mutable `4096-entry` `static fix16_t` index/value arrays (`32--48 KiB` RAM) with zero locks or atomics; calling `fix16_sqrt(x)` without guarding `x < 0` (upstream returns `-sqrt(-x)` silently!).
- **Why It Is a Bad Practice**: On multi-core MCUs (`RP2040`, `ESP32`, `STM32H7`), preemptive RTOS tasks, or audio ISRs, concurrent reads/writes **tear `(index, value)` pairs**, returning wildly corrupted math results silently while consuming scarce SRAM. Silent `-sqrt(-x)` masks domain violations instead of reporting an error.
- **Replace With**: Always pass **`-DFIXMATH_NO_CACHE`** in multi-threaded, ISR, or RAM-constrained builds, validate `x >= 0` explicitly before `fix16_sqrt` (or prefer `CMSIS-DSP` `arm_sqrt_q31` returning `ARM_MATH_ARGUMENT_ERROR` and `*pOut = 0`), and favor immutable ROM guard-entry LUTs (`BP-08`).

### `AP-04`: Naive `bits >> 16` `f32 -> bf16` Truncation Without RNE or Quiet-NaN Preservation `[-]`
- **Evidence**: `INV-018/02` `P12` (`google/XNNPACK @ 8bb8901`, `src/xnnpack/math.h`).
- **What It Looks Like**: Converting `float` to `bfloat16` via `static_cast<uint16_t>(f32_bits >> 16)`.
- **Why It Is a Bad Practice**: Introduces systematic `-0.5` ULP negative rounding bias AND **silently corrupts `NaN` into `Infinity`** whenever the `f32` NaN payload has zero bits in its upper 7 mantissa bits and non-zero bits only in its lower 16 bits!
- **Replace With**: Add round-to-nearest-even bias `0x7FFFu + ((bits >> 16) & 1u)` for finite values and OR in the quiet-NaN MSB **`0x00400000u`** on any NaN input before shifting right by 16 (`Subjects B -> C, D`).

```cpp
// Original illustrative example: unbiased RNE + quiet-NaN safe f32 -> bf16 conversion
uint16_t FloatToBf16Safe(float x) {
    uint32_t bits = 0;
    std::memcpy(&bits, &x, sizeof(bits));
    if ((bits & 0x7F800000u) == 0x7F800000u && (bits & 0x007FFFFFu) != 0u) {
        return static_cast<uint16_t>((bits | 0x00400000u) >> 16); // Preserve quiet NaN
    }
    const uint32_t rounding = 0x7FFFu + ((bits >> 16) & 1u);     // Ties-to-even
    return static_cast<uint16_t>((bits + rounding) >> 16);
}
```

---

## 5. Production Hardening & Review Checklist

- [ ] Portable SIMD kernels use width-agnostic tags (`Simd<T>` / `D`) and `Mask<D>` rather than fixed-width class wrappers on SVE/RVV targets (`BP-01`).
- [ ] Runtime CPU ISA dispatch is hoisted outside hot loops, and single-source multi-target builds exclude undesired downclocking clusters (`BP-02`).
- [ ] Vector polynomials of degree `>= 4` use Estrin binary trees rather than serial Horner chains (`BP-03`).
- [ ] Trig/periodic range reduction uses FMA-gated multi-word Cody-Waite splits (never single-float `pi`) and Sterbenz-safe pole differences (`BP-04`, `AP-02`).
- [ ] Math kernels declare an explicit ULP tier (`cr` / `ha` / `la`) and mark overflow/underflow `specialcase` handlers `NOINLINE` (`BP-05`).
- [ ] Rational `tanh`/`sigmoid` approximations pre-clamp input magnitude and post-clamp outputs to `[0, 1]` before `CopySign` (`BP-06`, `AP-02`).
- [ ] Quantized `int8`/`uint8` nonlinear activations use precomputed `256-byte` in-register shuffle LUTs (`VPSHUFB`/`TBX`/`i8x16.swizzle`) instead of `f32` round-trips (`BP-07`).
- [ ] MCU/fixed-point LUTs are immutable ROM with `N+1` guard entries, `sqrt` guards negative domains explicitly, and `libfixmath` builds define `-DFIXMATH_NO_CACHE` (`BP-08`, `AP-03`).
- [ ] Lockstep/deterministic replay builds lock `-ffp-contract=off` (or pin explicit FMA targets) to prevent silent 1-ULP divergence (`CP-02`).
- [ ] Dot-product/reduction loops accumulate vertically with zero inner-loop `HADDPS` instructions (`AP-01`).
- [ ] Software `f32 -> bf16` conversions implement ties-to-even rounding and force `0x00400000u` on NaN inputs (`AP-04`).
- [ ] Cross-subject handoffs preserve downstream invariants: `B -> A` (non-associativity, FMA legality), `B -> C` (language SIMD APIs), `B -> D` (`bf16` NaN safety, `int8` LUTs), and `B -> E` (`FIXMATH_NO_CACHE`, `N+1` wavetable LUTs).

---

## 6. Source Citations

- [`../methodology.md`](../../methodology.md) -- Stage 3 5-Pillar Justification Rubric, `[+]`/`[ ]`/`[-]` criteria, and document layout.
- `INV-018/02` (`02-simd-and-fast-approximations.md`) -- Attributed patterns `P01`--`P16` from `google/highway`, `ARM-software/optimized-routines`, `google/XNNPACK`, `simd-everywhere/simde`, `PetteriAimonen/libfixmath`, and `ARM-software/CMSIS-DSP`.