# 00. Upstream Licenses & Real-Time Audio Contracts

## Contents

- [1. Upstream License Compatibility Matrix](#1-upstream-license-compatibility-matrix)
- [2. Real-Time Thread Safety Rules](#2-real-time-thread-safety-rules)
- [3. DSP Core vs. Format Wrapper Separation](#3-dsp-core-vs-format-wrapper-separation)

## 1. Upstream License Compatibility Matrix

| Ecosystem / Library | License | Reuse Rule |
| --- | --- | --- |
| `NIH-Plug` (Rust) | `ISC` | Permissive; keep attribution |
| `DPF` (DISTRHO, C++) | `ISC` | Permissive; keep attribution |
| `iPlug2` (C++/Obj-C) | `WDL Permissive` | Permissive; keep attribution |
| `chowdsp_utils` (C++) | Per-module `BSD-3` / `MIT` | Check individual module header |
| `jsusfx` (EEL2) | `Apache-2.0` | Permissive; keep attribution |
| `pichenettes/eurorack` | `MIT` per-module headers | Verify per-module folder |
| `JUCE`, `Surge`, `Vital`, `HISE`, `VCV Rack`, `SuperCollider`, `Deluge` | **`GPLv3`** (some dual commercial) | Conceptual study only for non-GPL code |

## 2. Real-Time Thread Safety Rules

1. Pre-allocate all buffers, delay lines, FFT plans, and voice pools inside
   `prepareToPlay` / `initialize` before audio streaming begins.
2. Never allocate or free memory, acquire locks/mutexes, wait on condition
   variables, log synchronously, or perform file/network I/O in `processBlock`
   / `process`.
3. Communicate UI/host parameter changes over lock-free atomics or SPSC ring
   buffers; smooth stepped changes inside the audio thread.
4. Flush subnormals/denormals using an RAII guard on audio-callback entry and
   restore CPU FPU flags before returning to the host.

## 3. DSP Core vs. Format Wrapper Separation

Keep sample-processing kernels free of `VST3`, `CLAP`, `LV2`, `AU`, or
`VCV Rack` SDK headers. Pass plain channel slice pointers/spans, sample rate,
and smoothed parameter values so the same kernel compiles cleanly for desktop
plugins, headless tests, and embedded MCUs.
