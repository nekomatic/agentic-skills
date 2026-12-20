# Analog Circuit Modeling & Hard Real-Time Native Audio

- **Domain**: `audio-dsp-and-acoustics` (Subject E, Doc 2/3 -- **Stage 4 Skills Deferred**: knowledge + examples only)
- **Target Scope**: Wave Digital Filters (`wdft`/`wdf`/`R-Type`), TPT/ZDF filters, MNA/DK-method trade-offs, oversampling/ADAA, `Q31`/`f32` native C/C++/Rust loops, and hard real-time audio callback discipline
- **Side**: Real-Time Audio Thread / Embedded DSP / Desktop Plugin Engine
- **Justification Rubric**: [`../methodology.md`](../../methodology.md)
- **Primary Evidence**: `INV-022/02`: INV-022 Slice 2: Analog Circuit Modeling & Hard Real-Time Native Audio (`P01`--`P14`)
- **Upstream Cross-References**: Subject B [`numeric-formats-and-hardware-precision.md`](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md), [`simd-vectorization-and-fast-approximations.md`](../../hardware/arithmetic/simd-vectorization-and-fast-approximations.md); Subject C [`c-cpp-and-rust-native.md`](../../c-cpp/core/c-cpp-native.md)

---

## 1. Context & When to Apply

Real-time audio callbacks operate under strict hard deadlines (`64 samples @ 48 kHz = 1.33 ms`, `128 samples @ 48 kHz = 2.67 ms`) where a single heap allocation, mutex wait, denormal slowdown trap, or unbounded nonlinear solver iteration produces audible dropouts (xruns). Analog circuit modeling compounds this pressure by introducing instantaneous feedback loops, stiff diode/triode nonlinearities, and aliasing harmonics above Nyquist.

Apply this guidance when authoring or auditing:
- Wave Digital Filters (`WDF`, `wdft`, `RootRtypeAdaptor`), TPT/ZDF resonant filters, or nonlinear clippers/saturators.
- Block/vector vs sample-by-sample C/C++/Rust DSP loops (`f32`/`f64` and `CMSIS-DSP` `Q31` fixed-point).
- Oversampling pipelines (`2x--4x` Kaiser-sinc FIR, halfband IIR, ADAA), Plugin Delay Compensation (PDC), and parameter smoothing.
- Hard real-time `processBlock()` callbacks interacting with UI/control threads.

**License & Scope Hygiene**: Inspected upstream repos (`Chowdhury-DSP/chowdsp_wdf @ 3c9265b` `BSD-3-Clause`, `Signalsmith-Audio/dsp @ ca390d2` `MIT`, `ARM-software/CMSIS-DSP @ 6c27d38` `Apache-2.0`) are permissive OSS. Excluded non-permissive projects (`JUCE` AGPLv3, `faust` GPL-2.0, `sst-filters` GPL-3.0) were **not** cloned. All snippets below are minimal, **original**, license-clean illustrations. Subject E remains **deferred** for Stage 4 deliverable skills.

---

## 2. Decision & Justification Matrix ([+] vs. [ ] vs. [-])

| ID | Status | Pattern / Decision | Evidence (`INV-022/02`) | 5-Pillar Rationale Summary |
|---|---|---|---|---|
| `BP-01` | `[+]` | Compile-time static WDF trees (`wdft`) with `noexcept` inline propagation | `P01` + Subject C | Zero heap, zero vtable/pointer chasing, full compiler inlining for fixed-topology real-time circuits. |
| `BP-02` | `[+]` | Closed-form Wright Omega solver via Estrin polynomials for diode pairs | `P02` + Subject B `BP-03` | Constant worst-case execution time (WCET), SIMD-friendly, eliminates unbounded Newton-Raphson xruns. |
| `BP-03` | `[+]` | Multi-port `RootRtypeAdaptor` with stack-allocated aligned scattering matrices | `P03` | Models non-tree bridges and 3-band tone stacks `noexcept` with zero heap allocation. |
| `BP-04` | `[+]` | RAII `ScopedDeferImpedancePropagation` batching multi-knob updates | `P04` + Subject C | Recomputes root impedance and `S_matrix` inversion once per parameter batch instead of per knob. |
| `BP-05` | `[+]` | RAII `StopDenormals` (`FTZ`/`DAZ` save/restore) on callback entry | `P05` + Subject B `CP-01` | Eliminates 10x--100x subnormal stalls on x86 (`0x8040`) and ARM64 (`FPCR.FZ`), restoring caller CSR on exit. |
| `BP-06` | `[+]` | Branchless complex multiply & hybrid block/sample loop partitioning | `P06`, Sec 2.2 | Unlocks SIMD in finite-guaranteed linear/spectral blocks while keeping 0-delay feedback scalar/sample-wise. |
| `BP-07` | `[+]` | Hard RT callback rules, SPSC/PDC parameter smoothing & `Q31` `2.62` headroom | `P08`, `P09`, `P10` + B/C | Zero alloc/lock/syscall, zipper-free ramps, exact host PDC reporting, and `[-0.25, +0.25)` `Q31` input scaling. |
| `CP-01` | `[ ]` | Linear-phase FIR vs minimum-phase IIR oversampling (`2x--4x` + ADAA) | `P07`, `P11` | Linear-phase preserves transient shape at `(L-1)/2` PDC latency; min-phase cuts latency for live monitoring. |
| `CP-02` | `[ ]` | Runtime polymorphic `wdf/` (off-thread swap) vs static `wdft/` | `P12` | Reserve `wdf/` solely for user-editable modular graphs; build/swap trees strictly off the audio thread. |
| `AP-01` | `[-]` | Unbounded Newton-Raphson, heap alloc, locks, or `libfixmath` caches in `processBlock()` | `P13` + Subject B `AP-03` | Divergent loops, priority inversion, syscalls, and torn unsynchronized caches cause dropouts/corruption. |
| `AP-02` | `[-]` | Missing `FTZ`/`DAZ` or unchecked `NaN`/`Inf` inside recursive feedback states | `P14` + Subject B | Silent 10x--100x stalls on decay tails; single `NaN`/`Inf` permanently poisons WDF/IIR outputs. |
| `AP-03` | `[-]` | Unscaled `Q31` biquad cascades wrapping full-scale `+1.0 -> -1.0` | `P08`, `P14` + Subject B `BP-04` | `2.62` accumulator holds only 1 guard bit and **wraps** instead of saturating, causing brutal clicks. |

---

## 3. Recommended Best Practices ([+]) & Conditional Patterns ([ ])

### `BP-01`: Compile-Time Static WDF Trees (`wdft`) With `noexcept` Inline Propagation `[+]`
- **Evidence**: `INV-022/02` `P01` (`Chowdhury-DSP/chowdsp_wdf @ 3c9265b`, `wdft_base.h`, `wdft_nonlinearities.h`).
- **Why Best Practice**:
  1. *Correctness*: Static template composition fixes port impedance relationships and wave directions at compile time with zero dangling-node hazards.
  2. *Security*: Zero dynamic dispatch or runtime heap allocation in the signal path.
  3. *Performance*: Eliminates virtual-table jumps and pointer chasing across embedded wave-variable structs (`R`, `G`, `a`, `b`), enabling full scalar/SIMD inlining per sample.
  4. *Maintainability*: Clean declarative circuit topology matching schematic trees.
  5. *Cost/Licensing*: Header-only `BSD-3-Clause` pattern; ideal for plugins and embedded MCUs.
- **Why Not Alternatives**: Heap-allocated polymorphic WDF node trees incur indirect branch misses on every single sample (see `CP-02`).

### `BP-02`: Closed-Form Wright Omega Solver via Estrin Polynomials `[+]`
- **Evidence**: `INV-022/02` `P02` (`Chowdhury-DSP/chowdsp_wdf @ 3c9265b`, `math/omega.h`, `wdft_nonlinearities.h`); Subject B [`simd-vectorization-and-fast-approximations.md`](../../hardware/arithmetic/simd-vectorization-and-fast-approximations.md) (`BP-03`).
- **Why Best Practice**:
  1. *Correctness*: Solves symmetric/asymmetric diode-pair WDF roots analytically via D'Angelo's closed-form Wright Omega approximation (`omega4`) without convergence failure on extreme transient spikes.
  2. *Security*: Eliminates unbounded loop DoS inside audio ISRs.
  3. *Performance*: Uses **Estrin `O(log2 N)` binary-tree polynomial evaluation** (Subject B `BP-03`) with optional SIMD vectorization, achieving **constant worst-case execution time (WCET)** per sample.
  4. *Maintainability*: Reusable math primitive shared across pedal clippers and nonlinear stages.
  5. *Cost/Licensing*: Predictable real-time CPU headroom on desktop and embedded targets.
- **Why Not Alternatives**: Unbounded Newton-Raphson loops spike unpredictably or diverge on hot transients (see `AP-01`).

### `BP-03`: Multi-Port `RootRtypeAdaptor` With Stack-Allocated Scattering Matrices `[+]`
- **Evidence**: `INV-022/02` `P03` (`Chowdhury-DSP/chowdsp_wdf @ 3c9265b`, `root_rtype_adaptor.h`).
- **Why Best Practice**:
  1. *Correctness*: Solves non-tree-reducible analog topologies (bridges, active feedback loops, 3-band tone stacks) accurately without inserting artificial 1-sample delays that distort high-frequency phase response.
  2. *Security*: Aligned fixed-size stack arrays (`a_vec`, `b_vec`, `S_matrix`) prevent heap growth or out-of-bounds access.
  3. *Performance*: Executes `compute()` `noexcept` in contiguous aligned cache memory with zero heap allocation.
  4. *Maintainability*: Bridges passive WDF trees and real-world schematic topologies cleanly (contrast full MNA/DK-method matrix solves per sample when only one loop exists).
  5. *Cost/Licensing*: Deterministic memory footprint embedded directly inside the DSP processor object.
- **Why Not Alternatives**: Adding naive 1-sample feedback delays detunes resonances and destabilizes high-Q analog circuits.

### `BP-04`: RAII `ScopedDeferImpedancePropagation` Batching Multi-Knob Updates `[+]`
- **Evidence**: `INV-022/02` `P04` (`Chowdhury-DSP/chowdsp_wdf @ 3c9265b`, `defer_impedance.h`); Subject C [`c-cpp-and-rust-native.md`](../../c-cpp/core/c-cpp-native.md).
- **Why Best Practice**:
  1. *Correctness*: RAII scope guarantees propagation re-enables and root impedance updates even on early return.
  2. *Security*: Zero dynamic state flags leaking across unrelated processing blocks.
  3. *Performance*: Changing `K` coupled potentiometers triggers **one** root impedance recomputation and R-Type `S_matrix` re-inversion instead of `K` redundant recalculations during automation.
  4. *Maintainability*: Expressive C++/Rust scope guard idiom.
  5. *Cost/Licensing*: Eliminates automation CPU spikes in complex analog models.
- **Why Not Alternatives**: Eagerly calling `calcImpedance()` on every individual knob setter multiplies matrix inversion cost by the parameter count.

```cpp
// Original illustrative example: RAII guard deferring tree impedance recomputation
void UpdateToneStack(ToneStack& stack, float bass, float mid, float treble) {
    ScopedDeferImpedance defer(stack); // Recomputes root S_matrix ONCE on scope exit
    stack.setBass(bass);
    stack.setMid(mid);
    stack.setTreble(treble);
}
```

### `BP-05`: RAII `StopDenormals` (`FTZ`/`DAZ` Save/Restore) on Callback Entry `[+]`
- **Evidence**: `INV-022/02` `P05` (`Signalsmith-Audio/dsp @ ca390d2`, `perf.h`); Subject B [`numeric-formats-and-hardware-precision.md`](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md) (`CP-01`).
- **Why Best Practice**:
  1. *Correctness*: Saves the host's prior MXCSR / FPCR value on entry and restores it unconditionally in the destructor so caller threads never suffer silently altered IEEE-754 modes.
  2. *Security*: Prevents silent real-time DoS triggered by quiet input/silence tails decaying into subnormals.
  3. *Performance*: Sets **FTZ+DAZ (`0x8040`)** on x86 SSE/x64 and **FTZ (`0x01000000U`, `FPCR.FZ`)** on ARM64 NEON, eliminating **10x--100x microcode denormal traps**.
  4. *Maintainability*: Explicit `#if` platform guard reminds maintainers to verify RISC-V/other ISAs rather than assuming no-op safety.
  5. *Cost/Licensing*: Tiny inline CSR read/modify/restore once per block (`MIT`).
- **Why Not Alternatives**: Hard-coding MXCSR without saving/restoring breaks host DAW/app FP semantics; omitting FTZ/DAZ causes silence-tail xruns (see `AP-02`).

```cpp
// Original illustrative example: RAII FTZ/DAZ guard skeleton for audio callbacks
struct ScopedFtzDaz {
#if defined(__SSE__) || defined(_M_X64) || defined(__x86_64__)
    unsigned int prev = _mm_getcsr();
    ScopedFtzDaz() noexcept { _mm_setcsr(prev | 0x8040u); } // FTZ (15) + DAZ (6)
    ~ScopedFtzDaz() noexcept { _mm_setcsr(prev); }
#elif defined(__aarch64__)
    uint64_t prev = 0;
    ScopedFtzDaz() noexcept {
        asm volatile("mrs %0, fpcr" : "=r"(prev));
        asm volatile("msr fpcr, %0" :: "r"(prev | (1ull << 24))); // FZ bit
    }
    ~ScopedFtzDaz() noexcept { asm volatile("msr fpcr, %0" :: "r"(prev)); }
#else
    ScopedFtzDaz() noexcept = default; // Verify target ISA denormal control explicitly
#endif
};
```

### `BP-06`: Branchless Complex Multiply & Hybrid Block/Sample Loop Partitioning `[+]`
- **Evidence**: `INV-022/02` `P06`, Sec 2.2 (`Signalsmith-Audio/dsp @ ca390d2`, `perf.h`).
- **Why Best Practice**:
  1. *Correctness*: Valid inside finite-guaranteed spectral/FFT blocks (paired with finite-input sanitization at callback entry).
  2. *Security*: Avoids unpredictable NaN-recovery branch spikes inside Debug/unoptimized builds.
  3. *Performance*: Replaces `std::complex<T>` NaN/Inf recovery branches with explicit 4-multiply real/imag math (`conjugate` selected at compile time), unlocking full SIMD vectorization. Uses a **hybrid pipeline**: contiguous block/SIMD processing for linear EQ, FIR/FFT, mixers, and oversampling up/down; scalar sample-by-sample strictly inside 0-delay nonlinear feedback loops (`ZDF`/`WDF`/`ADAA`).
  4. *Maintainability*: Keeps vectorizable and feedback-dependent stages cleanly separated.
  5. *Cost/Licensing*: High CPU utilization without sacrificing analog 0-delay feedback accuracy.
- **Why Not Alternatives**: Forcing block delay into nonlinear feedback loops degrades resonance; running linear stages sample-by-sample wastes SIMD width.

### `BP-07`: Hard RT Callback Rules, SPSC/PDC Smoothing & `Q31` `2.62` Headroom `[+]`
- **Evidence**: `INV-022/02` `P08`, `P09`, `P10` (`ARM-software/CMSIS-DSP @ 6c27d38`, `arm_biquad_cascade_df1_q31.c`; `Signalsmith-Audio/dsp`, `rates.h`); Subjects B & C.
- **Why Best Practice**:
  1. *Correctness*: Audio thread performs **zero** heap alloc/free, **zero** blocking mutexes, **zero** file/network/console I/O, and **zero** uncaught exceptions. UI/control threads communicate exclusively via **lock-free SPSC ring buffers**, atomic parameter stores, and off-thread reclamation. Parameter changes ramp smoothly per sample (1-pole LP or linear ramp across the buffer) with sub-block (`16--32` samples) coefficient updates to kill zipper noise. Fixed-point `Q31` biquads (`2.62` accumulator, **1 guard bit only**) scale inputs down into **`[-0.25, +0.25)`** (`2+` headroom bits) to eliminate wrap clicks.
  2. *Security*: Pre-allocated buffers and bounded loops enforce deterministic memory and latency limits.
  3. *Performance*: Eliminates priority inversion and lock contention across high-priority audio threads.
  4. *Maintainability*: Explicitly reports total algorithmic delay (`lookahead + FIR (L-1)/2 + FFT hop`) to the host DAW for Plugin Delay Compensation (**PDC**).
  5. *Cost/Licensing*: Non-negotiable reliability baseline for pro audio and embedded DSP.
- **Why Not Alternatives**: Mutexes cause priority inversion; unscaled `Q31` cascades wrap loudly (see `AP-03`).

```cpp
// Original illustrative example: finite-state guard + per-sample ramp skeleton
void ProcessAudioBlock(float* buf, size_t n, float target_gain, float& current_gain) noexcept {
    ScopedFtzDaz ftz;
    const float step = (n > 0) ? (target_gain - current_gain) / static_cast<float>(n) : 0.0f;
    for (size_t i = 0; i < n; ++i) {
        current_gain += step;
        float x = std::isfinite(buf[i]) ? buf[i] : 0.0f; // Block NaN/Inf entering feedback
        buf[i] = x * current_gain;
    }
}
```

### `CP-01`: Linear-Phase FIR vs Minimum-Phase IIR Oversampling (`2x--4x` + ADAA) `[ ]`
- **Evidence**: `INV-022/02` `P07`, `P11` (`Signalsmith-Audio/dsp @ ca390d2`, `rates.h`).
- **Apply Only When**:
  - **Linear-phase Kaiser-sinc FIR (`2x--4x`)**: mixing/mastering plugins preserving transient phase alignment (must report `(L - 1) / 2` latency for host PDC; watch pre-ringing on sharp drums).
  - **Minimum-phase halfband IIR**: live guitar/synth monitoring demanding near-zero algorithmic latency (tolerating phase shift).
  - Pair either mode with **Antiderivative Anti-Aliasing (`ADAA`)** on steep clippers/waveshapers.
- **Do NOT Apply When**: Enabling high-order linear-phase FIR oversampling in zero-latency live monitoring paths without exposing a toggle.
- **Why Conditional (5-Pillar Trade-Off)**: Trades transient phase linearity and pre-ringing against algorithmic latency and CPU cost.

### `CP-02`: Runtime Polymorphic `wdf/` vs Static Templated `wdft/` `[ ]`
- **Evidence**: `INV-022/02` `P12` (`Chowdhury-DSP/chowdsp_wdf @ 3c9265b`).
- **Apply Only When**: Building modular, user-editable circuit graphs where topology changes at runtime. Perform **all** node allocations, rewiring, and impedance initialization on a non-audio background thread and swap onto the audio thread via lock-free double-buffering / atomic pointer handoff.
- **Do NOT Apply When**: Circuit topology is fixed at compile time (always prefer `wdft/` from `BP-01`).
- **Why Conditional (5-Pillar Trade-Off)**: Trades dynamic patchability against indirect-call overhead and extra lifecycle management.

---

## 4. Non-Best-Practices & Anti-Patterns ([-])

### `AP-01`: Unbounded Newton-Raphson, Heap Alloc, Locks, or `libfixmath` Caches in `processBlock()` `[-]`
- **Evidence**: `INV-022/02` `P13` (contrasted with `P01`/`P02`/`P09`); Subject B [`simd-vectorization-and-fast-approximations.md`](../../hardware/arithmetic/simd-vectorization-and-fast-approximations.md) (`AP-03`).
- **What It Looks Like**: Running un-capped Newton-Raphson loops per sample, calling `malloc`/`new`/`Vec::push`/`std::mutex::lock`/`printf` inside `processBlock()`, or compiling `libfixmath` without `-DFIXMATH_NO_CACHE`.
- **Why It Is a Bad Practice**: Divergent loops blow WCET deadlines; mutexes cause priority inversion; syscalls/allocs stall the OS audio thread (xruns); unsynchronized 4096-entry static memoization caches tear `(index, value)` reads on multi-core MCUs/ISRs.
- **Replace With**: Closed-form Wright Omega (`BP-02`) or strictly capped solver iterations, pre-allocated scratch buffers in `prepareToPlay()`, lock-free SPSC queues (`BP-07`), and `-DFIXMATH_NO_CACHE`.

### `AP-02`: Missing `FTZ`/`DAZ` & Unchecked `NaN`/`Inf` Feedback Poisoning `[-]`
- **Evidence**: `INV-022/02` `P14` (`Signalsmith-Audio/dsp`, `perf.h`); Subject B [`numeric-formats-and-hardware-precision.md`](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md).
- **What It Looks Like**: Skipping CSR/FPCR denormal flushing at callback entry or feeding unvalidated audio samples directly into recursive IIR/WDF/reverb state variables.
- **Why It Is a Bad Practice**: Quiet decaying tails drift into subnormals and trigger **10x--100x CPU traps**; a single `NaN` or `Inf` entering a recursive state permanently latches silence or ear-damaging full-scale noise bursts.
- **Replace With**: Wrap callbacks in RAII `StopDenormals` (`BP-05`) and sanitize non-finite inputs/states (`std::isfinite` reset to `0.0f` before feedback).

### `AP-03`: Unscaled `Q31` Biquad Cascades Causing Wrap-Around Clicks `[-]`
- **Evidence**: `INV-022/02` `P08`, `P14` (`ARM-software/CMSIS-DSP @ 6c27d38`, `arm_biquad_cascade_df1_q31.c`); Subject B [`numeric-formats-and-hardware-precision.md`](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md) (`BP-04`).
- **What It Looks Like**: Passing full-scale `[-1.0, +1.0)` signals directly into `arm_biquad_cascade_df1_q31` without headroom attenuation.
- **Why It Is a Bad Practice**: The `2.62` 64-bit accumulator has only **1 guard bit** and **wraps around** instead of saturating when 5 MACs overflow, flipping `+1.0` abruptly to `-1.0` as loud full-scale glitch clicks.
- **Replace With**: Attenuate inputs by `>= 2` bits (`[-0.25, +0.25)`) before `Q31` biquads, or use saturating MACs / `f32` where an FPU exists (`BP-07`).

---

## 5. Production Hardening & Review Checklist

- [ ] Fixed-topology WDFs use compile-time `wdft/` (`BP-01`); any runtime `wdf/` graph swaps double-buffered off-thread (`CP-02`).
- [ ] Nonlinear diode/clipper stages use closed-form Wright Omega with Estrin polynomials or strictly iteration-capped solvers (`BP-02`, `AP-01`).
- [ ] Non-tree analog bridges/tone stacks use stack-allocated aligned `RootRtypeAdaptor` matrices (`BP-03`).
- [ ] Coupled parameter updates run inside RAII `ScopedDeferImpedancePropagation` (`BP-04`).
- [ ] Every audio `processBlock()` starts with RAII `FTZ`/`DAZ` save/restore (`x86 0x8040`, `ARM64 FPCR.FZ`) and verifies unsupported ISAs (`BP-05`, `AP-02`).
- [ ] Callback executes zero heap allocations, zero blocking locks, zero syscalls/logging, and zero uncaught exceptions (`BP-07`, `AP-01`).
- [ ] Non-finite (`NaN`/`Inf`) samples are blocked and recursive feedback states reset cleanly on fault (`AP-02`).
- [ ] Linear/spectral stages process contiguously in blocks with branchless complex math; 0-delay feedback loops stay sample-wise (`BP-06`).
- [ ] `2x--4x` oversampling offers a latency-aware mode (`linear-phase FIR` vs `min-phase IIR`) and reports exact PDC delay (`CP-01`, `BP-07`).
- [ ] `Q31` biquad cascades enforce `[-0.25, +0.25)` input headroom (`AP-03`), and any `libfixmath` usage defines `-DFIXMATH_NO_CACHE` (`AP-01`).

---

## 6. Source Citations

- [`../methodology.md`](../../methodology.md) -- Stage 3 5-Pillar Justification Rubric, classification criteria, and layout.
- `INV-022/02` (`02-analog-circuit-modeling-and-realtime-native.md`) -- Attributed patterns `P01`--`P14` (`Chowdhury-DSP/chowdsp_wdf`, `Signalsmith-Audio/dsp`, `ARM-software/CMSIS-DSP`).
- [`../hardware-arithmetic/numeric-formats-and-hardware-precision.md`](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md) -- Subject B `DAZ`/`FTZ` `DenormalMode` and fixed-point saturation/headroom.
- [`../hardware-arithmetic/simd-vectorization-and-fast-approximations.md`](../../hardware/arithmetic/simd-vectorization-and-fast-approximations.md) -- Subject B Estrin ILP and `FIXMATH_NO_CACHE`.
- [`../multi-language-engineering/c-cpp-and-rust-native.md`](../../c-cpp/core/c-cpp-native.md) -- Subject C RAII, zero-copy ownership, and lock-free native boundaries.
