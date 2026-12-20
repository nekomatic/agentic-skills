# 03. SIMD Voice Packing, Denormal Guards & Fixed-Point DSP

## Contents

- [1. RAII Denormal Flushing (`FTZ` / `DAZ` / `FPCR.FZ`)](#1-raii-denormal-flushing-ftz--daz--fpcrfz)
- [2. Structure-of-Arrays (SoA) 4-Voice SIMD Packing](#2-structure-of-arrays-soa-4-voice-simd-packing)
- [3. First-Order ADAA Soft Clipper](#3-first-order-adaa-soft-clipper)
- [4. Embedded STM32 `Q15` / `Q31` Headroom Rules](#4-embedded-stm32-q15--q31-headroom-rules)

## 1. RAII Denormal Flushing (`FTZ` / `DAZ` / `FPCR.FZ`)

Subnormal floats (`< 1e-38`) inside decaying IIR/FDN tails cause severe CPU
stalls on both x86_64 and ARM64. Save and restore FPU flags via RAII on
audio-callback entry:

- **x86_64 (`SSE2`)**: set `MXCSR` bits `0x8040u` (`FTZ` + `DAZ`) on entry,
  restore saved `prevMxcsr` in destructor.
- **ARM64 (`AArch64`)**: set `FPCR` bit `24` (`FZ`) on entry, restore saved
  `prevFpcr` in destructor.
- Never mutate global FPU flags permanently without restoring them before
  returning control to the DAW/host thread.

## 2. Structure-of-Arrays (SoA) 4-Voice SIMD Packing

Pack 4 polyphonic voices into aligned `float[4]` lanes (`__m128`,
`float32x4_t`, or Rust `f32x4`) so filter updates and parameter smoothers
execute branchlessly across SIMD lanes. Avoid Array-of-Structures (AoS) loops
when lanes share identical control math.

## 3. First-Order ADAA Soft Clipper

For smooth continuous nonlinearities such as `tanh(x)`, use the exact first
antiderivative `F1(x) = |x| + log1p(exp(-2|x|)) - ln(2)` and switch to
`tanh(0.5 * (x + xPrev))` whenever `|x - xPrev| < 1e-5f`.

## 4. Embedded STM32 `Q15` / `Q31` Headroom Rules

- Use `int32_t` (`34.30`) or `int64_t` accumulators with guard bits during
  `Q15` / `Q31` MAC loops.
- Saturate (`__SSAT`) before narrowing back to `int16_t` DAC output to prevent
  harsh wrap-around distortion.
- Process fixed `32`--`64` sample DMA half-buffer blocks to amortize interrupt
  entry while keeping round-trip latency under `1.5 ms` at `48 kHz`.
