# 04. Plugin Frameworks, Virtual Eurorack, Firmware & Audio DSLs

## Contents

- [1. Cross-Framework Comparison](#1-cross-framework-comparison)
- [2. Virtual Eurorack & Hardware Bridges](#2-virtual-eurorack--hardware-bridges)
- [3. Embedded Firmware & Scriptable Audio DSLs](#3-embedded-firmware--scriptable-audio-dsls)

## 1. Cross-Framework Comparison

| Framework | License | Language | Key RT-Audio & Parameter Pattern |
| --- | --- | --- | --- |
| `NIH-Plug` | `ISC` | Rust | Lock-free atomic `Smoother<T>` (`Linear`, `Logarithmic`, `Exponential`, `OversamplingAware`) |
| `DPF` | `ISC` | C++ | `ExponentialValueSmoother` (`T60` `-60 dB` constant), `RingBuffer`, RAII `ScopedDenormalDisable` |
| `iPlug2` | `WDL Permissive` | C++ / Obj-C | Decoupled `IPlugProcessor` & `IPlugEditorDelegate` message queues (desktop/iOS/Web) |
| `JUCE` | `GPLv3` / Commercial | C++ | `AudioProcessor` / `APVTS` / `SmoothedValue` (study conceptually for non-GPL) |
| `HISE` | `GPLv3` | C++ | Modular scriptnode DSP graph + background disk-streaming sample pool |

Scale parameter-smoothing time constants by the active oversampling factor so
sweeps sound identical at 1x, 2x, 4x, and 8x.

## 2. Virtual Eurorack & Hardware Bridges

- **Virtual Eurorack (`VCV Rack`, GPLv3)**: processes sample-by-sample using
  `+/-5V` audio and `0-10V` / `1V/oct` CV conventions alongside `simd::float_4`
  polyphonic lanes.
- **Hardware / hybrid bridges**: map DAC/ADC CV/gate voltages to virtual Rack
  modules via SPI or shared memory.

## 3. Embedded Firmware & Scriptable Audio DSLs

- **STM32 Eurorack (`pichenettes/eurorack`, MIT headers)**: DMA half-buffer
  interrupts (`32`--`64` samples) keep round-trip latency `< 1.5 ms` at `48 kHz`.
- **`Deluge` (`GPLv3`)**: pairs fixed-point voice engines with SD-card sample
  streaming.
- **`SuperCollider` (`GPLv3`)**: isolates `sclang` control from the RT-safe
  `scsynth` UGen block graph via lock-free OSC command FIFOs.
- **`jsusfx` (`Apache-2.0`)**: compiles Jesusonic EEL2 scripts into `@block`
  and `@sample` hooks for embeddable user-scripted effects.
