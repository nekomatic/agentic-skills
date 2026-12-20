# Audio DSP, Acoustics & Time / Frequency / Quefrency Best Practices

| Field | Value |
| --- | --- |
| **Domain** | `audio-dsp-and-acoustics` (Subject E, `INV-022` Doc 1/3) |
| **Target Scope** | Acoustics, psychoacoustics, time-domain filters/delays, STFT/MRFFT/phase-vocoder resynthesis, quefrency-domain cepstrum vs spectrum, fixed-point (`Q15`/`Q31`) vs `f32`, and cross-platform audio I/O |
| **Side** | Real-Time Native Audio / DSP Libraries / Offline MIR & AI Audio Prep |
| **Stage 4 Skills** | Deferred (knowledge & examples only per multi-subject policy) |
| **Justification Rubric** | [methodology.md](../../methodology.md) (5-Pillar Rubric) |
| **Primary Evidence** | `INV-022/01` (`P01`--`P15`, Section 2) |
| **Upstream Subjects** | [numeric-formats-and-hardware-precision.md](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md) (`BP-04`, `BP-06`, `CP-01`), [simd-vectorization-and-fast-approximations.md](../../hardware/arithmetic/simd-vectorization-and-fast-approximations.md) (`BP-08`), [c-cpp-and-rust-native.md](../../c-cpp/core/c-cpp-native.md) |

---

## 1. Context & When to Apply

Use this guide when designing audio filters, reverbs, delay lines, spectral/phase-vocoder effects, pitch/formant/MFCC extractors (**cepstrum vs spectrum**), fixed-point MCU audio loops (`Q15`/`Q31`), or cross-platform audio I/O callbacks. It distills **`INV-022` Slice 1 (`P01`--`P15`)**, inheriting **Subject B** precision/denormal safety and **Subject C** native ownership/zero-copy discipline.

**Scope & license hygiene**: Stage 4 skills for Subject E are **deferred**. All snippets below are minimal, original, license-clean C/C++/Rust illustrations; upstream SHAs are recorded in `INV-022/01`.

---

## 2. Decision & Justification Matrix (`[+]` vs. `[ ]` vs. `[-]`)

| ID | Status | Pattern / Decision | Primary Evidence | 5-Pillar Summary (Correctness / Sec / Perf / Maint / Ops) |
| --- | --- | --- | --- | --- |
| `BP-01` | `[+]` | `f64` filter-design setup -> `f32`/`Q` runtime state + `vicanek` matched EQ | `P01`, `P03` (`Signalsmith/filters.h`) | Eliminates sub-bass pole cancellation and Nyquist cramping at `44.1/48 kHz` |
| `BP-02` | `[+]` | Cytomic TPT/SVF for audio-rate modulation (static biquads only for fixed EQ) | `P02` (`fundsp/svf.rs`) | Unconditionally stable under fast cutoff/Q sweeps; simultaneous LP/HP/BP/notch |
| `BP-03` | `[+]` | `MRFFT` half-bin shift + `4x`-overlap `Hann^2`/Kaiser COLA STFT & `PDC` reporting | `P05`, `P06` (`spectral.h`, `resynth.rs`) | Uniform complex SIMD bins; amplitude-ripple-free reconstruction & host delay sync |
| `BP-04` | `[+]` | Floored Real/Power cepstrum (`log(max(\|X\|, eps))`), liftering & log-Mel MFCCs | `P07`, `P13` (Oppenheim & Schafer) | Linear source-filter separation without `-Inf`/`NaN` silence explosions |
| `BP-05` | `[+]` | Power-of-two `& mask` non-copyable delay buffers + per-sample parameter smoothing | `P08`, `P14` (`Signalsmith/delay.h`) | Single-cycle wrap (zero modulo UB); prevents heap copies and zipper clicks |
| `BP-06` | `[+]` | Orthogonal FDN mixing (`Householder` `2N` / `Hadamard` `O(N log N)`) | `P09` (`Signalsmith/mix.h`) | Energy-preserving zero-alloc reverb diffusion replacing $O(N^2)$ matrix multiplies |
| `BP-07` | `[+]` | Phase-vocoder peak locking + transient phase resets | `P12` (`fundsp`, Laroche & Dolson) | Prevents metallic phasiness and drum transient smearing during pitch/time stretch |
| `BP-08` | `[+]` | `cpal` `I24`/`U24` 4B container separation & off-RT `DeviceChanged` rebuilds | `P11` (`cpal/sample_format.rs`, `traits.rs`) | Prevents buffer underruns/truncation on 24-bit audio and hot-plug crashes |
| `BP-09` | `[+]` | `BS.1770` `4x` `dBTP` true-peak metering, polyphase SRC & single-pass TPDF dither | `P15` (ITU-R BS.1770-4, `rates.h`) | Catches inter-sample peaks and removes truncation distortion on final quantization |
| `CP-01` | `[ ]` | Time vs Frequency vs Quefrency (Cepstrum vs Spectrum) domain selection | `INV-022/01` Section 2 | Match representation to latency budget, convolution behavior, and phase needs |
| `CP-02` | `[ ]` | Scoped RAII `FTZ`/`DAZ` save/restore on both x86 `MXCSR` & ARM64 `FPCR.FZ` | `P10` (`fundsp/denormal.rs`), Subject B `CP-01` | Stops denormal CPU spikes without clobbering host rounding modes or skipping ARM64 |
| `CP-03` | `[ ]` | Complex cepstrum (phase-preserving) vs Real/Power cepstrum | `P07`, `P13` | Use complex cepstrum only when full phase inversion is required and guarded |
| `AP-01` | `[-]` | Unscaled full-range `Q31` in `CMSIS-DSP` `df1_q31` (`2.62` single-guard-bit wrap!) | `P04` (`arm_biquad_cascade_df1_q31.c`) | Silent wrap-around pops; contrast safe `Q15` `34.30` accumulator (33 guard bits) |
| `AP-02` | `[-]` | Unfloored `log(\|X\|)` & naive complex-cepstrum phase unwrap on silent bins | `P13`, Subject B `BP-06` | Produces `-Inf`/`NaN` buffers and $2\pi$ impulse artifacts across quefrencies |
| `AP-03` | `[-]` | Hard-coded `MXCSR` overwrite (no save/restore) & audio-rate modulated DF1 biquads | `P02`, `P10` | Corrupts host FP control state and explodes filter poles under rapid sweeps |

---

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### `[+]` BP-01: `f64` Filter-Design Setup -> Runtime Precision (`P01`, `P03`)

- **Why Best Practice**: Compute all trigonometric, Bessel, bilinear, and `vicanek` matched-biquad filter coefficients in **`f64` (`double`)** at setup/control rate even when sample processing uses `f32` or `Q15`/`Q31`. For high-`Q` sub-bass filters (`25 Hz @ 96 kHz`), computing `1 + a1 + a2` in `f32` suffers catastrophic cancellation (**Subject B `BP-06`**) and shifts poles outside the unit circle. Clamp RBJ `cookbook` frequencies strictly `< 0.45 * fs` and prefer `vicanek` matched biquads for un-oversampled `44.1/48 kHz` mastering EQs.

### `[+]` BP-02: Cytomic TPT/SVF for Audio-Rate Modulation (`P02`)

- **Why Best Practice**: Use Andrew Simper's linear trapezoidal integrated **TPT/SVF** whenever cutoff or `Q` is modulated at audio rate (synth filters, dynamic EQs). Energy-preserving integrator states stay unconditionally stable under rapid parameter changes and produce simultaneous LP/HP/BP/notch outputs. Reserve DF1/DF2T biquad cascades for static or slowly updated EQ curves.

### `[+]` BP-03: `MRFFT` Half-Bin Shift, `4x` COLA STFT & `PDC` Reporting (`P05`, `P06`)

- **Why Best Practice**: Use a **Modified Real FFT (`MRFFT`)** half-bin shift so all `N/2` bins are uniformly complex (eliminating awkward real-only DC/Nyquist packing branches and aligning with interleaved SIMD lanes). Pair `75%+` overlap (`4x`) with **COLA-verified** analysis/synthesis windows (`Hann^2` or modified Kaiser) to avoid amplitude ripple, and report exact algorithmic latency (`window_len / sample_rate`) for DAW **Plugin Delay Compensation (`PDC`)**.

### `[+]` BP-04: Floored Real/Power Cepstrum, Liftering & MFCCs (`P07`, `P13`)

- **Why Best Practice**: For source-filter deconvolution ($x = e * h$), transform into **quefrency** ($q$, seconds/samples) via floored log-magnitude:
  $$c[q] = \mathcal{F}^{-1}\{\log(\max(|X[k]|, \varepsilon))\}$$
  Apply **low-quefrency liftering** ($q < 2\text{--}4\text{ ms}$) to isolate smooth spectral envelopes/formants, **high-quefrency peak picking** for missing-fundamental pitch (`F0`), and **log-Mel + DCT-II (MFCCs)** for compact speech/audio ML features (**Subject D**). Always floor $|X[k]|$ with $\varepsilon$ (e.g., `1e-10f`) so silence never emits `-Inf`/`NaN`.

```cpp
// Original minimal floored log-magnitude preparation before inverse FFT (cepstrum)
#include <algorithm>
#include <cmath>
#include <span>

inline void log_mag_floored(std::span<const float> mag, std::span<float> out,
                            float eps = 1e-10f) noexcept {
    for (std::size_t k = 0; k < mag.size(); ++k) {
        out[k] = std::log(std::max(mag[k], eps)); // Never emits -Inf on silent bins
    }
}
```

### `[+]` BP-05: Power-of-Two Delay Mask & Per-Sample Parameter Smoothing (`P08`, `P14`)

- **Why Best Practice**: Size circular delay buffers to a **power of two** and wrap with single-cycle bitwise AND (`(idx + offset) & (len - 1)` using `unsigned` wrap-around, zero modulo division or signed-overflow UB). Mark delay-buffer types non-copyable (`= delete` / non-`Clone` guard) to prevent accidental multi-MB heap copies on audio threads. Smooth gain, pan, cutoff, and delay changes per sample (one-pole lag or linear ramp) to eliminate zipper noise; match fractional interpolator order (Hermite for modulated chorus/flanger; windowed-sinc for static pitch-accurate delays).

### `[+]` BP-06: Orthogonal FDN Mixing (`Householder` / `Hadamard`) (`P09`)

- **Why Best Practice**: Build Feedback Delay Network (`FDN`) reverbs and spatializers with lossless, zero-allocation **`Householder`** ($2N$ ops) or **`Hadamard`** ($O(N \log N)$ butterfly ops scaled by $1/\sqrt{N}$) mixing matrices instead of dense $O(N^2)$ matrix-vector products.

### `[+]` BP-07: Phase-Vocoder Peak Locking & Transient Resets (`P12`)

- **Why Best Practice**: When modifying STFT magnitudes or hop ratios, propagate wrapped instantaneous phase advances *paired with* vertical **phase-locking around spectral peaks** and **transient phase resets** on percussive onsets (or hybrid transient-bypass / SMS residual splitting) to prevent metallic phasiness and smeared drums.

### `[+]` BP-08: `cpal` `I24`/`U24` Container Size & Off-RT Device Rebuilds (`P11`)

- **Why Best Practice**: Query supported audio stream configs dynamically and **never** compute byte buffer sizes via `bits_per_sample / 8`: `I24`/`U24` samples occupy **4-byte** (`i32`/`u32`) containers. Handle `DeviceChanged` / `DeviceNotAvailable` hot-plug errors by signaling a non-RT control thread to rebuild streams cleanly off the audio callback.

### `[+]` BP-09: `BS.1770` `4x` `dBTP`, Polyphase SRC & Single-Pass TPDF Dither (`P15`)

- **Why Best Practice**: Measure loudness with K-weighted **ITU-R BS.1770 / LUFS** and `4x` oversampled **True Peak (`dBTP`)** (plain sample peaks miss `+1` to `+3 dB` inter-sample DAC/codec clipping). Convert sample rates with anti-aliased polyphase low-pass SRC, and apply **TPDF dither** ($\pm 1$ LSB) *exactly once* during final downward bit-depth quantization (`f32 -> 16b/24b` PCM).

### `[ ]` CP-01: Domain Selection -- Time vs Frequency vs Quefrency (`INV-022/01` Section 2)

- **Apply Only When**: Picking the lightest domain for the task:
  - **Time (`0`-sample latency)**: IIR/SVF filters, dynamics, waveshaping, delays, `BS.1770` loudness.
  - **Frequency (`1` window latency)**: EQ, spectral denoising, phase vocoder, convolution reverb.
  - **Quefrency (`1` window + `log` + IFFT/DCT)**: **Cepstrum** (NOT spectrum) for homomorphic deconvolution (convolution -> addition), liftered formant envelopes, `F0` tracking, and MFCCs.

### `[ ]` CP-02: RAII Scoped `FTZ`/`DAZ` Across x86 & ARM64 (`P10`, Subject B `CP-01`)

- **Apply Only When**: Wrapping bounded audio callbacks to flush denormal silence tails (`50--150+` cycle traps).
- **Do NOT Apply When**: Globally at process startup or without restoring prior state. Save and restore **x86 `MXCSR`** (`FTZ | DAZ`) *and* **ARM64 `FPCR.FZ` (bit 24)** via an RAII guard so host rounding modes are preserved.

```rust
// Original minimal RAII guard sketch (save/restore x86 MXCSR or ARM64 FPCR.FZ)
// Always restore previous control word on Drop so host DAW rounding mode stays intact.
pub struct DenormalGuard { prev: u64 }
impl DenormalGuard {
    pub fn enter() -> Self { Self { prev: 0 /* read MXCSR or FPCR, OR FTZ|DAZ / FZ */ } }
}
impl Drop for DenormalGuard {
    fn drop(&mut self) { let _ = self.prev; /* restore exact saved control register */ }
}
```

### `[ ]` CP-03: Complex Cepstrum vs Real/Power Cepstrum (`P07`, `P13`)

- **Apply Only When**: Exact phase-preserving homomorphic reconstruction is mandatory (requiring linear-phase removal and robust phase unwrapping). Prefer Real/Power cepstrum everywhere else.

---

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### `[-]` AP-01: Unscaled Full-Range `Q31` in `CMSIS-DSP` `df1_q31` (`P04`)

- **What It Looks Like**: Passing full-scale `[-1.0, +1.0)` `Q1.31` audio directly into `arm_biquad_cascade_df1_q31` (`64b` **`2.62`** accumulator with only **1 guard bit**).
- **Why It Is a Bad Practice**: Unlike `df1_q15` (safe **`34.30`** accumulator with 33 guard bits and saturating output), `df1_q31` **wraps around silently on overflow**, injecting full-scale audible pops.
- **Replace With**: Attenuate inputs by `>= 12 dB` (`[-0.25, +0.25)`), use `df1_32x64_q31` wider accumulators, or explicitly saturate (**Subject B `BP-04`**).

### `[-]` AP-02: Unfloored `log(|X|)` & Naive Complex-Cepstrum Unwrap (`P13`)

- **What It Looks Like**: Computing `log(|X[k]|)` without a noise floor or calling `atan2` phase unwrapping blindly across near-zero bins.
- **Why It Is a Bad Practice**: Silent frames produce `-Inf`/`NaN` that permanently poison IFFT buffers; $2\pi$ wrap jumps inject impulsive artifacts across all quefrencies.
- **Replace With**: Floor magnitudes (`max(|X|, eps)`) before `log` (`BP-04`), check outputs for finiteness, and prefer Real/Power cepstrum when phase is unneeded.

### `[-]` AP-03: Hard-Coded `MXCSR` Overwrite & Audio-Rate DF1 Biquads (`P02`, `P10`)

- **What It Looks Like**: Calling `_mm_setcsr(0x9fc0)` without saving/restoring prior state (and omitting ARM64 `FPCR.FZ`, as in `fundsp/denormal.rs`), or sweeping DF1 biquad cutoffs at audio rate.
- **Why It Is a Bad Practice**: Silently resets host DAW rounding modes/flags, leaves Apple Silicon/ARM64 hosts vulnerable to denormal stalls, and drives DF1 poles into instability during rapid sweeps.
- **Replace With**: Cross-platform RAII `DenormalGuard` (`CP-02`) and Cytomic TPT/SVF (`BP-02`).

---

## 5. Production Hardening & Review Checklist

- [ ] Filter coefficients and windows computed in `f64`; `cookbook` clamped `< 0.45 * fs`; `vicanek` used for un-oversampled EQ (`BP-01`).
- [ ] Modulated filters use Cytomic TPT/SVF, never audio-rate DF1 biquads (`BP-02`, `AP-03`).
- [ ] Spectral FX use `MRFFT` + `4x` COLA windows and report exact latency for `PDC` (`BP-03`).
- [ ] Cepstral pipelines floor `|X[k]|` before `log` and use Real/Power cepstrum unless phase reconstruction is required (`BP-04`, `CP-03`, `AP-02`).
- [ ] Delay lines are power-of-two masked, non-copyable, and smooth control changes per sample (`BP-05`).
- [ ] Fixed-point `Q31` biquads guard against `2.62` wrap-around (`>= 12 dB` headroom or wider accumulator) (`AP-01`).
- [ ] Audio I/O separates `bits_per_sample` from container bytes (`I24`/`U24` = 4B) and rebuilds devices off-RT (`BP-08`).
- [ ] RAII `DenormalGuard` covers both x86 `MXCSR` and ARM64 `FPCR.FZ` (`CP-02`).
- [ ] Final delivery checks `BS.1770` `LUFS`/`4x` `dBTP` and applies TPDF dither exactly once (`BP-09`).

---

## 6. Source Citations

- Justification rubric: [methodology.md](../../methodology.md)
- Primary static research (`P01`--`P15`): `INV-022/01`
- Upstream Subjects B & C:
  - [numeric-formats-and-hardware-precision.md](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md)
  - [simd-vectorization-and-fast-approximations.md](../../hardware/arithmetic/simd-vectorization-and-fast-approximations.md)
  - [c-cpp-and-rust-native.md](../../c-cpp/core/c-cpp-native.md)
- Upstream provenance: `Signalsmith-Audio/dsp @ ca390d2` MIT, `ARM-software/CMSIS-DSP @ 6c27d38` Apache-2.0, `SamiPerttu/fundsp @ 5595840` MIT OR Apache-2.0, `RustAudio/cpal @ 1cf1fc7` Apache-2.0
