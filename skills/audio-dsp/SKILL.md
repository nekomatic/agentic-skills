---
name: audio-dsp
description: >-
  Design, optimize, and host real-time and offline audio DSP across C++17/20,
  Rust, EEL2, and embedded STM32 Cortex-M MCUs. USE FOR: Cytomic TPT/SVF, ZDF
  ladder, biquad SOS, Wave Digital Filters, 1st/2nd-order ADAA waveshapers,
  Kaiser-sinc oversampling, PolyBLEP/MinBLEP oscillators, mip-mapped wavetables,
  FM synthesis, STK waveguides, SFZ disk-streaming samplers, FDN reverbs, RAII
  FTZ/DAZ/FPCR denormal guards, SoA 4-voice SIMD packing, Q15/Q31 fixed-point
  headroom, lock-free atomic parameter smoothing, and VST3/CLAP/LV2/Eurorack
  host contracts (NIH-Plug, DPF, iPlug2, JUCE, HISE, VCV Rack, SuperCollider,
  jsusfx). DO NOT USE FOR: compiler e-graph lowering, general C++ networking,
  or non-audio embedded reverse engineering.
license: MIT
compatibility: "C++17/20, Rust, ARM64 NEON, x86_64 SSE/AVX2, STM32 Cortex-M, EEL2; passive reference skill"
metadata:
  style: tech
  domain: audio-dsp
---

# Audio DSP Algorithms, Real-Time Optimization & Frameworks

This collective skill consolidates language-agnostic audio DSP algorithms,
cross-platform real-time optimization techniques (x86_64 SSE/AVX2, ARM64 NEON,
Rust SIMD, STM32 fixed-point), and plugin/host/firmware architectural contracts
into one self-contained reference.

## Real-Time & Licensing Boundary

- **Real-time thread contract**: Inside `processBlock` / `process`, never
  allocate or free heap memory, lock mutexes, call blocking OS APIs, perform
  file/network I/O, or throw exceptions. Pre-allocate all buffers, delay lines,
  and voice pools in `prepareToPlay` / `initialize`.
- **Separate math from format wrappers**: Keep pure DSP kernels independent of
  `VST3`, `CLAP`, `LV2`, `AU`, or `VCV Rack` host glue so algorithms port
  cleanly across desktop plugins, Eurorack, and microcontrollers.
- **License hygiene**: Upstream ecosystems carry mixed licenses -- `DPF` and
  `NIH-Plug` are **ISC**, `iPlug2` is **WDL Permissive**, `chowdsp_utils` is
  per-module **BSD-3/MIT**, `jsusfx` is **Apache-2.0**, whereas `JUCE`,
  `Surge`, `Vital`, `HISE`, `VCV Rack`, `SuperCollider`, and `Deluge` are
  **GPLv3** (or dual commercial). Never copy `GPLv3` code verbatim into
  non-GPL products; study patterns conceptually and implement clean-room.

Read [00_dsp_licenses_and_rt_contracts.md](references/00_dsp_licenses_and_rt_contracts.md)
for the complete license matrix and real-time audio safety rules.

## How to Use This Skill

1. Confirm target platform (desktop x86_64/ARM64 plugin vs. STM32 MCU vs.
   scriptable DSL), sample-rate/oversampling factor, and license policy.
2. Open the **single most specific** reference file from the **Capability
   Index** below. Do not bulk-read every reference at once.
3. For minimal lock-free C++ and Rust starter shapes, inspect
   [examples/README.md](examples/README.md).
4. Walk the **Pre-Flight Checklist** at the end of this file before declaring
   any DSP kernel or audio-callback change done.

## Mental Model (6 Invariants You Must Hold)

1. **Modulated filters need energy-stable topologies.** Naive Direct Form I/II
   biquads blow up or click under fast audio-rate cutoff/Q modulation; prefer
   **Cytomic TPT/SVF** or **ZDF ladders**.
2. **Band-limit every discontinuity and nonlinearity.** Un-band-limited
   saw/square oscillators and raw `tanh`/hard-clip shapers fold harmonics back
   across Nyquist. Apply **PolyBLEP/MinBLEP**, **1st/2nd-order ADAA**, or
   **2x--8x Kaiser-sinc oversampling**.
3. **Subnormals stall audio threads.** Decaying IIR/FDN tails drift below
   `1e-38` and cause 10x--100x CPU spikes. Guard callback entry with an **RAII
   denormal guard** (`MXCSR` `FTZ`/`DAZ` on x86_64, `FPCR.FZ` on ARM64) and
   restore flags on exit.
4. **Pack polyphonic voices as SoA.** Structuring 4 voices as `float[4]` lanes
   (`__m128` / `float32x4_t` / `f32x4`) enables branchless SIMD auto-
   vectorization compared to AoS layouts.
5. **Scale smoothers and guard fixed-point headroom.** Scale parameter-smoothing
   time constants with oversampling factor (`T60` exponential or atomic
   `Smoother`). In `Q15`/`Q31` MAC loops, accumulate in `int32_t` (`34.30`) or
   `int64_t` with guard bits and saturate (`__SSAT`) before narrowing to DAC
   output.
6. **Decouple UI/disk I/O with lock-free SPSC rings.** Stream sample tails and
   UI parameter updates over lock-free atomics/ring buffers so the audio
   thread never waits on disk, locks, or allocation.

## Capability Index

- [00_dsp_licenses_and_rt_contracts.md](references/00_dsp_licenses_and_rt_contracts.md):
  Upstream license matrix (`ISC`, `MIT`, `Apache-2.0`, `BSD-3`, `WDL`,
  `GPLv3`), real-time thread invariants, and DSP-vs-wrapper separation.
- [01_filters_and_nonlinearities.md](references/01_filters_and_nonlinearities.md):
  Cytomic TPT/SVF, ZDF 4-pole ladder (Newton-Raphson / Mystran), biquad SOS
  cascades, Wave Digital Filters (`WDF`), 1st/2nd-order ADAA with epsilon
  fallback, and polyphase/Kaiser-sinc oversampling.
- [02_synthesis_samplers_and_fdn_reverbs.md](references/02_synthesis_samplers_and_fdn_reverbs.md):
  PolyBLEP/MinBLEP oscillators, mip-mapped FFT wavetables, FM/phase
  modulation, digital waveguides/Karplus-Strong/modal resonators, SFZ
  disk-streaming samplers, and FDN reverbs (prime delays + unitary matrices).
- [03_simd_denormals_and_fixed_point.md](references/03_simd_denormals_and_fixed_point.md):
  RAII `FTZ`/`DAZ` and `FPCR.FZ` denormal guards, 4-voice SoA SIMD packing,
  clean-room 1st-order ADAA `tanh` clipper, STM32 `Q15`/`Q31` accumulator
  headroom, saturation, and `32`--`64` sample DMA buffering.
- [04_plugin_frameworks_eurorack_and_dsls.md](references/04_plugin_frameworks_eurorack_and_dsls.md):
  `NIH-Plug`, `DPF`, `iPlug2`, `JUCE`, and `HISE` comparison, `VCV Rack` and
  CV/DAC hardware bridges, `Mutable Instruments`/Deluge embedded firmware, and
  `SuperCollider`/`jsusfx` scriptable audio DSLs.

## Bundled Worked Examples

- Example index: [examples/README.md](examples/README.md)
  - `examples/cpp_rt_dsp/rt_dsp_skeleton.hpp`: Clean-room C++17/20 header
    combining `ScopedDenormalGuard`, `VoicePack4` SoA smoother,
    `AdaaTanhClipper`, and an atomic parameter target.
  - `examples/rust_rt_dsp/lockfree_dsp.rs`: Clean-room Rust skeleton with
    `AtomicU32`-backed float smoother, `VoicePack4` SoA step, `OnePoleSvf` TPT
    filter, and zero-alloc block processing.

## Common Task Workflows

1. **Choosing a filter or waveshaper**: Read `01` to pick TPT/SVF vs. ZDF vs.
   SOS vs. WDF and decide between ADAA vs. 2x--8x oversampling.
2. **Designing a synth or reverb**: Read `02` for PolyBLEP/wavetable/FM,
   lock-free disk streaming, and prime-length unitary FDN reverbs.
3. **Fixing CPU spikes or embedded distortion**: Read `03` for RAII denormal
   guards, SoA SIMD packing, and `Q15`/`Q31` accumulator saturation.
4. **Hosting across plugin/Eurorack/MCU targets**: Read `04` to keep DSP
   cores format-agnostic with lock-free UI-to-audio parameter smoothing.

## Pre-Flight Checklist Before Declaring Work Done

- [ ] Zero heap allocation, mutex locking, blocking I/O, or exceptions inside
  `processBlock` / `process`.
- [ ] RAII denormal guard (`FTZ`/`DAZ` or `FPCR.FZ`) active on callback entry
  and restored on exit.
- [ ] Modulated filters use TPT/SVF or ZDF (not unsmoothed Direct Form I/II
  biquads); oscillators and waveshapers apply PolyBLEP, ADAA, or oversampling.
- [ ] Polyphonic voices packed as SoA (`float[4]`) where SIMD lanes exist.
- [ ] `Q15`/`Q31` loops use widened accumulators (`int32_t`/`int64_t`) and
  saturate before narrowing; DMA blocks sized `32`--`64` samples for `< 1.5 ms`
  at `48 kHz`.
- [ ] Parameter smoothers scale time constants with oversampling factor and use
  lock-free atomics/SPSC rings.
- [ ] Upstream license compatibility confirmed (zero verbatim copy from `GPLv3`
  sources into non-GPL products).

## Conventions Used Across This Skill

- **TPT / SVF**: Topology-Preserving Transform / State Variable Filter.
- **ZDF**: Zero-Delay Feedback filter topology.
- **ADAA**: Antiderivative Anti-Aliasing.
- **FDN**: Feedback Delay Network algorithmic reverb.
- **SoA**: Structure of Arrays memory layout for branchless SIMD.
- Examples are minimal clean-room skeletons, not buildable plugin projects.
