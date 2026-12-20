# AI, Statistical Modeling, ML, DL, GenAI & MLOps Pipelines

| Field | Value |
| --- | --- |
| **Domain** | `ai-ml-and-local-hosting` (Subject D, `INV-021` Doc 1/3) |
| **Target Scope** | AI paradigm ladder (Symbolic, Statistical, Classical ML, DL, GenAI, Hybrid Cascade), PyTorch/Python pipelines, and MLOps lifecycle engineering (`mlflow/mlflow` static findings) |
| **Side** | Server / Training / Evaluation / Governance Shared |
| **Stage 4 Skills** | Deferred (knowledge & examples only per multi-subject policy) |
| **Justification Rubric** | [methodology.md](../../methodology.md) (5-Pillar Rubric) |
| **Primary Evidence** | `INV-021/01` (`P01`--`P16`, Section 2) |
| **Upstream Subjects** | [numeric-formats-and-hardware-precision.md](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md) (`BP-01`, `BP-02`, `CP-02`), [ast-compute-graphs-egraphs-and-mlir.md](../../pl/compilers-types-vms/ast-compute-graphs-egraphs-and-mlir.md) (`BP-09`, `BP-10`), [python-engineering.md](../../python/core/python-engineering.md) (`RUF032`, `S301`) |

---

## 1. Context & When to Apply

Use this guide when selecting an AI paradigm, training or compiling PyTorch models, governing model/prompt registries, or shipping CI/CD evaluation and drift-monitoring gates. It distills **`INV-021` Slice 1 (`P01`--`P16`)**, explicitly chaining **Subject B** hardware precision, **Subject A** compute-graph fusion legality, and **Subject C** Python strictness/security gates.

**Scope & license hygiene**: Stage 4 deliverable skills for Subject D are **deferred** by policy (knowledge and examples only). All snippets below are minimal, original, license-clean Python illustrations; upstream SHAs are tracked in `INV-021/01` (`mlflow/mlflow @ bcbac5c`, Apache-2.0).

---

## 2. Decision & Justification Matrix (`[+]` vs. `[ ]` vs. `[-]`)

| ID | Status | Pattern / Decision | Primary Evidence | 5-Pillar Summary (Correctness / Sec / Perf / Maint / Ops) |
| --- | --- | --- | --- | --- |
| `BP-01` | `[+]` | Fail-closed `ModelSignature` + strict serving schemas (`extra='forbid'`) | `P01`, Subject C | Blocks silent column-swap/dtype drift before model execution |
| `BP-02` | `[+]` | Immutable numbered versions + mutable aliases (`@champion`/`@challenger`) | `P02` (`mlflow/client.py`) | Replaces stage enums; supports multi-region A/B and instant atomic rollback |
| `BP-03` | `[+]` | Magnitude-safe `MetricThreshold` promotion gates (`abs(baseline)`) | `P03` (`mlflow/validation.py`) | Prevents negative-metric sign flips and `ZeroDivisionError`; explicit `greater_is_better` |
| `BP-04` | `[+]` | Lazy scalar extraction (`sys.modules`, `.detach().cpu().item()`) & async `log_batch` | `P05`, `P06` | Prevents autograd VRAM leaks, eager framework imports, and GPU-stalling sync RPCs |
| `BP-05` | `[+]` | Dual-plane `AuthPolicy` (`SystemAuthPolicy` + `UserAuthPolicy` OBO) | `P07` (`mlflow/auth_policy.py`) | Stops confused-deputy RAG exfiltration across tenants via user-scoped retrieval |
| `BP-06` | `[+]` | Immutable Prompt Registry w/ aliases & canonical OTel GenAI / RAG spans | `P08`, `P09` | Decouples prompt releases from binary deploys; keeps evals vendor-neutral |
| `BP-07` | `[+]` | Hash-locked `uv.lock`, env-var *name*-only lineage & safe weight formats | `P10`, `P11`, Subject C | Reproducible kernels, zero credential leaks in artifact stores, zero pickle RCE |
| `BP-08` | `[+]` | `bf16`/`FP8` AMP w/ `f32` master weights/reductions & `torch.compile` fusion | `P12`, `P13`, Subject B & A | Tensor Core speed with stable convergence and legal graph-fusion lowering |
| `BP-09` | `[+]` | Leakage-free temporal/group CV, drift/canary rollback & 4-layer GenAI evals | `P14`, `P15`, `P16` | Prevents offline-to-online collapse and catches silent drift / prompt injection |
| `CP-01` | `[ ]` | AI paradigm selection ladder (Symbolic -> Statistical -> ML -> DL -> GenAI -> Hybrid) | `INV-021/01` Section 2 | Pick the lightest paradigm meeting accuracy, latency, and explainability SLAs |
| `CP-02` | `[ ]` | `f16` + `GradScaler` (pre-Ampere GPUs) & `dynamic=True` `torch.compile` | `P12`, `P13` | Necessary only on older GPUs or variable-shape workloads to stop overflow/recompiles |
| `CP-03` | `[ ]` | Calibrated LLM-as-Judge paired with deterministic & golden-set gates | `P16` | Catches semantic faithfulness, but requires periodic human calibration for bias |
| `AP-01` | `[-]` | `Decimal(float_expr)` binary-rounding bug in promotion thresholds (`RUF032`) | `P04` (`validation.py` L396/L409) | Preserves IEEE-754 error (`0.1 + 0.2 != 0.3`), causing false CI gate failures |
| `AP-02` | `[-]` | `pickle`/`cloudpickle` or `torch.load(weights_only=False)` in serving (`S301`) | `P11` (`mlflow/model.py`) | Executes arbitrary Python code (`__reduce__`) immediately on artifact load |
| `AP-03` | `[-]` | Random `train_test_split` leakage, missing signatures & unflushed sync logging | `P01`, `P06`, `P14` | Inflates offline metrics, breaks production payloads, and stalls GPU clusters |

---

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### `[+]` BP-01: Fail-Closed `ModelSignature` & Strict Serving Schemas (`P01`)

- **Why Best Practice**: Attach explicit serialized `inputs`, `outputs`, and `params` schemas (`ModelSignature`) inside every artifact manifest and treat missing or invalid signatures as **CI release blockers**. Pair with strict Pydantic v2 REST/gRPC boundary validation (`ConfigDict(frozen=True, extra='forbid', strict=True, hide_input_in_errors=True)`, [python-engineering.md](../../python/core/python-engineering.md)).
- **Why Not Alternatives**: Untyped dict/array endpoints fail silently when feature order swaps or `int64` silently widens to `float64`.

### `[+]` BP-02: Immutable Model Aliases (`@champion`/`@challenger`) (`P02`)

- **Why Best Practice**: Assign mutable deployment aliases (`@champion`, `@challenger`, `@canary-5pct`) to **immutable numbered versions** (`v14`, `v15`), reserving `v<number>` names so alias lookup never collides with immutable pins. Rollback becomes a single atomic alias flip.
- **Why Not Alternatives**: Deprecated stage enums (`Staging`/`Production`/`Archived`) conflate lifecycle state with deployment topology and break multi-region or A/B rollouts.

### `[+]` BP-03: Magnitude-Safe `MetricThreshold` Promotion Gates (`P03`)

- **Why Best Practice**: Gate CI/CD promotion on explicit `threshold`, `min_absolute_change`, and `min_relative_change` with explicit `greater_is_better: bool`. Compute relative change using **`abs(baseline)`** (handling negative `R^2` or log-likelihood safely) and guard `baseline == 0` with an explicit epsilon.
- **Why Not Alternatives**: Signed-baseline division flips comparison direction on negative metrics; implicit directionality confuses RMSE/latency with F1/AUC.

### `[+]` BP-04: Lazy Scalar Extraction & Async Batched Telemetry (`P05`, `P06`)

- **Why Best Practice**: Guard optional framework converters with `module_name in sys.modules` so lightweight clients never trigger eager multi-GB `torch`/`tensorflow` imports. Extract PyTorch metric scalars via **`x.detach().cpu().item()`** to drop autograd graph references immediately. Batch step telemetry asynchronously (`log_batch(..., synchronous=False)`) and flush pending futures at epoch boundaries and `try/finally` shutdown hooks.
- **Why Not Alternatives**: Logging raw `loss` tensors leaks VRAM; synchronous per-step HTTP logging stalls H100/B200 clusters.

```python
# Original minimal safe scalar extraction & flushable batch pattern
import sys

def to_scalar(value: object) -> float:
    torch_mod = sys.modules.get("torch")
    if torch_mod is not None and isinstance(value, torch_mod.Tensor):
        return float(value.detach().cpu().item())
    return float(value)  # type: ignore[arg-type]
```

### `[+]` BP-05: Dual-Plane `AuthPolicy` (`SystemAuthPolicy` + `UserAuthPolicy`) (`P07`)

- **Why Best Practice**: Separate infrastructure access (**`SystemAuthPolicy`**: model weights, catalog resources) from end-user delegated access (**`UserAuthPolicy`**: OAuth/OBO scopes). Enforce user-scoped filtering inside RAG retrievers and SQL tools rather than relying on the serving endpoint's service principal alone.
- **Why Not Alternatives**: Single service-principal access creates confused-deputy data exfiltration across tenants.

### `[+]` BP-06: Immutable Prompt Registry & Canonical GenAI Span Schemas (`P08`, `P09`)

- **Why Best Practice**: Manage prompts with the same immutable-version + alias + eval-gate workflow as model binaries (`BP-02`), linked directly to traces and evaluation runs. Emit **OpenTelemetry GenAI-aligned** canonical chat and retriever span attributes (`page_content`, `doc_uri`, `id`, score) instead of deprecated framework-specific dicts so evaluators remain portable.
- **Why Not Alternatives**: Hardcoding prompts inside app binaries couples prompt tuning to full service redeploys and destroys regression attribution.

### `[+]` BP-07: Hash-Locked `uv.lock`, Env-Name Lineage & Safe Weight Formats (`P10`, `P11`)

- **Why Best Practice**: Pin training and serving environments with hash-locked **`uv.lock`** files for reproducible numerical kernels. Record **names only** (never values) of required environment variables inside artifact manifests (`environment_variables.txt`). Store and serve weights using zero-code-execution formats: **`safetensors`** (mmap-able, zero-copy), **`ONNX`** (cross-runtime `.NET`/JVM/Rust/NPU), or **`GGUF`** (quantized local LLMs), verified by SHA-256 checksums.
- **Why Not Alternatives**: Unpinned floating wheels cause silent numeric drift; recording env values leaks API keys into object storage.

### `[+]` BP-08: `bf16`/`FP8` AMP w/ `f32` Masters & `torch.compile` Fusion (`P12`, `P13`)

- **Why Best Practice**: Following **Subject B** ([numeric-formats-and-hardware-precision.md](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md)), run `bf16` autocast by default on Ampere+/ROCm/TPU with **`f32` master weights, optimizer moments (`m`, `v`), and reductions (`LayerNorm`/Softmax/Loss)**. For `FP8` (`E4M3FN` forward + `E5M2` backward grads), enforce `satfinite` conversion and never mix `E4M3FN` with AMD `E4M3FNUZ` checkpoints without re-quantizing. Feed GPUs with sharded streaming loaders (`num_workers > 0`, `pin_memory=True`, `non_blocking=True`) and compile with **`torch.compile`**, obeying **Subject A** fusion legality ([ast-compute-graphs-egraphs-and-mlir.md](../../pl/compilers-types-vms/ast-compute-graphs-egraphs-and-mlir.md)).
- **Why Not Alternatives**: Updating `bf16` weights directly drops small LR steps (`1.0 + 1e-4 == 1.0` in `bf16`); eager Python dispatch bottlenecks memory-bound chains.

### `[+]` BP-09: Leakage-Free CV, Drift/Canary Rollback & 4-Layer GenAI Evals (`P14`, `P15`, `P16`)

- **Why Best Practice**:
  1. Fit *every* scaler, imputer, encoder, and target-encoder strictly **inside** each CV fold; use **`TimeSeriesSplit`** for temporal data and **`GroupKFold`** for entity-grouped rows, backed by shared online/offline transforms.
  2. Monitor four post-deploy signals keyed by immutable `model_version`: input drift (`PSI`/KS/embedding shift), output drift (calibration/refusal spikes), delayed ground-truth labels, and **shadow -> canary (`1% -> 5% -> 25% -> 100%`)** alias rollouts with automatic rollback.
  3. Layer four GenAI evaluation tiers: deterministic schema/PII/budget assertions, golden-dataset retrieval & adversarial prompt-injection suites, calibrated LLM-as-Judge, and online safety guardrails feeding failures back into golden sets.

### `[ ]` CP-01: AI Paradigm Selection Ladder (`INV-021/01` Section 2)

- **Apply Only When**: Scoping any new AI/automation feature -- walk upward from lightest to heaviest:
  1. **Traditional/Symbolic AI** (rules, SAT/SMT, A*) when axioms exist and 100% auditability is required.
  2. **Statistical Modeling** (GLM, Bayesian, ARIMA) for small data (`10^2`--`10^5` rows) needing calibrated CIs.
  3. **Classical ML** (`XGBoost`/`LightGBM`/Isolation Forest) for tabular data (`10^3`--`10^7` rows) at microsecond CPU latency.
  4. **Deep Learning** (CNN/ViT/Conformer/embeddings) for large unstructured media or audio DSP (Subject E).
  5. **Generative AI** (LLMs/VLMs/diffusion) for open-ended synthesis/extraction where cost and stochasticity are acceptable.
  6. **Hybrid Cascade**: Rules/GBDT fast path (90% traffic) escalating to DL/LLM (10% hard cases).
- **Do NOT Apply When**: Defaulting to an LLM for deterministic arithmetic, routing, or tabular scoring.

### `[ ]` CP-02: `f16` + `GradScaler` & `dynamic=True` `torch.compile` (`P12`, `P13`)

- **Apply Only When**: Running mixed-precision training on pre-Ampere GPUs (`T4`/Volta) lacking `bf16` Tensor Cores (`f16` + dynamic `GradScaler` prevents gradient underflow below `6.10e-5`), or compiling variable-length batches with `dynamic=True` / padded size buckets to eliminate Dynamo recompilation thrashing.
- **Do NOT Apply When**: On Ampere+/Hopper/Blackwell/TPU where `bf16` needs zero loss scaling, or fixed-shape loops where static shapes unlock tighter Triton tiling.

### `[ ]` CP-03: Calibrated LLM-as-Judge (`P16`)

- **Apply Only When**: Scoring semantic faithfulness, groundedness, or rubric quality *after* fast deterministic assertions pass.
- **Do NOT Apply When**: Replacing exact schema, unit, or security tests with an uncalibrated judge (position/verbosity bias hides real regressions).

---

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### `[-]` AP-01: `Decimal(float_expr)` Binary-Rounding Bug (`P04`, Subject C `RUF032`)

- **What It Looks Like**: Wrapping an already-evaluated IEEE-754 float expression inside `Decimal(...)` (static catch in `mlflow/mlflow @ bcbac5c`, `mlflow/models/evaluation/validation.py` L395--L398 and L408--L411).
- **Why It Is a Bad Practice**: Evaluating `baseline + min_absolute_change` in binary64 *first* preserves binary rounding error (`Decimal(0.1 + 0.2)` yields `0.3000000000000000444...` vs `Decimal(0.3)` = `0.2999999999999999888...`), falsely failing valid promotion gates.
- **Replace With**: Stringify each operand before creating `Decimal` (`Decimal(str(x))`), or compare floats with explicit `math.isclose` tolerance (and enforce Ruff `RUF032`).

```python
# Original minimal fix for the Decimal(float_expr) validation bug
from decimal import Decimal

def meets_abs_delta(candidate: float, baseline: float, min_delta: float) -> bool:
    # BAD:  Decimal(candidate) >= Decimal(baseline + min_delta)
    return Decimal(str(candidate)) >= (Decimal(str(baseline)) + Decimal(str(min_delta)))
```

### `[-]` AP-02: `pickle` / `cloudpickle` / `weights_only=False` Artifact Loading (`P11`, `S301`)

- **What It Looks Like**: Serving untrusted or third-party `.pkl`/`.cloudpickle` artifacts or calling `torch.load(path, weights_only=False)` in production pipelines.
- **Why It Is a Bad Practice**: Deserialization executes arbitrary Python code (`__reduce__`) immediately on load, creating a critical supply-chain RCE vector.
- **Replace With**: **`safetensors`**, **`ONNX`**, **`GGUF`**, or `torch.load(..., weights_only=True)` verified by artifact SHA-256 digests (`BP-07`).

### `[-]` AP-03: Random Split Leakage, Missing Signatures & Sync Step Logging (`P01`, `P06`, `P14`)

- **What It Looks Like**: Fitting scalers/encoders on the entire dataset before splitting, using random `train_test_split` on temporal/entity data, promoting models without a `ModelSignature`, or invoking synchronous HTTP metric logging inside every minibatch loop.
- **Why It Is a Bad Practice**: Leaks future/entity signals into offline CV (collapsing online accuracy), allows silent payload corruption in serving, and wastes expensive accelerator hours waiting on HTTP round-trips.
- **Replace With**: In-fold `Pipeline` + `TimeSeriesSplit`/`GroupKFold`, release-blocking `ModelSignature`, and flushable async `log_batch` (`BP-01`, `BP-04`, `BP-09`).

---

## 5. Production Hardening & Review Checklist

- [ ] Lightest AI paradigm on the ladder justified before choosing DL/GenAI (`CP-01`).
- [ ] Every promoted model carries a strict `ModelSignature` + Pydantic serving contract (`BP-01`).
- [ ] Releases target immutable versions via `@champion`/`@challenger` aliases, not stage enums (`BP-02`).
- [ ] Promotion gates use `abs(baseline)`, explicit `greater_is_better`, and `Decimal(str(x))` / `math.isclose` (`BP-03`, `AP-01`).
- [ ] Training loops detach metric tensors (`.detach().cpu().item()`), guard `sys.modules`, and flush async `log_batch` (`BP-04`).
- [ ] RAG/agent endpoints separate `SystemAuthPolicy` from user-scoped `UserAuthPolicy` OBO (`BP-05`).
- [ ] Prompts are versioned/aliased with trace lineage and canonical OTel GenAI spans (`BP-06`).
- [ ] Artifact manifests lock `uv.lock`, record env-var *names* only, and ban `pickle`/`cloudpickle` in favor of `safetensors`/`ONNX`/`GGUF` (`BP-07`, `AP-02`).
- [ ] Mixed-precision training keeps `f32` master weights/reductions and tags explicit `FP8` variants (`BP-08`, `CP-02`).
- [ ] CV prevents temporal/entity leakage; post-deploy tracks drift + canary rollback; GenAI runs 4-layer evals incl. prompt-injection tests (`BP-09`, `CP-03`, `AP-03`).

---

## 6. Source Citations

- Justification rubric: [methodology.md](../../methodology.md)
- Primary static research (`P01`--`P16`): `INV-021/01`
- Upstream Subjects B, A & C:
  - [numeric-formats-and-hardware-precision.md](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md)
  - [ast-compute-graphs-egraphs-and-mlir.md](../../pl/compilers-types-vms/ast-compute-graphs-egraphs-and-mlir.md)
  - [python-engineering.md](../../python/core/python-engineering.md)
- Upstream provenance: `mlflow/mlflow @ bcbac5c`, Apache-2.0
