# Bytecode VMs, JIT/AOT Targets & Resumable State Machines (Subject A)

- **Domain**: `compilers-types-and-vms` (Subject A -- **Active**, platform-agnostic Stage 4 skills)
- **Target Scope**: Language-agnostic bytecode VM design, JIT/AOT native targets (CPU/GPU/NPU), closures/upvalues, and resumable execution strategies (examples in minimal original C# `.NET <= 10`, C, and pseudocode)
- **Side**: Compiler Back-End / Runtime VM / Hosting Engine / Workflow Orchestrator
- **Justification Rubric**: [`../methodology.md`](../../methodology.md) (5-Pillar Rubric: Correctness/Concurrency, Security/Threat, Performance/Memory, Maintainability/Portability, Operational/Licensing/Cost)
- **Primary Evidence**: `INV-019/01` (`P07`--`P15`) and `INV-019/02` (`P06`--`P10`, `P15`--`P18`)
- **Upstream Subject B Links**: [`numeric-formats-and-hardware-precision.md`](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md) (`BP-02`, `BP-04`, `AP-01`), [`simd-vectorization-and-fast-approximations.md`](../../hardware/arithmetic/simd-vectorization-and-fast-approximations.md) (`CP-02`)
- **License Hygiene**: MIT (`munificent/craftinginterpreters` code only -- zero book prose/illustrations; `tinygrad/tinygrad`), Apache-2.0 (`gleam-lang/gleam`, `koka-lang/koka`, `bytecodealliance/wasmtime` WITH LLVM-exception, `iree-org/iree` WITH LLVM-exception). All snippets below are minimal, original illustrations.

---

## 1. Context & When to Apply

Apply this document when designing or auditing:
- Embedded scripting VMs, portable ML/compute bytecode hosts, or custom DSL runtimes.
- JIT/AOT native compilation pipelines targeting heterogeneous CPU, GPU, or NPU backends.
- Closure capture representations, call-frame layouts, and garbage-collection root hygiene.
- Resumable execution mechanisms: stackless `async`/generators, stackful fibers, selective CPS, algebraic effect handlers, or crash-proof event-sourced durable workflows.

Core constraints inherited from **Subject B** (`hardware-arithmetic/`):
- Canonicalize quiet NaNs before boxing arbitrary bit patterns inside NaN-boxed VM values.
- Never branch on non-deterministic floating-point computations (`FMA` contraction, `x87` spills, width-dependent SIMD reductions) inside replayed durable workflow orchestrators.
- Keep pure numeric kernels free of continuation-capture and reference-counting overhead via effect-directed selective lowering.

---

## 2. Decision & Justification Matrix (`[+]` vs. `[ ]` vs. `[-]`)

| ID | Status | Pattern / Anti-Pattern | 5-Pillar Justification Summary | Primary Evidence |
| --- | :---: | --- | --- | --- |
| `BP-01` | `[+]` | Load-time bytecode verification + masked register ordinals + fail-closed opcodes | Eliminates out-of-bounds register escapes and undefined dispatch even on malformed serialized modules | `INV-019/02` `P16` |
| `BP-02` | `[+]` | Static resolver/binding pass + eager reference release before yields | Catches lexical/capture bugs before runtime; bounds retained heap memory across suspensions | `INV-019/01` `P13`, `INV-019/02` `P16` |
| `BP-03` | `[+]` | 256-entry padded computed-goto dispatch + portable `switch` fallback | Fast indirect branch prediction on Clang/GCC with safe error landing for reserved opcodes & MSVC/Wasm | `INV-019/02` `P16` |
| `BP-04` | `[+]` | Open/closed upvalues (lazy hoisting of captured locals only) | Zero overhead for uncaptured locals; shared mutable semantics via sorted address-list prefix pop | `INV-019/01` `P10` |
| `BP-05` | `[+]` | Effect-directed selective CPS & tail-resumptive evidence passing | Pure numeric kernels stay direct-style; tail-resumptive handlers skip continuation capture entirely | `INV-019/01` `P07`, `P08` |
| `BP-06` | `[+]` | Verified IR JIT/AOT (`Cranelift`) & per-target executable variants | Guarantees pass invariants before/after optimization; isolates CPU/GPU/NPU lowering legality | `INV-019/02` `P06`, `P07`, `P15`, `P16` |
| `BP-07` | `[+]` | Stress-GC root checking mode & replay-safe integer/activity decisions | Surfaces missing GC roots deterministically in CI; guarantees bit-exact durable workflow replay | `INV-019/01` `P15`, `INV-019/02` `P17` |
| `CP-01` | `[ ]` | Stack VM vs. typed register VM vs. JIT/AOT native | Balances code density, hosting safety, decode overhead, and peak throughput | `INV-019/02` Sec 2.2, `P16`, `P17` |
| `CP-02` | `[ ]` | NaN-boxing 8-byte values (with mandatory quiet-NaN canonicalization) | Avoids heap-boxing numbers on 64-bit `<=48b` pointers; unsafe if untrusted NaN payloads slip through | `INV-019/02` `P18`, Subj. B `BP-02` |
| `CP-03` | `[ ]` | Stackless `async` vs. stackful fibers vs. delimited continuations | Trade-off across suspension cost, FFI pinning, multi-shot capture, and function coloring | `INV-019/01` Sec 2B, `P10`, `P11` |
| `CP-04` | `[ ]` | Event-sourced durable workflows vs. in-memory coroutines | Survives crashes across months at the cost of I/O per step and strict replay determinism | `INV-019/01` Sec 2B, `P15` |
| `AP-01` | `[-]` | Loading untrusted/serialized bytecode without a verifier or bounds checks | Enables OOB stack/register corruption and arbitrary host memory compromise | `INV-019/02` `P16`, `P17` |
| `AP-02` | `[-]` | NaN-boxing without canonicalizing untrusted bit-pattern NaNs | Allows external NaN payloads to spoof `nil`/bool/object pointers (type confusion) | `INV-019/02` `P18`, Subj. B `BP-02` |
| `AP-03` | `[-]` | Floating-point branching inside replayed durable workflow code | FMA/x87/SIMD/libm differences flip replay branches and trigger non-determinism failures | `INV-019/01` `P15`, Subj. B `AP-01`/`CP-02` |
| `AP-04` | `[-]` | Raw stack-slot upvalues on moving fiber stacks & fixed global `FRAMES_MAX` | Dangling pointers on stack growth; single-stack global state prevents real concurrency | `INV-019/01` `P10`, `P11` |

---

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### `BP-01` `[+]`: Load-Time Verification, Masked Register Ordinals & Fail-Closed Opcodes

- **Evidence**: `iree-org/iree @ e09064b` (`runtime/src/iree/vm/bytecode/verifier.c` L17--L29, L216--L221, L285; `dispatch_util.h` L21--L32, L202--L212; `dispatch.c` L43--L56).
- **Why Best Practice**: Implements defense-in-depth for separately compiled or untrusted bytecode: (1) verify module container, register counts, operand types, and block targets **once at load time**; (2) still **mask every register ordinal** by its bank mask at dispatch time so no bug can index past the register bank; (3) return an explicit error status on unknown/reserved opcodes (fail closed).
- **Why Not Alternatives**: Relying purely on compiler invariants (no verifier, unchecked `push`) works only inside a closed single-process toolchain and turns any corrupt bytecode file into memory corruption.
- **Original Minimal Snippet**:

```c
// Defense-in-depth register bank access: verified at load, masked at dispatch.
#define REG_BANK_MASK 0x7Fu // 128-slot bank (power-of-two)

static inline int32_t read_i32_reg(const int32_t regs[128], uint8_t raw_ordinal) {
    return regs[raw_ordinal & REG_BANK_MASK];
}
```

### `BP-02` `[+]`: Static Resolver Pass & Eager Reference Release Before Yields

- **Evidence**: `munificent/craftinginterpreters @ 795e23c` (`java/com/craftinginterpreters/lox/Resolver.java` L22--L45, L84, L178, L302, L325, L376--L406); `iree-org/iree @ e09064b` (`dispatch.c` L83--L94).
- **Why Best Practice**: Resolve lexical depths, duplicate declarations, illegal self-initialization, and invalid `return`/`this` usages **once statically** before execution, enabling `O(1)` indexed slot access and fixing closure-shadowing bugs. On resumable VMs, **release ref-counted object registers eagerly before yielding** so suspended tasks do not pin large buffers across idle waits.
- **Why Not Alternatives**: Runtime name lookups pay hash-probe overhead on every variable read and delay lexical errors until rare branches execute.

### `BP-03` `[+]`: 256-Entry Computed-Goto Dispatch With Portable `switch` Fallback

- **Evidence**: `iree-org/iree @ e09064b` (`runtime/src/iree/vm/bytecode/dispatch_util.h` L130--L135, L142--L173, L226--L232).
- **Why Best Practice**: Computed-goto tables (`goto *table[opcode]`) give modern CPUs per-opcode indirect-branch predictor slots, dramatically speeding tight interpreter loops. Padding the table to **exactly 256 entries** routes every reserved/invalid byte to a single error label, while keeping a portable `switch` fallback supports MSVC, Wasm, and strict-C targets cleanly.
- **Why Not Alternatives**: Unpadded dispatch tables risk OOB jump-table reads on malformed opcodes; computed-goto-only implementations break MSVC builds.

### `BP-04` `[+]`: Open/Closed Upvalues (Lazy Hoisting on Scope Exit)

- **Evidence**: `munificent/craftinginterpreters @ 795e23c` (`c/vm.c` L317--L354, L787--L817).
- **Why Best Practice**: Keep uncaptured locals directly on the frame stack at zero heap cost. Track open upvalues in a list sorted by stack slot address so multiple closures capturing the same local deduplicate cleanly onto one shared cell; copy values into heap storage ("close") only when the defining slot leaves scope.
- **Why Not Alternatives**: Heap-allocating every local variable penalizes non-closure code; copying locals eagerly breaks shared mutable capture semantics.

### `BP-05` `[+]`: Effect-Directed Selective CPS & Tail-Resumptive Evidence Passing

- **Evidence**: `koka-lang/koka @ 60ccc01` (`src/Core/AnalysisResume.hs` L33--L139, `src/Core/Monadic.hs` L10--L14, L261--L280, L300--L360).
- **Why Best Practice**: Use effect rows to translate **only** effectful code into monadic/CPS form (`isMonExpr`), keeping total pure kernels (including Subject B SIMD/FMA math) direct-style. Classify handler clauses along the resume-kind lattice (`ResumeNever < ResumeTail < ... < ResumeNormal`) so tail-resumptive ops (state, reader, logger) execute as ordinary calls via evidence vectors without capturing continuations.
- **Why Not Alternatives**: Full CPS translation allocates continuations on every call, destroying throughput inside tight numeric and DSP loops (Subject E).
- **Original Minimal C# Illustration (Stackless Lowering)**:

```csharp
// Minimal illustration of compiler-lowered stackless state hoisting (.NET 8-10):
// Only locals live across the suspension point (here: '_prefix') become fields.
internal sealed class StepStateMachine
{
    private int _state;
    private int _prefix;

    internal int Value { get; private set; }

    internal bool MoveNext(Func<int> resumeInput)
    {
        switch (_state)
        {
            case 0:
                _prefix = 10;
                _state = 1;
                return false; // suspend
            case 1:
                Value = _prefix + resumeInput();
                _state = -2;
                return true;  // completed
            default:
                throw new InvalidOperationException("State machine already completed.");
        }
    }
}
```

### `BP-06` `[+]`: Verified JIT/AOT Mid-Ends (`Cranelift`) & Target-Isolated Variants

- **Evidence**: `bytecodealliance/wasmtime @ ffb34fb` (`cranelift/codegen/src/egraph/mod.rs` L87--L147, `cost.rs` L12--L48); `iree-org/iree @ e09064b` (`Dialect/Flow/Transforms/RegionOpUtils.cpp` L56--L58, L320--L338).
- **Why Best Practice**: Verify IR before and after optimization passes (`CLIF`), enforce hard local caps (`MATCHES_LIMIT=5`, `ECLASS_ENODE_LIMIT=5`, `EXTRACTOR_FUEL=500`) and saturating cost arithmetic so JIT compilation stays bounded, separate pure nodes from side-effecting skeletons, and emit **target-specific executable variants** per CPU/GPU/NPU rather than mixing target assumptions into shared IR.
- **Why Not Alternatives**: Unbounded optimization passes cause unpredictable JIT latency spikes and denial-of-compile vectors on adversarial inputs.

### `BP-07` `[+]`: Stress-GC Root Verification & Replay-Safe Workflow Decisions

- **Evidence**: `munificent/craftinginterpreters @ 795e23c` (`c/memory.c` L29--L34 `DEBUG_STRESS_GC`); `INV-019/01` `P15` + Subject B [`numeric-formats-and-hardware-precision.md`](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md) (`BP-04`, `AP-01`).
- **Why Best Practice**: Provide a CI test mode that forces GC on every allocation (`DEBUG_STRESS_GC`) to expose missing VM roots immediately. In event-sourced durable workflows, isolate non-deterministic or floating-point computations inside recorded **Activities** and branch exclusively on bit-exact integers or fixed-point values during replay.
- **Original Minimal C# Illustration**:

```csharp
internal sealed record ApprovalDecision(bool Approved, long ScoreMicros);

internal static class ReplaySafeGate
{
    // Pure integer comparison: bit-identical across x64, ARM64, FMA, and replay hosts.
    internal static ApprovalDecision Evaluate(long scoreMicros, long thresholdMicros) =>
        new(scoreMicros > thresholdMicros, scoreMicros);
}
```

### `CP-01` `[ ]`: Stack VM vs. Typed Register VM vs. JIT/AOT Native

- **Evidence**: `INV-019/02` Sec 2.2 (`P16`, `P17`).
- **Apply Only When**:
  - **Stack VM (`clox`)**: Closed embedded scripting or teaching where compact 1-byte opcodes matter most.
  - **Typed Register VM (`IREE`)**: Portable host executing untrusted or separately compiled numeric/ML graphs across CPU/GPU/NPU drivers without heap boxing.
  - **JIT/AOT Native (`Cranelift`/Wasmtime)**: Peak throughput, strict sandboxing, and zero interpretive dispatch overhead.
- **Do NOT Apply When**: Building a high-throughput untrusted bytecode host on top of an unverified teaching stack VM.
- **Why Conditional**: Each tier trades compile-time complexity, binary size, and verifier burden against runtime speed.

### `CP-02` `[ ]`: NaN-Boxing Value Representation (Hardened)

- **Evidence**: `munificent/craftinginterpreters @ 795e23c` (`c/value.h` L19--L90); `INV-019/02` `P18`; Subject B `BP-02`.
- **Apply Only When**: Targeting 64-bit platforms with `<= 48`-bit user-space pointers where eliminating heap allocation for `double` values yields measurable gains, **AND** every NaN arriving from FFI, bit-casts, or deserialization is canonicalized before boxing (`memcpy` punning to avoid strict-aliasing UB).
- **Do NOT Apply When**: Running on architectures with top-byte pointer tagging (`MTE`/wide addresses) or accepting uncanonicalized external IEEE-754 payloads.
- **Why Conditional**: One missed canonicalization path creates silent pointer/tag type confusion.

### `CP-03` `[ ]`: Stackless `async` vs. Stackful Fibers vs. Delimited Continuations

- **Evidence**: `INV-019/01` Sec 2B (`P10`, `P11`).
- **Apply Only When**:
  - **Stackless (`async`/`await`, generators)**: Default for systems/services needing small per-task footprint and seamless C/FFI interop (C#, Rust, Python).
  - **Stackful fibers (Go, Loom, Lua)**: When deep call stacks must suspend transparently without viral function coloring and native re-entry is controlled.
  - **Delimited continuations / effect handlers (Koka, OCaml 5)**: Languages modeling resumable effects, backtracking, or multi-shot search cleanly.
- **Do NOT Apply When**: Switching stackful fibers or capturing continuations inside hard real-time audio callbacks (Subject E).
- **Why Conditional**: Interop, memory footprint, coloring ergonomics, and multi-shot capability pull in opposite directions.

### `CP-04` `[ ]`: Event-Sourced Durable Workflows vs. In-Memory Coroutines

- **Evidence**: `INV-019/01` Sec 2B, `P15`.
- **Apply Only When**: Orchestrating multi-hour to multi-month business processes requiring crash recovery, compensation, or human approvals (`Temporal`, `Azure Durable Functions`, `Dapr Workflow`).
- **Do NOT Apply When**: Implementing low-latency in-memory concurrency where per-step history I/O dominates cost.
- **Why Conditional**: Durability demands explicit workflow versioning (`GetVersion`/patching) and strict replay determinism.

---

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### `AP-01` `[-]`: Unverified Serialized Bytecode & Unchecked Stack Operations

- **What It Looks Like**: Deserializing bytecode from disk or network into an interpreter whose `push` performs no bounds check and lacks a load-time verifier.
- **Why It Is a Bad Practice**: Verified in `munificent/craftinginterpreters @ 795e23c` (`c/vm.c` L150--L153, `INV-019/02` `P17` vs `P16`). Safe only when emitted in-process by the paired compiler; exposed externally it permits OOB stack writes and arbitrary crashes.
- **Replace With**: Load-time structural/operand verification, masked register ordinals, and fail-closed unknown-opcode status returns (`BP-01`).

### `AP-02` `[-]`: Uncanonicalized NaN-Boxing From Untrusted Bits

- **What It Looks Like**: Storing raw `double` bit patterns from network deserialization, FFI, or `BitConverter.Int64BitsToDouble` directly into a NaN-boxed slot matching `QNAN | tag`.
- **Why It Is a Bad Practice**: Verified in `INV-019/02` `P18` (`c/value.h` L19--L75) and Subject B `BP-02`. Hardware default NaNs differ from custom tag bits, but attacker-controlled NaN payloads can forge `nil`, booleans, or arbitrary object pointers (type confusion).
- **Replace With**: Canonicalize every externally sourced NaN to one fixed quiet-NaN constant prior to boxing (`CP-02`), or use typed unboxed register banks (`BP-01`).

### `AP-03` `[-]`: Floating-Point Branching Inside Replayed Durable Workflows

- **What It Looks Like**: Evaluating `if (Math.Exp(-x) * w + b > 0.5)` directly inside an event-sourced orchestrator function.
- **Why It Is a Bad Practice**: Verified in `INV-019/01` `P15` plus Subject B `AP-01` (`-ffast-math`/x87) and `CP-02` (FMA contraction). Replay on a different CPU, SIMD width, or runtime build can flip the branch condition, corrupting or halting long-running workflow state.
- **Replace With**: Execute float math inside a recorded Activity, or compare bit-exact fixed-point/integer values (`BP-07`).

### `AP-04` `[-]`: Raw Stack-Slot Upvalues With Moving Fiber Stacks & Fixed Global `FRAMES_MAX`

- **What It Looks Like**: Embedding one fixed `CallFrame frames[64]` array in a global VM struct while storing raw stack-slot pointers inside open upvalues.
- **Why It Is a Bad Practice**: Verified in `munificent/craftinginterpreters @ 795e23c` (`c/vm.h` L24--L50, `c/vm.c` L317--L354, `INV-019/01` `P10`, `P11`). Single global stacks forbid concurrent coroutines; reallocating a growable fiber stack turns raw open-upvalue pointers into dangling memory corruption.
- **Replace With**: Per-coroutine heap-allocated frame/value stacks, index-based or relocation-aware upvalue references, and explicit native re-entry rules (`CP-03`).

---

## 5. Production Hardening & Review Checklist

- [ ] Separately compiled or untrusted bytecode passes a load-time verifier before execution.
- [ ] Register ordinals are bank-masked at dispatch time; unknown/reserved opcodes fail closed.
- [ ] Computed-goto dispatch tables are padded to all 256 byte values and paired with a portable `switch` fallback.
- [ ] Lexical scoping, shadowing, and illegal `return`/`this` checks run once in a static resolver pass.
- [ ] Ref-counted VM registers are released eagerly before yielding to prevent retained-memory spikes.
- [ ] Upvalues use lazy hoisting and relocation-safe slot indices whenever fiber stacks can grow or move.
- [ ] Selective CPS / tail-resumptive evidence passing keeps pure numeric kernels free of continuation overhead.
- [ ] NaN-boxed runtimes canonicalize all untrusted/FFI/deserialized NaNs and use `memcpy` punning.
- [ ] JIT/AOT mid-ends verify IR before/after passes and enforce local rewrite/fuel caps plus saturating costs.
- [ ] CI runs a stress-GC root-verification mode (`DEBUG_STRESS_GC` equivalent).
- [ ] Event-sourced durable workflows isolate float/time/random/IO work inside recorded Activities and branch on bit-exact values.

---

## 6. Source Citations

- Rubric: [`../methodology.md`](../../methodology.md)
- Subject A Research:
  - `INV-019/01` (`01-type-systems-and-resumable-state-machines.md`) (`P07`--`P15`)
  - `INV-019/02` (`02-compute-graphs-egraphs-and-vm-optimization.md`) (`P06`--`P10`, `P15`--`P18`)
- Upstream Subject B Docs:
  - [`../hardware-arithmetic/numeric-formats-and-hardware-precision.md`](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md)
  - [`../hardware-arithmetic/simd-vectorization-and-fast-approximations.md`](../../hardware/arithmetic/simd-vectorization-and-fast-approximations.md)
