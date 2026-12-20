# Synthesis, Resynthesis & Real-Time/Offline AI Audio (Subject E)

- **Domain**: `audio-dsp-and-acoustics` (Subject E -- **Deferred** Stage 4 skills; knowledge + examples only)
- **Target Scope**: Traditional synthesis/resynthesis, low-compute real-time neural DSP (`<1--5 ms` callbacks), and offline/chunked AI audio codecs and training pipelines
- **Side**: Hard Real-Time Audio Callback (C++/Rust) / Offline Training & Codec Workers (Python/GPU/NPU)
- **Justification Rubric**: [`../methodology.md`](../../methodology.md) (5-Pillar Rubric: Correctness/Concurrency, Security/Threat, Performance/Memory, Maintainability/Portability, Operational/Licensing/Cost)
- **Primary Evidence**: `INV-022/03` (`P01`--`P15`)
- **Upstream Subject B, C, D Links**: [`numeric-formats-and-hardware-precision.md`](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md), [`simd-vectorization-and-fast-approximations.md`](../../hardware/arithmetic/simd-vectorization-and-fast-approximations.md), [`c-cpp-and-rust-native.md`](../../c-cpp/core/c-cpp-native.md), [`cross-stack-and-local-cpu-npu-gpu-hosting.md`](../../ai-ml/pipelines-protocols-hosting/cross-stack-and-local-cpu-npu-gpu-hosting.md)
- **License Hygiene**: BSD-3-Clause (`jatinchowdhury18/RTNeural`), MIT (`sdatkinson/NeuralAmpModelerCore`, `descriptinc/descript-audio-codec`). Zero GPL/AGPL (`JUCE`/`faust`/`sst-filters`) copy; all snippets below are minimal, original illustrations.

---

## 1. Context & When to Apply

Apply this document when designing audio synthesizers, pitch/time/formant resynthesizers, real-time neural amplifier/effect plugins (`<1--5 ms` per `32--256`-sample buffer at `48 kHz`), or offline/streaming neural audio codecs (RVQGAN, DDSP, diffusion).

Core boundary:
- **Hard real-time thread (`RTNeural`, `NAMCore`)**: Zero heap allocations, zero locks, zero syscalls, zero blocking I/O, FTZ/DAZ subnormal flushing, pre-warmed recurrent states.
- **Offline / chunked AI audio (`DAC`, `DDSP`)**: Multi-resolution perceptual losses on GPU/NPU, explicit sample-rate validation, safe serialized weights (`safetensors`/JSON/ONNX) exported cleanly to native runtime workers.

---

## 2. Decision & Justification Matrix (`[+]` vs. `[ ]` vs. `[-]`)

| ID | Status | Pattern / Anti-Pattern | 5-Pillar Justification Summary | Primary Evidence |
| --- | :---: | --- | --- | --- |
| `BP-01` | `[+]` | Compile-time `ModelT` unrolling + `[[clang::realtime]]` static check | Eliminates virtual dispatch & heap indirection; catches alloc/lock bugs at compile time | `INV-022/03` `P01`, `P02` |
| `BP-02` | `[+]` | SIMD-aligned allocators (`xsimd`/`Eigen`) & `NAM_SAMPLE` (`f32`/`f64`) | Satisfies SIMD alignment cleanly; lets plugins trade throughput vs feedback headroom | `INV-022/03` `P03`, `P04` |
| `BP-03` | `[+]` | Off-thread `prewarm()`, scoped reset & block-oriented `process()` | Prevents startup pops/first-block spikes and amortizes dispatch over whole audio buffers | `INV-022/03` `P05`, `P06` |
| `BP-04` | `[+]` | RVQ (`quantizer_dropout`), `Snake1d` & multi-scale perceptual losses | Supports variable-bitrate codecs with periodic inductive bias & crisp harmonic fidelity | `INV-022/03` `P09`--`P11` |
| `BP-05` | `[+]` | Explicit `sample_rate` assertion guards on preprocess & reset | Fails fast instead of silently shifting pitch or corrupting spectral alignment | `INV-022/03` `P12` |
| `BP-06` | `[+]` | FTZ/DAZ subnormal flush, rational `FastTanh` & train->safe-weights->RT | Prevents 10x--100x denormal CPU spikes and decouples PyTorch training from RT threads | `INV-022/03` `P14`, `P15` |
| `BP-07` | `[+]` | Traditional synthesis/resynthesis selection matrix | Picks minimal-cost algorithm (`PolyBLEP`, FM, Wavetable, Modal, Granular, Vocoder) | `INV-022/03` Sec 2 |
| `CP-01` | `[ ]` | Dynamic `RTNeural::Model` vs. compile-time `ModelT` | Dynamic loads arbitrary user JSON topologies at the cost of virtual dispatch & heap setup | `INV-022/03` `P07` |
| `CP-02` | `[ ]` | Slimmable WaveNet adaptive channel/compute scaling | Lets constrained hosts downscale neural DSP cost dynamically under CPU pressure | `INV-022/03` `P06` |
| `CP-03` | `[ ]` | Hybrid DSP + local GPU/NPU sidecar worker for chunked AI audio | Keeps `<5 ms` audio thread isolated while offloading `20 ms+` AI transforms to ORT/OpenVINO | `INV-022/03` `P15` |
| `AP-01` | `[-]` | Per-sample virtual calls, heap allocs in `process()`, or skipped `prewarm()` | Triggers audio dropouts (xruns), audible transient clicks, and mis-tuned feedback states | `INV-022/03` `P08` |
| `AP-02` | `[-]` | Running heavy offline RVQGAN/diffusion decoders on RT audio callbacks | Shatters millisecond jitter budgets with unbounded latency spikes and thread contention | `INV-022/03` `P13` |
| `AP-03` | `[-]` | Training audio decoders on raw waveform MSE alone | Produces muffled high frequencies and phase-incoherent transients | `INV-022/03` `P11` |
| `AP-04` | `[-]` | Silent sample-rate mismatch or loading unverified pickle weights | Shifts pitch/formants silently and introduces deserialization RCE risk | `INV-022/03` `P12`, `P15` |

---

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### `BP-01` `[+]`: Compile-Time `ModelT` Graph & `[[clang::realtime]]` Contract

- **Evidence**: `jatinchowdhury18/RTNeural @ 197ff7c` (`RTNeural/ModelT.h` L32--L50, L335--L361; `config.h` L47--L49; `Model.h` L83).
- **Why Best Practice**: Encoding fixed layer topologies via `std::index_sequence` + `constexpr forEachInTuple` eliminates virtual calls and pointer chasing inside the audio callback. Decorating `forward()` with `RTNEURAL_REALTIME` (expanding to Clang `[[clang::realtime]]` where available) turns "zero alloc / zero lock" from a review hope into a **compile-time check**.
- **Why Not Alternatives**: Dynamic pointer-graph layers add branch misprediction and indirect call overhead per frame on tiny embedded models.

### `BP-02` `[+]`: SIMD-Aligned Allocators & Selectable `NAM_SAMPLE` Precision

- **Evidence**: `jatinchowdhury18/RTNeural @ 197ff7c` (`RTNeural/Model.h` L34, L102--L114); `sdatkinson/NeuralAmpModelerCore @ 98e6836` (`NAM/dsp.h` L18--L21).
- **Why Best Practice**: Aligning layer weights/buffers via `xsimd::aligned_allocator<T>` or `Eigen::aligned_allocator<T>` guarantees fault-free vectorized loads (consuming Subject B SIMD alignment). Exposing a compile-time `NAM_SAMPLE` switch (`float` vs. `double`) lets plugins balance 2x SIMD throughput (`f32`) against extra precision in recursive/nonlinear models (`f64`).
- **Why Not Alternatives**: Unaligned allocations risk slow split-line loads or crashes on strict SIMD targets.

### `BP-03` `[+]`: Off-Thread `prewarm()`, Scoped Reset & Block-Oriented `process()`

- **Evidence**: `sdatkinson/NeuralAmpModelerCore @ 98e6836` (`NAM/dsp.h` L23, L40--L53, L89--L115; `NAM/lstm.h` L17, L64, L85).
- **Why Best Practice**: Running `prewarm()` off-thread after `Reset(sampleRate)` settles recurrent LSTM/WaveNet states before live audio arrives, eliminating audible startup pops and first-block CPU spikes. Processing whole blocks (`process(in, out, num_frames)`) amortizes virtual dispatch across the buffer rather than paying per sample.
- **Original Minimal Snippet (C++)**:

```cpp
// Off-thread setup before activating live audio callback:
void prepare_model(AudioModel& model, double sample_rate_hz) {
    model.Reset(sample_rate_hz);
    model.prewarm(); // Settles recurrent/conv state off the real-time thread.
}
```

### `BP-04` `[+]`: Offline RVQ Neural Codecs, `Snake1d` & Multi-Resolution Losses

- **Evidence**: `descriptinc/descript-audio-codec @ c7cfc5d` (`dac/nn/quantize.py` L13--L34, L97--L113; `layers.py` L9--L27; `loss.py` L11, L142, L231, L330).
- **Why Best Practice**: `ResidualVectorQuantize` (`n_codebooks=9`, `codebook_size=1024`) with `quantizer_dropout` yields flexible variable-bitrate compression. `Snake1d` (`x + (1/alpha) * sin^2(alpha * x)`) injects periodic inductive bias tailored to waveforms. Pairing `L1Loss` with `MultiScaleSTFTLoss`, `MelSpectrogramLoss`, and adversarial `GANLoss` preserves crisp transients and harmonic structure.
- **Why Not Alternatives**: Fixed un-dropped codebooks lock deployment to one bitrate; waveform-only MSE produces dull, phase-smeared reconstructions.

### `BP-05` `[+]`: Explicit Sample-Rate Assertion Guards

- **Evidence**: `descriptinc/descript-audio-codec @ c7cfc5d` (`dac/model/dac.py` L147, L159--L167, L193--L201).
- **Why Best Practice**: Checking `sample_rate == self.sample_rate` explicitly at preprocessing entry fails fast with an actionable error instead of silently running a `44.1 kHz` model on `48 kHz` audio (pitch shift + broken cutoff frequencies).
- **Original Minimal Snippet (Python)**:

```python
def validate_sample_rate(actual_hz: int, expected_hz: int) -> None:
    if actual_hz != expected_hz:
        raise ValueError(f"Expected {expected_hz} Hz audio, got {actual_hz} Hz.")
```

### `BP-06` `[+]`: FTZ/DAZ Flush, Rational `FastTanh` & Hybrid Train -> Safe-Weights -> RT

- **Evidence**: `INV-022/03` `P14`, `P15`; Subject B [`numeric-formats-and-hardware-precision.md`](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md) (`CP-01`), [`simd-vectorization-and-fast-approximations.md`](../../hardware/arithmetic/simd-vectorization-and-fast-approximations.md) (`BP-01`, `BP-06`); Subject C [`c-cpp-and-rust-native.md`](../../c-cpp/core/c-cpp-native.md) (`BP-03`); Subject D [`cross-stack-and-local-cpu-npu-gpu-hosting.md`](../../ai-ml/pipelines-protocols-hosting/cross-stack-and-local-cpu-npu-gpu-hosting.md) (`BP-01`, `BP-05`).
- **Why Best Practice**: RAII-scoped FTZ/DAZ prevents denormal stalls in decaying IIR/LSTM tails; Caratheodory-Fejer / rational `FastTanh` removes expensive `libm` calls inside nonlinear activations. Train offline on GPU (`bf16`/`fp16` AMP), export verified safe formats (`safetensors`/JSON/ONNX), and execute live audio strictly in C++/Rust real-time kernels.

### `BP-07` `[+]`: Traditional Synthesis & Resynthesis Selection

- **Evidence**: `INV-022/03` Sec 2.
- **Why Best Practice**: Match algorithm cost and artifact profile directly to the sound target:
  - **Subtractive (`PolyBLEP`)**: Classic virtual-analog saw/square leads and basses (very low CPU).
  - **FM / PM**: Bells, keys, percussive timbres (watch extreme modulation-index aliasing).
  - **Wavetable**: Mip-mapped evolving digital pads/leads (low CPU).
  - **Additive / SMS**: Expressive harmonic instruments & morphing (medium--high CPU; track transient residuals).
  - **Physical Modeling**: Plucked strings, winds, mallets (enforce passivity / feedback `< 1.0`).
  - **Granular**: Ambient clouds & decoupled pitch/time (`5--100 ms` windows; smooth envelopes).
  - **Phase / Cepstral / LPC Vocoder**: Pitch/time-stretch and formant shifting (lock peaks / reset transients).

### `CP-01` `[ ]`: Dynamic `RTNeural::Model` vs. Compile-Time `ModelT`

- **Evidence**: `jatinchowdhury18/RTNeural @ 197ff7c` (`Model.h` L102--L114; `ModelT.h` L335; `INV-022/03` `P07`).
- **Apply Only When**: Loading arbitrary user-supplied JSON neural captures at runtime (where topology is unknown at compile time).
- **Do NOT Apply When**: Shipping fixed-topology factory plugins where `ModelT` eliminates virtual overhead.
- **Why Conditional**: Trades runtime flexibility against compile-time optimization and smaller dispatch footprint.

### `CP-02` `[ ]`: Slimmable WaveNet Adaptive Compute Scaling

- **Evidence**: `sdatkinson/NeuralAmpModelerCore @ 98e6836` (`NAM/wavenet/slimmable.h`, `INV-022/03` `P06`).
- **Apply Only When**: Targeting mobile/laptop hosts that need an eco/low-CPU fallback mode trading subtle harmonic fidelity for lower callback load.
- **Do NOT Apply When**: Fixed-hardware studio DSP appliances with ample single-core headroom.
- **Why Conditional**: Requires training/exporting slimmable weights and verifying loudness/tone continuity when switching widths.

### `CP-03` `[ ]`: Local GPU/NPU Sidecar for Chunked AI Audio

- **Evidence**: `INV-022/03` `P15`; Subject D [`cross-stack-and-local-cpu-npu-gpu-hosting.md`](../../ai-ml/pipelines-protocols-hosting/cross-stack-and-local-cpu-npu-gpu-hosting.md) (`BP-01`, `BP-05`).
- **Apply Only When**: Running larger chunked AI processors (stem separation, neural codecs, denoising) off the real-time callback behind lock-free ring buffers with explicit plugin delay compensation (PDC).
- **Do NOT Apply When**: Zero-latency live monitoring paths requiring `<5 ms` round-trip.
- **Why Conditional**: Offloading unlocks NPU/GPU throughput at the cost of fixed lookahead latency.

---

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### `AP-01` `[-]`: Per-Sample Virtual Calls, Heap Allocs in `process()`, or Missing `prewarm()`

- **What It Looks Like**: Calling virtual `layer->forward(x)` sample-by-sample, allocating scratch `std::vector`s inside `process()`, or skipping `Reset()`/`prewarm()` on sample-rate changes.
- **Why It Is a Bad Practice**: Verified in `INV-022/03` `P08` (`NAM/dsp.h` L89--L105; `RTNeural/config.h` L47). Causes priority inversion / xrun dropouts, audible startup clicks, and mis-tuned feedback filters.
- **Replace With**: Compile-time `ModelT` / block-oriented `process()`, pre-allocated SIMD-aligned scratch buffers, and off-thread `prewarm()` (`BP-01`--`BP-03`).

### `AP-02` `[-]`: Running Offline Heavy Models Directly on Real-Time Audio Callbacks

- **What It Looks Like**: Invoking multi-codebook RVQGAN (`DAC`) or diffusion decoders inside a `32--256`-sample callback.
- **Why It Is a Bad Practice**: Verified in `INV-022/03` `P13` (`dac/model/dac.py` L147--L201). Breaks millisecond jitter deadlines immediately and starves audio drivers.
- **Replace With**: Isolate offline/chunked AI audio behind bounded worker queues with explicit lookahead/PDC (`CP-03`).

### `AP-03` `[-]`: Training Audio Decoders on Raw Waveform MSE Alone

- **What It Looks Like**: Minimizing only time-domain `L2`/`MSE` loss when training neural synthesis or codec models.
- **Why It Is a Bad Practice**: Highlighted in `INV-022/03` `P11` (`dac/nn/loss.py`). Time-domain MSE penalizes imperceptible phase shifts while ignoring high-frequency spectral blur.
- **Replace With**: Combine `L1Loss`, `MultiScaleSTFTLoss`, `MelSpectrogramLoss`, and adversarial `GANLoss` (`BP-04`).

### `AP-04` `[-]`: Silent Sample-Rate Mismatch & Unverified Pickle Weights

- **What It Looks Like**: Skipping sample-rate validation before neural inference or loading arbitrary `.pt`/`.pkl` checkpoints inside user-facing plugins.
- **Why It Is a Bad Practice**: Verified in `INV-022/03` `P12`, `P15`. Mismatched rates shift pitch/formants silently; pickle deserialization executes arbitrary code.
- **Replace With**: Explicit sample-rate assertions (`BP-05`) and safe weight formats (`safetensors`/JSON/ONNX) with integrity checks (`BP-06`).

---

## 5. Production Hardening & Review Checklist

- [ ] Fixed-topology real-time neural models use compile-time unrolling (`ModelT`) and `[[clang::realtime]]` where supported.
- [ ] All real-time buffers/weights are SIMD-aligned (`xsimd`/`Eigen`) with zero heap allocations or locks in `process()`.
- [ ] `Reset(sampleRate)` and off-thread `prewarm()` run before enabling live playback and after every rate change.
- [ ] Real-time audio threads flush subnormals (RAII FTZ/DAZ) and use bounded approximations (`FastTanh`).
- [ ] Offline neural codecs assert exact `sample_rate`, use `quantizer_dropout` for multi-bitrate support, and train with multi-scale spectral/perceptual losses.
- [ ] Heavy offline AI models run strictly outside hard real-time callbacks behind lock-free queues + PDC.
- [ ] Exported weights use safe formats (`safetensors`/JSON/ONNX) -- zero pickle in end-user hosts.

---

## 6. Source Citations

- Rubric: [`../methodology.md`](../../methodology.md)
- Subject E Research: `INV-022/03` (`03-synthesis-resynthesis-and-ai-audio.md`) (`P01`--`P15`)
- Upstream Subject B, C, D Docs:
  - [`../hardware-arithmetic/numeric-formats-and-hardware-precision.md`](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md)
  - [`../hardware-arithmetic/simd-vectorization-and-fast-approximations.md`](../../hardware/arithmetic/simd-vectorization-and-fast-approximations.md)
  - [`../multi-language-engineering/c-cpp-and-rust-native.md`](../../c-cpp/core/c-cpp-native.md)
  - [`../ai-ml-and-local-hosting/cross-stack-and-local-cpu-npu-gpu-hosting.md`](../../ai-ml/pipelines-protocols-hosting/cross-stack-and-local-cpu-npu-gpu-hosting.md)
