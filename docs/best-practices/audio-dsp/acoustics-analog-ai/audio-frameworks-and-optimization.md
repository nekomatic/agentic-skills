# Audio Frameworks, DSP Topologies & Cross-Platform Optimization

- **Domain**: `audio-dsp`
- **Target Scope**: Real-time audio plugins (C++/Rust), standalone synths, Eurorack/STM32 firmware, and scriptable DSP hosts
- **Side**: Real-Time Audio Thread / Off-Thread Control & I/O
- **Justification Rubric**: [5-Pillar Methodology](../../methodology.md)
- **Primary Evidence**: `INV-039`, `INV-022`

## 1. Context & When to Apply

Apply these practices when designing real-time audio plugins (`JUCE`, `DPF`, `NIH-Plug`, `iPlug2`, `HISE`, `VCV Rack`), embedded synth firmware (`STM32`, `Deluge`), or reusable DSP kernels (`chowdsp_utils`, `Signalsmith-Audio/dsp`, `STK`). All snippets are clean-room original examples respecting upstream `GPLv3` vs permissive licenses.

## 2. Decision & Justification Matrix ([+] vs. [ ] vs. [-])

| ID | Status | Practice / Pattern | Primary Pillars Driving Rating | Evidence |
| --- | --- | --- | --- | --- |
| `BP-01` | `[+]` | Enforce zero-alloc, lock-free `processBlock` with pre-allocated scratch buffers | Correctness, Performance, Ops/Cost | `INV-039/01` (`nih-plug`, `DPF`, `chowdsp_utils`) |
| `BP-02` | `[+]` | Smooth audio parameters with atomic targets & oversampling-aware `T60`/linear curves | Correctness, Performance, Maintainability | `INV-039/01` (`nih-plug` `smoothing.rs`, `DPF` `ValueSmoother.hpp`) |
| `BP-03` | `[+]` | Decouple pure DSP kernels from plugin format wrappers (`VST3`/`CLAP`/`LV2`/`Rack`) | Maintainability, Portability, Ops/Cost | `INV-039/01` (`chowdsp_utils`, `Signalsmith-Audio/dsp`) |
| `BP-04` | `[+]` | Guard audio callbacks with RAII `FTZ`/`DAZ` denormal flushing (`ScopedDenormalDisable`) | Performance, Correctness | `INV-039/03` (`DPF`, `INV-022/02`) |
| `BP-05` | `[+]` | Pack polyphonic voices as SoA SIMD lanes (`float32x4` / `f32x4`) | Performance, Maintainability | `INV-039/03` (`Surge`, `Vital`, `VCV Rack`) |
| `CP-01` | `[ ]` | Use 1st/2nd-order ADAA instead of 4x--8x oversampling for smooth nonlinearities | Performance, Correctness | `INV-039/02`, `03` (`chowdsp_waveshapers`) |
| `CP-02` | `[ ]` | Use `Q15`/`Q31` fixed-point MACs with `int32_t`/`int64_t` accumulators on MCUs without FPU | Performance, Portability, Correctness | `INV-039/03` (`Mutable Instruments`, `CMSIS-DSP`) |
| `AP-01` | `[-]` | Heap allocation, mutex locking, or file I/O inside `processBlock` | Correctness, Security, Performance | `INV-039/01`, `INV-022/02` |
| `AP-02` | `[-]` | Copy-pasting `GPLv3` plugin code into permissive or commercial products | Ops/Licensing | `INV-039` (`JUCE`, `Surge`, `Vital`, `HISE`) |

## 3. Recommended Best Practices ([+]) & Conditional Patterns ([ ])

### `[+]` BP-01 & BP-02: Lock-Free Audio Thread & Oversampling-Aware Parameter Smoothing
- **Why Best Practice**: Eliminates priority inversion, xruns, and zipper noise without taking locks between UI/host automation and the audio callback.
- **Why Not Alternatives**: Unsmoothed step changes cause audible clicks; mutex-guarded parameter maps stall the real-time thread.

### `[+]` BP-04 & BP-05: RAII Denormal Guards & SoA SIMD Voice Packing
- **Why Best Practice**: Prevents 10x--100x subnormal CPU spikes in IIR/FDN tails while restoring host FPU state cleanly on exit, and maximizes SIMD lane utilization across polyphonic voices.

### `[ ]` CP-01: ADAA Waveshaping vs. Oversampling
- **Apply Only When**: The nonlinearity has a closed-form continuous antiderivative (`tanh`, hard/soft clip) and low-latency CPU budget matters.
- **Do NOT Apply When**: Discontinuous or stateful nonlinearities require full `2x`--`8x` polyphase/Kaiser-sinc oversampling.

## 4. Non-Best-Practices & Anti-Patterns ([-])

- **`[-]` AP-01: Audio-Thread Allocation or Locks**: Never allocate `std::vector`, `String`, or acquire `std::mutex` inside `processBlock`. Replace with pre-allocated rings (`DPF` `RingBuffer.hpp`, `sfizz` disk-streaming) and atomic/SPSC queues.
- **`[-]` AP-02: License Contamination**: Never copy code verbatim from `GPLv3`/`AGPLv3` repos (`JUCE`, `ZLEqualizer`, `Surge`, `Vital`, `HISE`, `SuperCollider`, `VCV Rack`, `DelugeFirmware`) into non-GPL targets.

## 5. Production Hardening & Review Checklist

- `[ ]` `processBlock` / `process()` performs zero heap allocations, locks, or syscalls.
- `[ ]` All cutoff, gain, and mix parameters are smoothed and scale with oversampling factor.
- `[ ]` RAII `FTZ`/`DAZ` denormal guard wraps the audio callback.
- `[ ]` Core DSP kernels compile standalone without `JUCE`/`VST3`/`Rack` headers.

## 6. Source Citations

- [5-Pillar Methodology](../../methodology.md)
- `INV-039`: INV-039 README
