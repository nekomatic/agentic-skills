# AST -> Compute Graphs, E-Graphs, MLIR & Vector Lowering

- **Domain**: `compilers-types-and-vms` (Subject A, Doc 2/3 -- Active for Stage 4 platform-agnostic skills)
- **Target Scope**: Language-agnostic IR design, DAG optimization, equality saturation, acyclic e-graphs (`aegraphs`), MLIR progressive lowering, dispatch-region fusion, and SIMD/accelerator lowering
- **Side**: Shared (compilers, ML/tensor runtimes, DSP graph engines, JIT/AOT mid-ends)
- **Justification Rubric**: [`../methodology.md`](../../methodology.md)
- **Primary Evidence**: `INV-019/02`: INV-019 Slice 2: Compute Graphs, E-Graphs & VM Optimization (`P01`--`P15`; `P16`--`P18` VM/runtime topics covered in Doc 3)
- **Upstream Subject B Dependencies**: [`numeric-formats-and-hardware-precision.md`](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md), [`simd-vectorization-and-fast-approximations.md`](../../hardware/arithmetic/simd-vectorization-and-fast-approximations.md)

---

## 1. Context & When to Apply

Lowering an AST into executable CPU SIMD, GPU, or NPU kernels requires turning tree-shaped syntax into a graph IR that exposes common subexpressions, algebraic simplifications, fusion opportunities, and hardware-legal lowering -- without destroying semantic soundness, floating-point determinism, or compile-time SLOs.

Apply this guidance when designing or auditing:
- Hash-consed tensor or compute-graph IRs (`UOp`-style DAGs) and staged rewrite pipelines.
- Equality-saturation optimizers (`egg`, `egglog`) or JIT-friendly acyclic e-graph mid-ends (Cranelift `aegraph`).
- Multi-level dialect compilers (MLIR `DialectConversion`, canonicalizers) and producer/consumer fusion passes (IREE `Flow`).
- Hardware lowering passes touching floating-point folding, transcendental decomposition, FMA, `bf16`/`fp8`/`f16`, or scalable SIMD (`SVE`/`RVV`).

**License & Scope Hygiene**: Inspected upstream sources (`egraphs-good/egg @ 73975c9`, `egraphs-good/egglog @ a860a8f`, `bytecodealliance/wasmtime @ ffb34fb`, `tinygrad/tinygrad @ d8d52bc`, `iree-org/iree @ e09064b`, `llvm/llvm-project @ 5055d89`) are permissive OSS (`MIT` or `Apache-2.0 WITH LLVM-exception`). All snippets below are minimal, **original**, license-clean illustrative examples written from first principles.

---

## 2. Decision & Justification Matrix ([+] vs. [ ] vs. [-])

| ID | Status | Pattern / Decision | Evidence (`INV-019/02`) | 5-Pillar Rationale Summary |
|---|---|---|---|---|
| `BP-01` | `[+]` | Hash-consed immutable DAGs with typed literal keys | `P11` | Global CSE and O(1) identity checks by construction; typing keys prevents `True == 1`, `1 == 1.0`, and `-0.0`/NaN aliasing. |
| `BP-02` | `[+]` | Deferred congruence rebuild (`search -> apply -> rebuild`) | `P01` | Batches parent canonicalization and hashcons repair once per iteration; preserves rule invariants and amortizes e-graph overhead. |
| `BP-03` | `[+]` | Bounded saturation budgets (`StopReason`, `BackoffScheduler`, `repeat N`) & semilattice analyses | `P02`, `P05` | Guarantees termination under expansive AC/distributive rules; monotone joins fold constants/bounds deterministically. |
| `BP-04` | `[+]` | Acyclic e-graph (`aegraph`) mid-end: skeleton/pure split, `Union` nodes & scoped elaboration | `P06` | Captures phase-order freedom for pure ops at JIT compile cost; verifies IR before/after with `Union` confined mid-pass. |
| `BP-05` | `[+]` | Local per-node rewrite caps & saturating cost arithmetic | `P07` | Caps `MATCHES_LIMIT`/`ECLASS_ENODE_LIMIT`/`EXTRACTOR_FUEL` for linear-ish compile time; prevents `u32` wrap inverting cost order. |
| `BP-06` | `[+]` | Two-axis purity & speculatability gating before GVN/LICM/fusion | `P08` | Separates memory effects from trap/UB risk (e.g., integer div-by-zero); allows merging deterministic traps without unsafe hoisting. |
| `BP-07` | `[+]` | Integer-only reassociation, NaN-safe float folding & exact IEEE sign identities | `P09` + Subject B | Preserves cross-target IEEE-754 determinism; prevents host/target NaN payload drift and silent FMA/associativity bugs. |
| `BP-08` | `[+]` | Paired CSE/LICM with rematerialization of cheap values | `P10` | Balances instruction count against register pressure during scoped elaboration by recomputing constants and hoisting loop invariants. |
| `BP-09` | `[+]` | Staged compiled pattern matchers, MLIR conversion contracts & width-agnostic vector/transcendental lowering | `P12`, `P14` + Subject B | Small testable stages beat monoliths; block args avoid PHI bugs; in-IR Cody-Waite/Payne-Hanek and VLA vector dialects preserve precision/portability. |
| `BP-10` | `[+]` | Legality-first dispatch-region fusion with separate profitability knobs | `P15` | Dominance and external-user checks gate correctness before target-specific fusion heuristics (e.g., CPU matmul-producer flags). |
| `CP-01` | `[ ]` | Greedy tree-cost extraction vs ILP DAG extraction | `P04` | Tree extraction is fast but double-counts shared subterms; ILP counts CSE once but adds solver dependency and exponential worst-case time. |
| `CP-02` | `[ ]` | Empirical BEAM schedule autotuning with caps, cache & portable watchdogs | `P13` | Finds fast GPU tiling/upcast schedules on stable hardware, but is costly, machine-specific, and needs non-signal timeouts on Windows. |
| `AP-01` | `[-]` | Unbounded `saturate` schedules on expansive rulesets | `P03` | Bare `loop` until `!updated` risks OOM/hang whenever rules mint new terms (e.g., AC + constant rules). |
| `AP-02` | `[-]` | Untyped hash-cons keys (`True == 1`, `0.0 == -0.0`, NaN aliasing) | `P11` + Subject B | Silently conflates booleans, ints, floats, signed zeros, or distinct NaN payloads into one corrupted IR node. |
| `AP-03` | `[-]` | Default float reassociation, NaN-producing constant folding, or wrapping `Cost` math | `P07`, `P09` + Subject B | Violates IEEE semantics across targets and turns maximally expensive subtrees "cheap" on integer overflow. |
| `AP-04` | `[-]` | Hoisting trapping ops on "no side effects" alone, or cyclic canonicalization rules | `P08`, `P14` | Introduces traps/UB on untaken branches and infinite loops or correctness coupling in best-effort canonicalizers. |
| `AP-05` | `[-]` | Fusion ignoring external users/dominance, or `SIGALRM`-only compile timeouts | `P13`, `P15` | Reorders observable producer values or drops timeouts entirely on non-POSIX hosts such as Windows. |

---

## 3. Recommended Best Practices ([+]) & Conditional Patterns ([ ])

### `BP-01`: Hash-Consed Immutable Compute-Graph DAGs With Typed Literal Keys `[+]`
- **Evidence**: `INV-019/02` `P11` (`tinygrad/tinygrad @ d8d52bc`, `tinygrad/uop/ops.py`); Subject B [`numeric-formats-and-hardware-precision.md`](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md) (`BP-01`, `BP-02`).
- **Why Best Practice**:
  1. *Correctness*: Immutable nodes prevent aliasing bugs; keying the weak-reference hashcons table by `(op, dtype, src_ids, type(arg), bit_pattern(arg))` guarantees booleans, integers, floats, `-0.0` vs `+0.0`, and NaN payloads never collide.
  2. *Security*: Weak references allow unreachable dead IR nodes to be reclaimed automatically, curbing memory exhaustion in long compile sessions.
  3. *Performance*: Structural deduplication delivers global CSE and O(1) pointer/ID equality by construction; iterative topological sorts avoid recursion stack overflows on deep graphs.
  4. *Maintainability*: Pure value-oriented graph nodes simplify testing, hashing, serialization, and parallel reads.
  5. *Cost/Licensing*: Small utility footprint; eliminates separate early CSE passes.
- **Why Not Alternatives**: Mutable AST/IR trees require repeated cloning and separate CSE passes while inviting stale parent/child references (see `AP-02`).

```python
# Original illustrative example: typed bit-exact literal key for hash-consing
import math, struct, weakref

def literal_key(arg: object) -> tuple:
    if isinstance(arg, bool):
        return ("bool", arg)
    if isinstance(arg, int):
        return ("int", arg)
    if isinstance(arg, float):
        # Preserve -0.0 vs +0.0 and distinct NaN bit patterns (Subject B)
        bits = struct.unpack("<Q", struct.pack("<d", arg))[0]
        return ("f64_bits", bits, math.isnan(arg))
    return (type(arg).__qualname__, arg)

class GraphInterner:
    def __init__(self) -> None:
        self._memo: weakref.WeakValueDictionary[tuple, object] = weakref.WeakValueDictionary()

    def intern(self, op: str, dtype: str, srcs: tuple[int, ...], arg: object, make):
        key = (op, dtype, srcs, literal_key(arg))
        node = self._memo.get(key)
        if node is None:
            node = make(op, dtype, srcs, arg)
            self._memo[key] = node
        return node
```

### `BP-02`: Deferred Congruence Rebuild (`search -> apply -> rebuild`) `[+]`
- **Evidence**: `INV-019/02` `P01` (`egraphs-good/egg @ 73975c9`, `src/egraph.rs`).
- **Why Best Practice**:
  1. *Correctness*: All rewrite rules search a consistent, canonical hashcons; merges push onto a `pending` queue and congruence closure is restored in one `rebuild()` (`process_unions` + `rebuild_classes`) before the next search wave.
  2. *Security*: Eliminates inconsistent intermediate congruence states where partially rebuilt parents could mismatch or loop.
  3. *Performance*: Amortizes upward parent re-canonicalization and `memo` re-hashing across the full rewrite batch instead of paying eager repair per single union.
  4. *Maintainability*: Clean three-phase loop invariant (`search -> apply -> rebuild`) is easy to assert in debug builds.
  5. *Cost/Licensing*: Algorithmic foundation enabling practical equality saturation in compilers and superoptimizers.
- **Why Not Alternatives**: Eager upward congruence merging slows rule-heavy saturation drastically and complicates invariants when rules inspect sibling e-classes.

```rust
// Original illustrative example: 3-phase equality-saturation iteration contract
fn step_saturation(eg: &mut EGraph, rules: &[Rewrite]) -> bool {
    let matches = search_all(eg, rules);   // Read-only against canonical hashcons
    let changed = apply_all(eg, matches);  // Records union-find merges in pending
    eg.rebuild();                          // Batched process_unions + rebuild_classes
    changed
}
```

### `BP-03`: Bounded Saturation Budgets & Monotone Semilattice Analyses `[+]`
- **Evidence**: `INV-019/02` `P02`, `P05` (`egraphs-good/egg @ 73975c9`, `src/run.rs`, `src/language.rs`; `egraphs-good/egglog @ a860a8f`, `src/lib.rs`).
- **Why Best Practice**:
  1. *Correctness*: Explicit `StopReason` (`Saturated`, `IterationLimit`, `NodeLimit`, `TimeLimit`) surfaces incomplete saturation to callers and tests. E-class analyses (`make`, `merge`, `modify`) form a true **semilattice join** (commutative, associative, idempotent) so merged facts (constants, intervals, types) are independent of merge order; float constant folding defers to Subject B NaN/signed-zero safety.
  2. *Security*: Hard node/time caps and `BackoffScheduler` (temporarily banning match-exploding rules such as AC) prevent memory/CPU DoS from expansive or user-supplied rulesets.
  3. *Performance*: Prevents a single combinatorially explosive rule from starving productive simplifications within the budget.
  4. *Maintainability*: Unifies constant folding, range bounds, and type propagation with rewriting rather than scattering fragile ad-hoc passes.
  5. *Cost/Licensing*: Turns optimization latency into a bounded, observable operational SLO (`Subject G` synergy).
- **Why Not Alternatives**: Bare unbounded `saturate` loops hang or OOM on expansive rules (see `AP-01`).

### `BP-04`: Production Acyclic E-Graph (`aegraph`) Mid-End `[+]`
- **Evidence**: `INV-019/02` `P06` (`bytecodealliance/wasmtime @ ffb34fb`, `cranelift/codegen/src/egraph/mod.rs`).
- **Why Best Practice**:
  1. *Correctness*: Splits IR into a side-effecting **skeleton** (control flow, stores, calls) and **pure** value nodes. Runs a single GVN + rewrite pass introducing temporary **acyclic** `Union` nodes, extracts the lowest-cost representative, and runs **scoped elaboration** to re-place pure nodes at dominance-correct points. IR verification runs before and after, and `Union` nodes never escape the pass.
  2. *Security*: Acyclicity guarantees structural termination; before/after verification catches miscompiles immediately.
  3. *Performance*: Delivers phase-order independence across pure rewrites at JIT compile-time budgets, without full equality-saturation memory growth.
  4. *Maintainability*: Clean architectural seam between side-effect ordering and algebraic value rewriting.
  5. *Cost/Licensing*: Battle-tested in production Wasm/JIT compilers (`Apache-2.0 WITH LLVM-exception`).
- **Why Not Alternatives**: Greedy destructive rewriting suffers severe phase-ordering misses; full cyclic equality saturation is often too slow/memory-heavy for online JIT compilation.

### `BP-05`: Local Per-Node Rewrite Caps & Saturating Cost Arithmetic `[+]`
- **Evidence**: `INV-019/02` `P07` (`bytecodealliance/wasmtime @ ffb34fb`, `cranelift/codegen/src/egraph/mod.rs`, `cost.rs`).
- **Why Best Practice**:
  1. *Correctness*: Cost addition saturates just below `infinity` (`saturating_add` clamped to `MAX_FINITE`), so huge DAG paths never wrap modulo `2^32` into falsely "cheap" costs.
  2. *Security*: Local caps (`MATCHES_LIMIT`, `ECLASS_ENODE_LIMIT`, `EXTRACTOR_FUEL`, `rewrite_depth`) bound adversarial input graphs to predictable compile time.
  3. *Performance*: Fixed small caps keep working sets in L1/L2 cache with small-vector stack buffers instead of unbounded heap churn.
  4. *Maintainability*: Each limit has clear semantics during profiling when tuning JIT latency vs code quality.
  5. *Cost/Licensing*: Predictable linear-ish compilation latency SLOs.
- **Why Not Alternatives**: Global-only caps still let one pathological expression consume the entire budget; wrapping cost arithmetic silently inverts extraction (see `AP-03`).

```rust
// Original illustrative example: saturating cost arithmetic for extraction
#[derive(Copy, Clone, Eq, PartialEq, Ord, PartialOrd)]
struct Cost(u32);

impl Cost {
    const MAX_FINITE: u32 = u32::MAX - 1;
    const INF: Self = Self(u32::MAX);

    fn add(self, other: Self) -> Self {
        if self == Self::INF || other == Self::INF {
            return Self::INF;
        }
        Self(self.0.saturating_add(other.0).min(Self::MAX_FINITE))
    }
}
```

### `BP-06`: Two-Axis Purity & Speculatability Gating `[+]`
- **Evidence**: `INV-019/02` `P08` (`bytecodealliance/wasmtime @ ffb34fb`, `inst_predicates.rs`; `llvm/llvm-project @ 5055d89`, `mlir/docs/Rationale/SideEffectsAndSpeculation.md`).
- **Why Best Practice**:
  1. *Correctness*: Classifies every IR op along **two independent axes**: (a) **memory/side effects** (`readonly`, `notrap`, `can_move`) and (b) **speculatability** (`ConditionallySpeculatable` -- can it execute on a branch that originally did not run without introducing traps or UB?). Deterministic trapping ops (e.g., integer div-by-zero) may be **merged** (keep the first dominating instance) but **never hoisted** across control flow. Multi-result and zero-result ops are excluded from single-value pure e-graph nodes.
  2. *Security*: Prevents speculative out-of-bounds reads or newly introduced hardware faults on untaken guards.
  3. *Performance*: Still maximizes safe GVN/LICM on genuinely pure ops without sacrificing soundness.
  4. *Maintainability*: Centralizing op classification predicates prevents every optimization pass from reinventing inconsistent "isPure" checks.
  5. *Cost/Licensing*: Directly matches MLIR and Cranelift production contracts.
- **Why Not Alternatives**: Checking "writes memory == false" alone miscompiles trapping arithmetic and guarded loads (see `AP-04`).

### `BP-07`: Integer-Only Reassociation, NaN-Safe Float Folding & Exact IEEE Sign Identities `[+]`
- **Evidence**: `INV-019/02` `P09` (`bytecodealliance/wasmtime @ ffb34fb`, `cprop.isle`, `arithmetic.isle`); Subject B [`numeric-formats-and-hardware-precision.md`](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md) (`AP-01`, `BP-02`, `BP-03`) & [`simd-vectorization-and-fast-approximations.md`](../../hardware/arithmetic/simd-vectorization-and-fast-approximations.md) (`CP-02`).
- **Why Best Practice**:
  1. *Correctness*: Reassociates **wrapping integers only** (a mathematical ring). Folds floating-point constants **only when the result is non-NaN** so a cross-compiling host never emits a different NaN bit pattern than the target hardware. Restricts default float algebraic rewrites strictly to IEEE-exact sign identities (`fneg(fneg x) -> x`, `fma(-x, -y, z) -> fma(x, y, z)`, `fmul(-x, -y) -> fmul(x, y)`). Models `FMA` as a distinct op separate from `mul`+`add` and applies `round_odd` on narrow software intermediate folds (Subject B `BP-03`).
  2. *Security*: Protects deterministic consensus/replay engines and NaN-sensitive downstream logic from silent divergence.
  3. *Performance*: Still unlocks full integer reassociation and exact FMA sign simplification; relaxed fast-math remains strictly opt-in and scoped.
  4. *Maintainability*: Explicit fast-math dialect/op flags document every precision trade-off directly in the IR.
  5. *Cost/Licensing*: Eliminates cross-architecture heisenbugs between x86, ARM64, and Wasm targets.
- **Why Not Alternatives**: Unconditional float reassociation breaks compensated sums, `x == y` cancellation, and deterministic replay (see `AP-03`).

```rust
// Original illustrative example: NaN-safe float constant folding gate
fn try_fold_f64_binary(op: FpOp, a: f64, b: f64) -> Option<f64> {
    let res = match op {
        FpOp::Add => a + b,
        FpOp::Mul => a * b,
    };
    if res.is_nan() {
        return None; // Defer to target runtime so NaN payload matches target hardware
    }
    Some(res)
}
```

### `BP-08`: Paired CSE/LICM With Rematerialization of Cheap Values `[+]`
- **Evidence**: `INV-019/02` `P10` (`bytecodealliance/wasmtime @ ffb34fb`, `remat.isle`, `elaborate.rs`).
- **Why Best Practice**:
  1. *Correctness*: Performs hoisting and duplication inside the single dominance-respecting elaboration step using a scoped value map and loop-header stack.
  2. *Security*: Applies only to pure, non-trapping cheap values (`iconst`, `f32const`/`f64const`, ALU-with-immediate).
  3. *Performance*: Aggressive CSE/LICM alone lengthens live ranges and triggers register spills on register-limited CPUs and GPUs. Rematerializing trivially cheap values inside each using block cuts register pressure while still hoisting truly expensive loop-invariant pure computations to the outermost legal loop preheader.
  4. *Maintainability*: Co-locating remat and LICM policy avoids fighting between separate hoist and sink passes.
  5. *Cost/Licensing*: Directly improves generated code density and spill rate on x86/ARM64/GPU targets.
- **Why Not Alternatives**: Maximizing CSE globally without remat often *slows* inner loops via stack spills.

### `BP-09`: Staged Pattern Matchers, MLIR Contracts & Width-Agnostic Vector/Transcendental Lowering `[+]`
- **Evidence**: `INV-019/02` `P12`, `P14` (`tinygrad/tinygrad @ d8d52bc`, `upat.py`, `codegen/__init__.py`, `transcendental.py`; `llvm/llvm-project @ 5055d89`, `Canonicalization.md`, `PatternRewriter.md`, `DialectConversion.md`, `Rationale.md`); Subject B [`simd-vectorization-and-fast-approximations.md`](../../hardware/arithmetic/simd-vectorization-and-fast-approximations.md) (`BP-01`, `BP-04`, `BP-05`).
- **Why Best Practice**:
  1. *Correctness*: Organizes lowering into small, ordered, unit-testable stages (symbolic -> dtype decomposition -> transcendental -> gating -> linearization -> regalloc). Enforces MLIR contracts: greedy rewrites **must converge**, recursion must be declared bounded (`setHasBoundedRewriteRecursion`), **canonicalization is best-effort optimization only** (never required for correctness), dialect conversion is legality-driven (`partial` / `full` / `analysis`), and **block arguments** replace PHI nodes. Transcendentals decompose in-IR **only for `f16`/`f32`/`f64`** (upcast narrower `bf16`/`fp8` first!) with explicit Cody-Waite / Payne-Hanek range reduction, Inf/NaN masking, and documented ULP tiers.
  2. *Security*: Bounded iteration and explicit legality failures fail closed instead of silently emitting illegal ops.
  3. *Performance*: Compiles declarative rules into fast matcher code; keeps transcendental decompositions fusable inside the compute graph; targets **sizeless VLA vector dialects** (`SVE`/`RVV`) with hoisted single-dispatch multi-ISA variants (Subject B `BP-01`, `BP-02`).
  4. *Maintainability*: Separates expensive cost models out of canonicalizers into dedicated passes; shrinks input graphs before e-graph saturation.
  5. *Cost/Licensing*: Scales cleanly across CPU, GPU, and NPU backends without monolithic rule tangles.
- **Why Not Alternatives**: Monolithic greedy rewrite loops suffer non-terminating cycles, hidden pass-order dependencies, and fragile PHI placement bugs (see `AP-04`).

### `BP-10`: Legality-First Dispatch-Region Fusion With Separate Profitability Knobs `[+]`
- **Evidence**: `INV-019/02` `P15` (`iree-org/iree @ e09064b`, `RegionOpUtils.cpp`, `FormDispatchRegions.cpp`, `OutlineDispatchRegions.cpp`).
- **Why Best Practice**:
  1. *Correctness*: Checks producer/consumer fusion legality **first** -- refusing producer fusion whenever external users outside the fusion region would observe wrong ordering or violate dominance (`hasExternalUserBlockingProducerFusion`).
  2. *Security*: Preserves exact observable semantics across asynchronous accelerator dispatch boundaries.
  3. *Performance*: Keeps target-specific profitability heuristics (e.g., disabling matmul-producer fusion on CPU while enabling it on GPU) cleanly decoupled from legality checks so tuning never breaks correctness.
  4. *Maintainability*: Separates forming regions (`FormDispatchRegions`) from outlining executable variants (`OutlineDispatchRegions`), enabling per-target ISA compilation (`Subject B`).
  5. *Cost/Licensing*: Reduces memory-bandwidth round-trips across heterogeneous accelerators safely.
- **Why Not Alternatives**: Entangling profitability heuristics with legality checks introduces subtle miscompiles whenever a backend flag flips (see `AP-05`).

```text
// Original illustrative legality gate before producer fusion
can_fuse_producer(producer, root, region):
  1. Check side effects & speculatability (BP-06)
  2. For every user U of producer outside region:
       require U is strictly dominated by root and no ordering conflict exists
  3. Only if steps 1-2 pass -> query target profitability policy (e.g. cpu vs gpu)
```

### `CP-01`: Greedy Tree-Cost Extraction vs ILP DAG Extraction `[ ]`
- **Evidence**: `INV-019/02` `P04` (`egraphs-good/egg @ 73975c9`, `src/extract.rs`, `src/lp_extract.rs`).
- **Apply Only When**:
  - Use bottom-up **greedy tree extraction** (`AstSize`/`AstDepth`) for fast, small kernels or early prototyping where compilation latency dominates.
  - Use **ILP DAG extraction** (`LpExtractor` via CBC/HiGHS) strictly offline for high-value kernels where shared-subexpression reuse dominates runtime and solver latency/dependency budgets are approved.
- **Do NOT Apply When**: Online JIT compilation (use Cranelift-style `aegraph` + GVN elaboration from `BP-04` instead) or builds prohibiting external solver binaries.
- **Why Conditional (5-Pillar Trade-Off)**: Greedy tree extraction counts shared subterms multiple times, potentially duplicating work once lowered to a DAG. ILP models true DAG cost accurately but introduces external solver supply-chain overhead and potentially exponential solve time.

### `CP-02`: Empirical BEAM Schedule Autotuning `[ ]`
- **Evidence**: `INV-019/02` `P13` (`tinygrad/tinygrad @ d8d52bc`, `tinygrad/codegen/opt/search.py`).
- **Apply Only When**: Compiling hot GPU/accelerator kernels on stable target hardware with explicit caps (`uops`, upcast, local memory), persistent disk caching keyed by kernel signature, and **portable timeout watchdogs** (process/thread kill).
- **Do NOT Apply When**: Fast cold-start builds, reproducible bit-exact CI compilation across heterogeneous machines, or Windows hosts relying on POSIX-only `signal.alarm`.
- **Why Conditional (5-Pillar Trade-Off)**: Empirical search uncovers superior tiling/shared-memory schedules unattainable by static heuristics, but costs high compile time, introduces cross-machine non-determinism, and risks hanging candidates without portable watchdogs (see `AP-05`).

---

## 4. Non-Best-Practices & Anti-Patterns ([-])

### `AP-01`: Unbounded `saturate` Schedules on Expansive Rulesets `[-]`
- **Evidence**: `INV-019/02` `P03` (`egraphs-good/egglog @ a860a8f`, `src/lib.rs`).
- **What It Looks Like**: Running `ResolvedSchedule::Saturate` (a bare `loop` exiting only on `!updated`) on associativity, commutativity, distributivity, or user-supplied rules that mint new terms.
- **Why It Is a Bad Practice**: Without iteration, node, or wall-clock caps, e-graph memory grows without bound until the compiler hangs or OOMs.
- **Replace With**: Use `(repeat N ...)` or explicit `Runner` budgets (`IterationLimit`, `NodeLimit`, `TimeLimit`) + `BackoffScheduler` and report `StopReason` (`BP-03`). Reserve `saturate` strictly for finite-domain Datalog/analysis rules proven to terminate.

### `AP-02`: Untyped Hash-Cons Keys Aliasing Distinct Literals `[-]`
- **Evidence**: `INV-019/02` `P11` (`tinygrad/tinygrad @ d8d52bc`, `tinygrad/uop/ops.py`); Subject B [`numeric-formats-and-hardware-precision.md`](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md).
- **What It Looks Like**: Hashing literal arguments without their type/dtype or bit representation -- e.g., Python dict keys where `True == 1` and `1 == 1.0`, or float equality where `-0.0 == +0.0` and NaN payloads are collapsed.
- **Why It Is a Bad Practice**: Silently merges distinct constants (`bool` vs `int` vs `f64`, signed zero, NaN payloads) into a single shared IR node, corrupting types or IEEE edge cases.
- **Replace With**: Key hash-cons tables by `(op, dtype, src_ids, type(arg), raw_bit_pattern)` (`BP-01`).

### `AP-03`: Default Float Reassociation, NaN Constant Folding & Wrapping `Cost` Arithmetic `[-]`
- **Evidence**: `INV-019/02` `P07`, `P09` (`bytecodealliance/wasmtime @ ffb34fb`, `cost.rs`, `cprop.isle`); Subject B [`numeric-formats-and-hardware-precision.md`](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md) (`AP-01`).
- **What It Looks Like**: Reassociating `(a + b) + c` on floats by default, folding `0.0 / 0.0` on the compiling host, or summing extraction costs with unchecked `u32` addition.
- **Why It Is a Bad Practice**: Float reassociation breaks compensated sums and determinism; host-folded NaN bit patterns diverge from target silicon; overflowing `Cost` wraps to a tiny number and tricks the extractor into picking the *worst* expression.
- **Replace With**: Restrict reassociation to wrapping integers, skip folding NaN results, keep IEEE-exact sign identities only (`BP-07`), and use saturating cost math below `MAX_FINITE` (`BP-05`).

### `AP-04`: Single-Axis "Pure" Hoisting & Cyclic Canonicalization Rules `[-]`
- **Evidence**: `INV-019/02` `P08`, `P14` (`llvm/llvm-project @ 5055d89`, `SideEffectsAndSpeculation.md`, `Canonicalization.md`).
- **What It Looks Like**: Hoisting integer division or guarded loads because they do not write memory, relying on canonicalization for pipeline correctness, or registering mutually inverse greedy rewrites (`A -> B` and `B -> A`).
- **Why It Is a Bad Practice**: Introduces traps/UB on untaken control-flow paths, triggers non-terminating rewrite loops, and breaks silently whenever iteration caps stop canonicalization early.
- **Replace With**: Gate motion with two-axis memory-effect + speculatability predicates (`BP-06`), enforce terminating canonicalization contracts, and place expensive cost models in dedicated passes (`BP-09`).

### `AP-05`: Unchecked Producer Fusion & POSIX-Only `SIGALRM` Autotune Timeouts `[-]`
- **Evidence**: `INV-019/02` `P13`, `P15` (`iree-org/iree @ e09064b`, `RegionOpUtils.cpp`; `tinygrad/tinygrad @ d8d52bc`, `search.py`).
- **What It Looks Like**: Fusing producers into dispatch regions without checking dominance/external users, or wrapping autotune candidate compilation in `if hasattr(signal, "alarm")` only.
- **Why It Is a Bad Practice**: External users can observe stale or reordered producer outputs; signal-only timeouts silently disable compile timeouts entirely on Windows, letting one pathological kernel hang the autotuner indefinitely.
- **Replace With**: Gate fusion on dominance and external-user checks before profitability heuristics (`BP-10`), and use portable process/thread watchdog timeouts (`CP-02`).

---

## 5. Production Hardening & Review Checklist

- [ ] Hash-consed IR keys include `op`, `dtype`, `src_ids`, literal type tag, `-0.0`/`+0.0` sign bit, and NaN payload (`BP-01`, `AP-02`).
- [ ] Equality-saturation loops strictly follow `search -> apply -> rebuild` with explicit `StopReason` budgets, `BackoffScheduler`, and monotone semilattice analyses (`BP-02`, `BP-03`, `AP-01`).
- [ ] Online JIT/AOT mid-ends isolate side effects in a skeleton, restrict `Union` nodes strictly within an acyclic `aegraph` pass, and verify IR before/after (`BP-04`).
- [ ] Local rewrite caps (`MATCHES_LIMIT`, `ECLASS_ENODE_LIMIT`, `EXTRACTOR_FUEL`) and saturating `Cost` arithmetic protect compile-time SLOs and extraction ordering (`BP-05`, `AP-03`).
- [ ] GVN/LICM/fusion check both memory-effect purity and speculatability before moving any op (`BP-06`, `AP-04`).
- [ ] Default float passes reassociate integers only, skip NaN-producing host folds, keep `FMA` distinct from `mul`+`add`, and apply exact sign identities only (`BP-07`, `AP-03`).
- [ ] Scoped elaboration pairs CSE/LICM with rematerialization of constants and cheap ALU-with-immediate ops (`BP-08`).
- [ ] Lowering uses small staged pattern groups, block arguments (not PHIs), best-effort converging canonicalization, legality-driven dialect conversion, and `f16`/`f32`/`f64`-gated transcendental decompositions (`BP-09`).
- [ ] Dispatch-region fusion validates dominance and external users *before* consulting target profitability knobs (`BP-10`, `AP-05`).
- [ ] Vector dialects lower width-agnostically (`SVE`/`RVV`) with hoisted single-dispatch multi-ISA variants (Subject B `BP-01`, `BP-02`).
- [ ] ILP DAG extraction (`CP-01`) and empirical BEAM autotuning (`CP-02`) are gated by explicit compile budgets, caching, and portable non-`SIGALRM` timeouts (`AP-05`).

---

## 6. Source Citations

- [`../methodology.md`](../../methodology.md) -- Stage 3 5-Pillar Justification Rubric, classification rules, and 6-section document layout.
- `INV-019/02` (`02-compute-graphs-egraphs-and-vm-optimization.md`) -- Attributed patterns `P01`--`P15` (`egraphs-good/egg`, `egraphs-good/egglog`, `bytecodealliance/wasmtime`, `tinygrad/tinygrad`, `iree-org/iree`, `llvm/llvm-project`).
- [`../hardware-arithmetic/numeric-formats-and-hardware-precision.md`](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md) -- Subject B floating-point semantics, `FP8`/`bf16`, quiet-NaN preservation, and `round_odd` FMA rules.
- [`../hardware-arithmetic/simd-vectorization-and-fast-approximations.md`](../../hardware/arithmetic/simd-vectorization-and-fast-approximations.md) -- Subject B VLA SIMD, hoisted dispatch, Cody-Waite range reduction, and FMA vs determinism.
