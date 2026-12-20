---
name: pl-compilers-and-vms
description: >-
  Design, optimize, verify, and harden language-agnostic AST-to-compute-graph
  IRs, equality saturation (egg and egglog), acyclic e-graphs (aegraphs), MLIR
  progressive lowering, dispatch-region fusion, verified bytecode VMs, NaN-boxing,
  and resumable state machines. USE FOR: typed bit-exact hash-cons keys, deferred
  congruence rebuild, BackoffScheduler and StopReason budgets, saturating Cost
  arithmetic, two-axis purity and speculatability gating, IEEE-safe float folding,
  VLA vector lowering, load-time bytecode verification, 256-entry computed-goto
  dispatch, quiet-NaN canonicalization, open and closed upvalues, and replay-safe
  durable workflows. DO NOT USE FOR: Hindley-Milner type inference or algebraic
  effect rows, standalone read-only compiler audits, static gate scripts, or
  host-language runtime frameworks.
license: MIT
compatibility: "Language-agnostic compiler mid-end, MLIR/LLVM, JIT/AOT, and embedded bytecode VM guidance; passive reference skill"
metadata:
  style: tech
  domain: pl-compilers-and-vms
---

# Compilers, Compute Graphs, E-Graphs, Bytecode VMs & State Machines

This collective skill consolidates the platform-agnostic IR optimization,
equality saturation, Cranelift-style acyclic e-graph (`aegraph`), MLIR
progressive lowering, dispatch-region fusion, verified bytecode VM, NaN-boxing,
closure upvalue, and resumable state-machine guidance needed to build fast,
sound, and hostile-input-safe compilers and runtimes.

## How to Use This Skill

1. Confirm execution target (portable interpreter, template/SSA JIT, AOT, Wasm,
   GPU/NPU), hostile-input exposure (step/gas/memory caps), and IEEE-754
   rounding requirements before choosing an IR or VM architecture.
2. Open the **single most specific** reference file from the **Capability
   Index** below. Do not bulk-read every reference into context at once.
3. For minimal wiring shapes across Python, Rust, and C, inspect the matching
   folder under [examples/README.md](examples/README.md).
4. Before declaring any IR pass, rewrite rule, verifier, or dispatch loop
   complete, walk the **Pre-Flight Checklist** at the end of this file.

## Safety & Numeric Preservation Boundary

These rules apply across every reference, rewrite rule, and example in this
package:

- **Untrusted input boundary.** Treat every serialized bytecode module, remote
  IR, and external FFI float as hostile. Verify containers, bounds, pool refs,
  jump targets, and register-frame watermarks at load time and fail closed on
  unknown opcodes.
- **No unbounded search or wrapping costs.** Every equality-saturation loop,
  canonicalizer, and autotuner must enforce hard iteration, node, fuel, and
  portable wall-clock caps (`repeat N`, never bare `saturate` on expansive
  rules or POSIX-only `SIGALRM` timeouts).
- **Strict IEEE-754 defaults.** Reassociate wrapping integers only. Do not
  reassociate floats, fold NaN results across host/target boundaries, or enable
  fast-math across compensated sums without explicit scoped opt-in.
- **Canonicalize untrusted NaNs before boxing.** External `f64` payloads can
  collide with NaN-box pointer tags and cause memory corruption/type confusion.

Read [00_architecture_and_decisions.md](references/00_architecture_and_decisions.md)
for the Socratic intake questions and trade-off matrix before scaffolding a new
IR hierarchy, optimizer, or VM.

## Mental Model (6 Invariants You Must Hold)

1. **Hash-cons keys must be typed and bit-exact.** Dynamic equality collapses
   `True == 1 == 1.0`, and IEEE equality collapses `-0.0 == +0.0` and
   `NaN != NaN`. Always key memo tables by `(op, dtype, src_ids, type(arg),
   raw_bits, isnan)`.
2. **Deferred rebuild + semilattice analyses scale e-graphs.** Batch each
   iteration into `search -> apply -> rebuild` once per pass rather than
   rebuilding after every union, and keep e-class analyses associative,
   commutative, and idempotent.
3. **Saturating cost prevents inverted extraction.** Wrapping `u32` addition
   turns maximally expensive subtrees into falsely "cheap" winners. Clamp costs
   with `saturating_add` below `MAX_FINITE`.
4. **Purity is two-axis: memory effects AND speculatability.** Deterministic
   trapping ops (integer div-by-zero) touch no memory yet must never be hoisted
   onto untaken branches.
5. **Defense-in-depth at VM dispatch.** Pair a load-time bytecode verifier with
   power-of-two register-bank masking and a 256-entry padded computed-goto jump
   table (plus a portable `switch` fallback for MSVC/Wasm).
6. **Upvalues and yield points own their lifetimes.** Close open upvalues on
   scope exit (never leave raw stack-slot pointers across moving fiber stacks),
   release ref-counted registers eagerly before yields, and keep floats out of
   replayed durable workflows.

## Capability Index

Use this section as a router. Start with the single most specific reference
below, then add a companion only when a task crosses that boundary.

- [00_architecture_and_decisions.md](references/00_architecture_and_decisions.md):
  Socratic intake (6 questions), trade-off matrix (stack vs. register vs. AOT,
  fixed passes vs. e-graphs vs. `aegraphs`, MLIR, stackless vs. fibers), and
  anti-patterns to reject before coding.
- [01_hashcons_dags_and_egraph_saturation.md](references/01_hashcons_dags_and_egraph_saturation.md):
  Weak-ref hash-consed DAGs with typed bit-exact literal keys, deferred
  `search -> apply -> rebuild`, monotone semilattice analyses, `StopReason`,
  `BackoffScheduler`, `repeat N` caps, and greedy vs. ILP DAG extraction.
- [02_aegraphs_caps_and_saturating_cost.md](references/02_aegraphs_caps_and_saturating_cost.md):
  Cranelift-style acyclic e-graphs (`aegraphs`), skeleton/pure split, scoped
  elaboration, local caps (`MATCHES_LIMIT`, `ECLASS_ENODE_LIMIT`,
  `EXTRACTOR_FUEL`), and saturating `Cost` arithmetic.
- [03_speculatability_ieee_folding_and_remat.md](references/03_speculatability_ieee_folding_and_remat.md):
  Two-axis memory purity vs. speculatability (`ConditionallySpeculatable`),
  integer-only reassociation, NaN-safe float folding, exact IEEE sign
  identities, and paired CSE/LICM with rematerialization.
- [04_mlir_lowering_fusion_and_autotuning.md](references/04_mlir_lowering_fusion_and_autotuning.md):
  Progressive MLIR dialects, block args vs. PHI nodes, converging best-effort
  canonicalizers, `f16`/`f32`/`f64` range reduction (`Cody-Waite`/
  `Payne-Hanek`), width-agnostic VLA (`SVE`/`RVV`), legality-first dispatch
  fusion, and portable non-`SIGALRM` autotuning watchdogs.
- [05_bytecode_vms_verifier_and_nan_boxing.md](references/05_bytecode_vms_verifier_and_nan_boxing.md):
  Stack vs. typed register VMs vs. JIT/AOT, load-time verifier, masked bank
  ordinals, 256-entry computed-goto with `switch` fallback, and NaN-boxing
  quiet-NaN canonicalization with `memcpy` punning.
- [06_upvalues_coroutines_and_durable_replay.md](references/06_upvalues_coroutines_and_durable_replay.md):
  Sorted open/closed upvalues, moving-stack relocation safety, per-fiber frame
  buffers, eager ref release before yields, `DEBUG_STRESS_GC`, coroutine
  selection matrix, and float-free durable workflow replay.
- [07_pipeline_and_style_rules.md](references/07_pipeline_and_style_rules.md):
  Gated 6-phase implementation pipeline (Frame through Ship), HITL stop-gates,
  retry caps, RFC 2119 normative style rules, and positive replacement table.

## Bundled Templates & Worked Examples

- Architecture record template: [assets/adr-template.md](assets/adr-template.md)
  (1-page MADR ADR with EARS + RFC 2119 clauses and sign-off gate).
- Worked skeletons: [examples/README.md](examples/README.md)
  - `examples/hashcons_and_cost/hashcons_dag.py`: Weak-ref DAG interner with
    typed bit-exact literal keys (`bool`, `int`, `f64_bits`, `isnan`).
  - `examples/hashcons_and_cost/saturating_cost.rs`: Overflow-safe `Cost`
    wrapper with `MAX_FINITE`/`INF` plus NaN-safe float folding helper.
  - `examples/verified_vm/dispatch_skeleton.c`: 256-entry padded computed-goto
    dispatch with portable `switch` fallback, `REG_BANK_MASK` reads, and
    `memcpy`-based quiet-NaN canonicalization.

## Common Task Workflows

1. **New IR, optimizer, or VM**: Answer Questions 1--6 in
   `00_architecture_and_decisions.md`, fill `assets/adr-template.md`, and get
   sign-off before scaffolding passes or opcodes.
2. **Adding equality saturation or `aegraph` rewrites**: Start with `01` or
   `02`, add hard node/iter/time caps and saturating `Cost`, and verify every
   numeric rewrite against `03`.
3. **Hardening an embedded bytecode host**: Apply `05` (load-time verifier,
   masked ordinals, padded 256-entry table, canonical NaNs) and fuzz truncated
   or malformed modules for fail-closed rejection.
4. **Designing coroutines or durable workflows**: Consult `06` for open/closed
   upvalues, per-fiber stacks, pre-yield reference release, and integer-only
   replay branches.

## Pre-Flight Checklist Before Declaring Work Done

- [ ] Architecture ADR approved when adopting NaN-boxing, ILP extraction,
  autotuning, stackful fibers, or durable workflows.
- [ ] Hash-cons keys encode `(op, dtype, src_ids, type(arg), raw_bits, isnan)`.
- [ ] Equality saturation uses deferred `search -> apply -> rebuild`, monotone
  semilattice analyses, `StopReason`, `BackoffScheduler`, and `repeat N` caps.
- [ ] `aegraph` separates skeleton/pure ops, keeps `Union` nodes mid-pass only,
  enforces local per-node caps, and uses saturating `Cost` arithmetic.
- [ ] GVN/LICM/fusion check both memory purity and speculatability; fusion
  validates dominance and external users before profitability heuristics.
- [ ] Reassociation is integer-only; float folding skips NaN results; autotune
  watchdogs are portable across Windows and POSIX (no `SIGALRM`-only paths).
- [ ] IR verifier runs before and after optimization/lowering passes; untrusted
  bytecode is verified at load time with masked register ordinals.
- [ ] Computed-goto table is padded to 256 entries routing invalid bytes to an
  error label, with a portable `switch` fallback verified.
- [ ] External/FFI NaNs are canonicalized with `memcpy` punning before boxing.
- [ ] Upvalues close cleanly on scope exit and handle moving fiber stacks;
  resumable VMs release refs eagerly before yields; `DEBUG_STRESS_GC` passes.
- [ ] Durable workflows contain zero floating-point branches during replay.
- [ ] Malformed bytecode fuzz suite and cross-target numeric parity suite pass.

## Conventions Used Across This Skill

- **aegraph**: Acyclic e-graph mid-end (Cranelift model).
- **CSE / GVN / LICM**: Common Subexpression Elimination / Global Value
  Numbering / Loop-Invariant Code Motion.
- **VLA**: Vector-Length Agnostic scalable vector ISA (`ARM SVE`, `RISC-V RVV`).
- All examples are minimal original skeletons illustrating invariants; they are
  not standalone buildable compilers or VMs.
