# Cross-Stack & Local OS CPU/NPU/GPU AI Hosting (Subject D)

- **Domain**: `ai-ml-and-local-hosting` (Subject D -- **Deferred** Stage 4 skills; knowledge + examples only)
- **Target Scope**: Local OS CPU/NPU/GPU inference hosting for desktop apps, local daemons, and edge deployments across `.NET <= 10`, JVM, Rust/C++, and Python (Windows, macOS, Linux)
- **Side**: Desktop Client / Local Inference Daemon / Edge Service / Native Interop Boundary
- **Justification Rubric**: [`../methodology.md`](../../methodology.md) (5-Pillar Rubric: Correctness/Concurrency, Security/Threat, Performance/Memory, Maintainability/Portability, Operational/Licensing/Cost)
- **Primary Evidence**: `INV-021/03` (`P01`--`P16`)
- **Upstream Subject B, A, C Links**: [`numeric-formats-and-hardware-precision.md`](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md), [`simd-vectorization-and-fast-approximations.md`](../../hardware/arithmetic/simd-vectorization-and-fast-approximations.md), [`ast-compute-graphs-egraphs-and-mlir.md`](../../pl/compilers-types-vms/ast-compute-graphs-egraphs-and-mlir.md), [`bytecode-vms-jit-and-resumable-state-machines.md`](../../pl/compilers-types-vms/bytecode-vms-jit-and-resumable-state-machines.md), [`c-cpp-and-rust-native.md`](../../c-cpp/core/c-cpp-native.md)
- **License Hygiene**: MIT (`microsoft/onnxruntime`, `ggml-org/llama.cpp`, `dotnet/machinelearning`), MIT OR Apache-2.0 (`huggingface/candle`, `tracel-ai/burn`), Apache-2.0 (`deepjavalibrary/djl`, `openvinotoolkit/openvino`). All snippets below are minimal, original illustrations.

---

## 1. Context & When to Apply

Apply this document when embedding or hosting ML/DL/LLM models directly on user workstations, local background daemons, or edge appliances using Windows (DirectML, Windows ML/ONNX EP, QNN/OpenVINO NPU, CUDA), macOS (CoreML, Metal), or Linux (CUDA, ROCm, Vulkan, OpenVINO, OneDNN).

Core cross-subject invariants:
- **Subject B (`hardware-arithmetic/`)**: Pair block-scaled `Q4_K`/`IQ4_*`/`MXFP4`/`INT8`/`BF16`/`FP16` weights with explicit precision hints and quiet-NaN preservation; evaluate accuracy loss per task before enabling quantized KV caches.
- **Subject A (`compilers-types-and-vms/`)**: Leverage legality-checked graph optimization/fusion and EP sub-graph partitioning (`GraphOptimizationLevel`, OpenVINO `compile_model`), caching compiled blobs on disk to slash cold-start time.
- **Subject C (`multi-language-engineering/`)**: Treat untrusted model weights as hostile binary inputs -- prefer `safetensors`/GGUF/ONNX over pickle, verify SHA-256 before `mmap`, release off-heap/native tensors deterministically, and bound concurrent inference queues.

---

## 2. Decision & Justification Matrix (`[+]` vs. `[ ]` vs. `[-]`)

| ID | Status | Pattern / Anti-Pattern | 5-Pillar Justification Summary | Primary Evidence |
| --- | :---: | --- | --- | --- |
| `BP-01` | `[+]` | Ordered ONNX Runtime EP list, `GraphOptimizationLevel` & `FallbackToCpu` | Graceful hardware acceleration across diverse machines with verified native errors and CPU fallback | `INV-021/03` `P01`--`P03` |
| `BP-02` | `[+]` | Safe zero-copy model formats (`safetensors`, GGUF, ONNX) + pre-`mmap` SHA-256 | Eliminates pickle RCE and heap weight duplication while guarding integrity before mapping | `INV-021/03` `P07`, `P16` |
| `BP-03` | `[+]` | Layered VRAM offload (`n_gpu_layers`), flash attn & `Q4_K`/`MXFP4`/`BF16` | Fits multi-GB LLMs cleanly into constrained laptop/edge VRAM with hybrid CPU+GPU execution | `INV-021/03` `P05`, `P06`, `P14` |
| `BP-04` | `[+]` | Scoped off-heap tensor lifetimes (`NDManager.newSubManager`, `IDisposable`) | Releases native C++/CUDA memory deterministically even when managed GC heaps look empty | `INV-021/03` `P10`, `P11` |
| `BP-05` | `[+]` | OpenVINO `AUTO:` dispatch, `LATENCY`/`THROUGHPUT` hints & blob caching | Auto-skips unavailable plugins, tunes streams per workload, and avoids repeated cold compiles | `INV-021/03` `P12`, `P15` |
| `BP-06` | `[+]` | Bounded inference queues (`Channel`/`mpsc`) & explicit `IntraOpNumThreads` | Prevents VRAM/RAM exhaustion under bursts and avoids starving desktop UI or service threads | `INV-021/03` `P03`, `P16` |
| `BP-07` | `[+]` | Cross-stack runtime & explicit device selection (`.NET`/JVM/Rust/Python) | Matches OS hardware backends cleanly (`DML`/`CoreML`/`Metal`/`CUDA`/`wgpu`/`AUTO:`) | `INV-021/03` `P08`, Sec 2, 4 |
| `CP-01` | `[ ]` | Experimental `llama.cpp` KV-cache quantization (`type_k`/`type_v`) | Cuts KV memory sharply on long contexts, but marked `[EXPERIMENTAL]` -- gate on perplexity tests | `INV-021/03` `P09` |
| `CP-02` | `[ ]` | `unsafe` `MmapedSafetensors::load` immutability contract | Zero-copy startup, but external file truncation/mutation triggers UB (`SIGBUS`) | `INV-021/03` `P09` |
| `CP-03` | `[ ]` | In-process desktop hosting vs. isolated local daemon process | In-process avoids IPC copies; daemon isolates GPU driver crashes and shares weights across apps | `INV-021/03` Sec 2, 4 |
| `AP-01` | `[-]` | Setting `GpuDeviceId` without `FallbackToCpu` or dynamic shape handling | Missing/older user GPU drivers crash desktop app startup immediately (`FallbackToCpu=false`) | `INV-021/03` `P04` |
| `AP-02` | `[-]` | Loading pickle-based `.pt`/`.pkl` checkpoints for untrusted/downloaded models | Arbitrary code execution during deserialization (`pickle` RCE) | `INV-021/03` `P07`, `P16` |
| `AP-03` | `[-]` | Attaching per-request `NDArray`s to a singleton root `NDManager` | Leaks native/GPU RAM linearly with traffic while JVM heap metrics look healthy | `INV-021/03` `P13` |
| `AP-04` | `[-]` | Unbounded inference queues & skipping SHA-256 verification before `mmap` | Triggers OOM/VRAM thrash on bursts and loads tampered/corrupted weight blobs | `INV-021/03` `P09`, `P16` |

---

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### `BP-01` `[+]`: Ordered ONNX Runtime EPs, `GraphOptimizationLevel` & `FallbackToCpu`

- **Evidence**: `microsoft/onnxruntime @ 809f520` (`SessionOptions.shared.cs` L15, L237--L284, L374--L385; `onnxruntime_cxx_api.h` L1221, L1480, L1645--L1652); `dotnet/machinelearning @ e62bd3c` (`OnnxTransform.cs` L83--L98, L224--L225, L246--L250).
- **Why Best Practice**: Registers hardware execution providers (DirectML, OpenVINO, CoreML, CUDA) in priority order with CPU fallback, enables `GraphOptimizationLevel.ORT_ENABLE_ALL` (legality-checked graph fusion from Subject A), checks native status returns (`NativeApiStatus.VerifySuccess`), and explicitly configures `IntraOpNumThreads` plus `FallbackToCpu = true` in ML.NET wrappers so diverse end-user hardware degrades cleanly rather than crashing.
- **Why Not Alternatives**: Hard-requiring a single GPU EP breaks startup on laptops lacking matching vendor drivers or VRAM.
- **Original Minimal Snippet (C# `.NET <= 10`)**:

```csharp
using Microsoft.ML.OnnxRuntime;

internal sealed record InferenceHostConfig(int IntraOpThreads, bool PreferDirectMl);

internal static class OrtSessionFactory
{
    internal static SessionOptions CreateOptions(InferenceHostConfig cfg)
    {
        var options = new SessionOptions
        {
            GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL,
            IntraOpNumThreads = Math.Max(1, cfg.IntraOpThreads)
        };

        if (cfg.PreferDirectMl && OperatingSystem.IsWindows())
        {
            // DirectML first on Windows; ORT appends CPU EP automatically as fallback.
            options.AppendExecutionProvider_DML(deviceId: 0);
        }

        return options;
    }
}
```

### `BP-02` `[+]`: Safe Zero-Copy Formats (`safetensors`, GGUF, ONNX) + Pre-`mmap` SHA-256

- **Evidence**: `huggingface/candle @ e3e84bd` (`candle-core/src/safetensors.rs` L5, L431--L436; `quantized/gguf_file.rs` L88, L123, L469); `INV-021/03` `P07`, `P16`.
- **Why Best Practice**: `safetensors`, GGUF, and ONNX parse structured tensor headers without executing arbitrary deserialization code. Memory-mapping weights avoids duplicating multi-GB files in managed/heap RAM. Verify the model file's `SHA-256` digest using constant-time comparison (`CryptographicOperations.FixedTimeEquals`) **before** calling `mmap` so tampered or truncated downloads fail safely.
- **Why Not Alternatives**: Legacy Python pickle formats execute arbitrary code on load; reading full multi-GB weights into `byte[]` doubles peak RAM and slows cold starts.

### `BP-03` `[+]`: Layered VRAM Offload, Flash Attention & Narrow Quantization

- **Evidence**: `ggml-org/llama.cpp @ 075e6c7` (`include/llama.h` L194--L200, L332--L339, L378--L408; `ggml/include/ggml.h` L220--L258).
- **Why Best Practice**: `n_gpu_layers` enables graceful GPU+CPU splitting when a quantized model slightly exceeds workstation VRAM. Pairing `flash_attn_type` with Subject B block-scaled formats (`Q4_K`, `IQ4_NL`/`IQ4_XS`, `Q8_0`, `BF16`, `MXFP4`) fits multi-GB models comfortably on consumer hardware while preserving accuracy budgets.
- **Why Not Alternatives**: Loading full `F32` weights forces CPU swap or OOM on typical laptop/edge machines.

### `BP-04` `[+]`: Scoped Off-Heap Tensor Lifetimes (`NDManager` / `IDisposable`)

- **Evidence**: `deepjavalibrary/djl @ 085c827` (`NDManager.java` L87, L108, L173, L640--L702; `OrtEngine.java` L40, L99, L116, L133, L158).
- **Why Best Practice**: Native/GPU tensors bypass managed GC pressure tracking. Always allocate per-request tensors inside a scoped child manager (`try (NDManager child = manager.newSubManager())`) on JVM, `using var tensor = ...` (`IDisposable`) in `.NET`, or RAII `Drop` in Rust/C++. Probe engine capabilities (`OrtEngine.hasCapability(CUDA)`) before routing GPU traffic.
- **Why Not Alternatives**: Relying on GC finalizers causes rapid GPU VRAM exhaustion under load because tiny managed wrapper objects never trigger GC collection.
- **Original Minimal Snippet (Java)**:

```java
try (NDManager requestScope = rootManager.newSubManager()) {
    NDArray input = requestScope.create(features);
    // Run predictor; all off-heap tensors freed deterministically at scope exit.
}
```

### `BP-05` `[+]`: OpenVINO `AUTO:` Dispatch, `PerformanceMode` & Blob Caching

- **Evidence**: `openvinotoolkit/openvino @ 4efc9a5` (`core.hpp` L68, L186--L249; `properties.hpp` L280, L339--L348).
- **Why Best Practice**: `AUTO:` skips unavailable CPU/iGPU/NPU plugins automatically. Declaring `PerformanceMode::LATENCY` (interactive desktop) vs. `THROUGHPUT` / `CUMULATIVE_THROUGHPUT` (batch daemon) plus `INFERENCE_PRECISION_HINT` aligns scheduling and precision automatically, while caching compiled blobs cuts repeated startup latency drastically.
- **Why Not Alternatives**: Hardcoding `"NPU"` fails on machines without NPU drivers; re-compiling graphs from scratch on every desktop launch hurts UX.

### `BP-06` `[+]`: Bounded Inference Queues & Explicit Thread Budgets

- **Evidence**: `INV-021/03` `P03`, `P16`; Subject C [`c-cpp-and-rust-native.md`](../../c-cpp/core/c-cpp-native.md) (`BP-05`).
- **Why Best Practice**: Gate inference concurrency with bounded `Channel<T>` (`.NET`) or `mpsc::channel(capacity)` (Rust) so burst traffic applies backpressure (`429`/queue-full) instead of exhausting VRAM. Cap `IntraOpNumThreads` below physical core count so UI rendering, audio threads, or HTTP listeners stay responsive.
- **Why Not Alternatives**: Unbounded request fan-out thrashes GPU/CPU caches and causes latency collapse for all active users.

### `BP-07` `[+]`: Cross-Stack Runtime & Hardware Backend Selection

- **Evidence**: `INV-021/03` Sec 2, Sec 4 (`huggingface/candle @ e3e84bd`, `tracel-ai/burn @ e078866`).
- **Why Best Practice**:
  - **`.NET <= 10` desktop/service**: ONNX Runtime (`SessionOptions` + `FallbackToCpu`) for embeddings/vision/tabular/small models; `llama.cpp` wrapper for local GGUF LLMs.
  - **Intel / heterogeneous Windows & Linux NPU+iGPU**: OpenVINO (`AUTO:` + `LATENCY`) or ORT + OpenVINO/QNN/DirectML EP.
  - **Apple Silicon (macOS)**: `llama.cpp` (Metal), Candle (Metal), or ORT (CoreML EP).
  - **Pure Rust binary**: Candle (`safetensors`/`mmap` + CUDA/Metal) or Burn (`wgpu`/`cuda`/`ndarray` + built-in quantization).
  - **JVM backend**: DJL + ORT engine with per-request `newSubManager()` scopes.

### `CP-01` `[ ]`: Experimental KV-Cache Quantization (`type_k`/`type_v`)

- **Evidence**: `ggml-org/llama.cpp @ 075e6c7` (`include/llama.h` L407--L408, `INV-021/03` `P09`).
- **Apply Only When**: Long-context local sessions hit VRAM ceilings AND model-specific perplexity/eval benchmarks verify acceptable quality degradation.
- **Do NOT Apply When**: High-precision coding/math/RAG tasks without an eval gate.
- **Why Conditional**: Upstream explicitly marks KV quantization `[EXPERIMENTAL]`; V-cache quantization in particular can degrade recall sharply on sensitive models.

### `CP-02` `[ ]`: `unsafe` `MmapedSafetensors::load` File-Immutability Contract

- **Evidence**: `huggingface/candle @ e3e84bd` (`candle-core/src/safetensors.rs` L5, `INV-021/03` `P09`).
- **Apply Only When**: Mapping immutable, read-only, SHA-256-verified model files stored in an app-controlled directory (no concurrent updater overwriting in place).
- **Do NOT Apply When**: Mapping user-editable paths or network/SMB shares where truncation/disconnect triggers `SIGBUS` UB.
- **Why Conditional**: Memory-mapping trades zero-copy efficiency for strict OS-level file-stability preconditions.

### `CP-03` `[ ]`: In-Process Desktop Hosting vs. Local Sidecar Daemon

- **Evidence**: `INV-021/03` Sec 2, 4.
- **Apply Only When**: Run **in-process** for single-app small ONNX models (`<100 MB`) needing minimal latency; run a **local daemon** (authenticated Named Pipe / UDS IPC) when sharing multi-GB LLMs across apps or isolating GPU driver crashes from the desktop UI.
- **Do NOT Apply When**: Exposing an unauthenticated localhost TCP inference port to other local processes or browser scripts.
- **Why Conditional**: Process isolation improves crash resilience and weight deduplication at modest IPC framing cost.

---

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### `AP-01` `[-]`: Enabling `GpuDeviceId` Without `FallbackToCpu`

- **What It Looks Like**: Configuring ML.NET `OnnxOptions { GpuDeviceId = 0, FallbackToCpu = false }` or hardcoding CUDA EP on consumer desktops without fallback.
- **Why It Is a Bad Practice**: Verified in `dotnet/machinelearning @ e62bd3c` (`OnnxTransform.cs` L83--L86, L247; `INV-021/03` `P04`). Missing/mismatched drivers crash startup immediately on end-user machines.
- **Replace With**: Ordered EP registration with `FallbackToCpu = true` and explicit dynamic shape overrides (`BP-01`).

### `AP-02` `[-]`: Loading Untrusted Pickle (`.pt`/`.pkl`) Model Checkpoints

- **What It Looks Like**: Accepting downloaded PyTorch pickle checkpoints directly in desktop apps or local inference daemons.
- **Why It Is a Bad Practice**: Highlighted in `INV-021/03` `P07`, `P16`. Pickle deserialization executes arbitrary code with the host process's filesystem and credential access.
- **Replace With**: Require `safetensors`, GGUF, or ONNX with pre-load `SHA-256` verification (`BP-02`).

### `AP-03` `[-]`: Leaking Off-Heap Tensors on Singleton Root `NDManager`

- **What It Looks Like**: Calling `rootManager.create(...)` inside request handlers without a child `AutoCloseable` scope.
- **Why It Is a Bad Practice**: Verified in `deepjavalibrary/djl @ 085c827` (`NDManager.java` L87, L108; `INV-021/03` `P13`). Off-heap CPU/CUDA buffers accumulate until OS OOM kill while JVM heap graphs appear flat.
- **Replace With**: Create a per-request child `try (NDManager scope = rootManager.newSubManager())` (`BP-04`).

### `AP-04` `[-]`: Unbounded Inference Queues & Unverified `mmap` Weights

- **What It Looks Like**: Spawning unbounded concurrent calls into a local model runtime or calling `unsafe MmapedSafetensors::load` on mutable/unhashed files.
- **Why It Is a Bad Practice**: Documented in `INV-021/03` `P09`, `P16`. Causes VRAM thrashing/OOM on request bursts and `SIGBUS` crashes or tampered model execution on corrupt files.
- **Replace With**: Bounded `Channel`/`mpsc` queues (`BP-06`), pre-`mmap` SHA-256 checks (`BP-02`), and atomic rename-on-update into immutable versioned paths (`CP-02`).

---

## 5. Production Hardening & Review Checklist

- [ ] ONNX Runtime / ML.NET sessions register EPs in priority order with `FallbackToCpu = true` and `GraphOptimizationLevel.ORT_ENABLE_ALL`.
- [ ] All downloaded/local models use `safetensors`, GGUF, or ONNX (zero pickle `.pt`/`.pkl`) and pass `SHA-256` verification before `mmap`.
- [ ] `mmap` weight files live in immutable app-controlled paths (updated atomically via versioned dirs, never truncated in place).
- [ ] Experimental KV-cache quantization (`type_k`/`type_v`) is gated behind model-specific accuracy/perplexity tests.
- [ ] All native/off-heap tensors (`OrtValue`, DJL `NDArray`, CUDA buffers) use deterministic scopes (`using`, `try (newSubManager())`, RAII `Drop`).
- [ ] Inference concurrency is bounded (`Channel<T>` / `mpsc::channel`) and `IntraOpNumThreads` leaves headroom for UI/OS threads.
- [ ] OpenVINO hosts use `AUTO:` + explicit `LATENCY`/`THROUGHPUT` hints + compiled-blob disk caching.
- [ ] Local sidecar daemons bind ACL-protected Named Pipes / Unix Domain Sockets (zero unauthenticated localhost TCP).

---

## 6. Source Citations

- Rubric: [`../methodology.md`](../../methodology.md)
- Subject D Research: `INV-021/03` (`03-cross-stack-and-local-cpu-npu-gpu-hosting.md`) (`P01`--`P16`)
- Upstream Subject B, A, C Docs:
  - [`../hardware-arithmetic/numeric-formats-and-hardware-precision.md`](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md)
  - [`../hardware-arithmetic/simd-vectorization-and-fast-approximations.md`](../../hardware/arithmetic/simd-vectorization-and-fast-approximations.md)
  - [`../compilers-types-and-vms/ast-compute-graphs-egraphs-and-mlir.md`](../../pl/compilers-types-vms/ast-compute-graphs-egraphs-and-mlir.md)
  - [`../compilers-types-and-vms/bytecode-vms-jit-and-resumable-state-machines.md`](../../pl/compilers-types-vms/bytecode-vms-jit-and-resumable-state-machines.md)
  - [`../multi-language-engineering/c-cpp-and-rust-native.md`](../../c-cpp/core/c-cpp-native.md)
