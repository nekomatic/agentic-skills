# 04. MLIR Progressive Lowering, Fusion Legality & Autotuning

## Contents

- [1. Staged MLIR Pipeline & Dialect Contracts](#1-staged-mlir-pipeline--dialect-contracts)
- [2. In-IR Transcendentals & Width-Agnostic Vectors](#2-in-ir-transcendentals--width-agnostic-vectors)
- [3. Legality-First Dispatch-Region Fusion](#3-legality-first-dispatch-region-fusion)
- [4. Empirical BEAM Schedule Autotuning](#4-empirical-beam-schedule-autotuning)
- [5. Checklist](#5-checklist)

## 1. Staged MLIR Pipeline & Dialect Contracts

Decompose lowering into narrow, unit-testable dialects:
`symbolic -> dtype decomposition -> transcendental -> gating -> linearization -> regalloc`
(or `high-level tensor -> linalg/affine -> vector/SIMD -> LLVM/PTX/SPIR-V`).

Core MLIR invariants:

1. **Block arguments replace PHI nodes** (avoids fragile predecessor-list edge
   mutations).
2. **Greedy rewrites must converge**; explicitly mark bounded recursive
   patterns (`setHasBoundedRewriteRecursion`).
3. **Canonicalization is best-effort only** -- never require a canonicalizer to
   fire for downstream correctness.
4. **Dialect conversion is legality-driven** (`partial`, `full`, `analysis`);
   fail closed on illegal residual ops instead of emitting silent fallbacks.
5. Keep heavy cost models out of canonicalizers; run them in dedicated passes.

## 2. In-IR Transcendentals & Width-Agnostic Vectors

- Decompose transcendentals (`exp`, `log`, `sin`, `cos`, `tanh`) **only for
  `f16`/`f32`/`f64`**; upcast narrower `bf16`/`FP8` formats first with explicit
  `satfinite`/`RNE` semantics.
- Include explicit **Cody-Waite** (medium range) or **Payne-Hanek** (full
  range) reduction, `Inf`/`NaN` masking, and documented ULP error tiers.
- Keep decompositions inside the graph IR so downstream fusion merges them with
  surrounding elementwise ops.
- Target sizeless scalable vector dialects (`ARM SVE`, `RISC-V RVV`) instead of
  hard-coding fixed lane counts inside mid-end rewrites. Hoist CPU feature
  checks outside loops using multi-ISA dispatch variants.

## 3. Legality-First Dispatch-Region Fusion

Separate forming regions (`FormDispatchRegions`) from outlining target variants
(`OutlineDispatchRegions`). Never entangle profitability knobs with legality:

```text
can_fuse_producer(producer, root, region):
  1. Verify side-effect & speculatability legality (no unsafe trap hoisting)
  2. Check no cyclic dependencies, compatible shapes, no aliasing hazard
  3. For every user U of producer outside region:
       require U is strictly dominated by root and no ordering conflict exists
  4. ONLY after 1-3 pass -> query target profitability (e.g. CPU/GPU shared mem)
```

## 4. Empirical BEAM Schedule Autotuning

Apply only on stable target accelerator hardware with hard caps (`uops`,
upcast, local memory) and a persistent cache keyed by kernel signature. Use
**portable thread/process watchdog timers** -- POSIX `SIGALRM`-only timeouts
silently fail on Windows.

## 5. Checklist

- `[+]` Block args used; canonicalizers converging and best-effort only.
- `[+]` Transcendentals restricted to `f16`/`f32`/`f64` with explicit range
  reduction and VLA vector targeting.
- `[+]` Fusion checks legality (effects, dominance, external users) before
  profitability.
- `[+]` Portable non-`SIGALRM` autotuning watchdogs.
