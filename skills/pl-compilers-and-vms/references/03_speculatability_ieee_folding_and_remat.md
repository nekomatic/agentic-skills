# 03. Speculatability, IEEE-Safe Folding & Rematerialization

## Contents

- [1. Two-Axis Purity & Speculatability Gating](#1-two-axis-purity--speculatability-gating)
- [2. Integer-Only Reassociation & NaN-Safe Float Folding](#2-integer-only-reassociation--nan-safe-float-folding)
- [3. Paired CSE/LICM + Rematerialization](#3-paired-cselicm--rematerialization)
- [4. Checklist](#4-checklist)

## 1. Two-Axis Purity & Speculatability Gating

Classify every IR op independently on two axes before GVN, LICM, or fusion:

1. **Memory / side effects**: `readonly`, `notrap`, `can_move`.
2. **Speculatability** (`ConditionallySpeculatable`): safe to execute on a
   branch that originally did not run without introducing traps or UB?

Deterministic trapping ops (such as integer division by zero) may be **merged**
(keep the first dominating instance) but **never hoisted** across control flow.
Exclude zero-result and multi-result ops from single-value pure e-graph nodes.

## 2. Integer-Only Reassociation & NaN-Safe Float Folding

- **Reassociate wrapping integers only** (two's-complement arithmetic mod `2^N`
  is a true mathematical ring).
- **Do NOT reassociate IEEE floats** or fold across compensated sums (`TwoSum` /
  Neumaier) without explicit scoped fast-math opt-in.
- **Avoid constant-folding NaN results** when cross-compiling: host and target
  CPUs differ in quiet-NaN payload and sign bits.
- Restrict default float rewrites to exact IEEE sign identities (`-(-x) -> x`,
  `fma(-x, -y, z) -> fma(x, y, z)`, `fmul(-x, -y) -> fmul(x, y)`).
- Keep `FMA` distinct from separate `mul` + `add`; use `round_odd` on narrow
  software intermediate folds.

## 3. Paired CSE/LICM + Rematerialization

Inside scoped elaboration, pair CSE/LICM with **rematerialization** of pure
non-trapping cheap values (`iconst`, `f32const`/`f64const`, ALU-with-immediate)
to cut register pressure and avoid spills inside inner loops. Hoist truly
expensive loop-invariant pure computations to the outermost legal preheader.

## 4. Checklist

- `[+]` Two-axis purity + speculatability gating on all GVN/LICM/fusion passes.
- `[+]` Integer-only reassociation; NaN-safe host float constant folding.
- `[+]` Cheap pure constants rematerialized to control register pressure.
